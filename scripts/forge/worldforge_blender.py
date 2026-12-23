#!/usr/bin/env python3
"""Private, local World Forge batch export queue. Only a completed directory is published."""
import argparse
import contextlib
from decimal import Decimal, InvalidOperation
import fcntl
import hashlib
import json
import math
import os
from pathlib import Path, PurePosixPath
import pwd
import re
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
from urllib.parse import unquote, urlsplit


VERSION = "4.5.16"
SCHEMA = "worldforge.blender-export.v1"
ROOT = Path("/var/lib/unityarpg/.local/share/are-arpg/worldforge-blender")
EXPORTER = Path(__file__).resolve().with_name("blender_export.py")
RECIPES = EXPORTER.parent / "recipes"
FORMATS = {".blend", ".fbx", ".glb"}
MAX_SOURCE = 1024 ** 3
ATTEMPTS = (".attempt-1", ".attempt-2")


def prepare(root):
    for name in ("queue", "results", "failed", "damaged", "staging", "work"):
        (root / name).mkdir(mode=0o700, parents=True, exist_ok=True)


@contextlib.contextmanager
def lock(root, name):
    with (root / name).open("a") as handle:
        fcntl.flock(handle, fcntl.LOCK_EX)
        yield


def fingerprint(path, copy_to=None):
    digest = hashlib.sha256()
    size = 0
    with path.open("rb") as handle:
        while chunk := handle.read(1024 * 1024):
            size += len(chunk)
            if copy_to is not None:
                if size > MAX_SOURCE:
                    raise ValueError("Input exceeds the 1 GiB queue limit")
                copy_to.write(chunk)
            digest.update(chunk)
    return digest.hexdigest(), size


def job_key(extension, source_hash, version, recipe_hash, ash_license=None):
    contract = f"{SCHEMA}/{version}/{recipe_hash}/{extension}/{source_hash}"
    if ash_license is not None:
        contract += "/ash-pbr.v1/" + valid_id(ash_license)
    return hashlib.sha256(contract.encode()).hexdigest()


def select_recipe(extension, source_hash, key, archive=RECIPES, ash_license=None):
    # The installer retains root-owned recipe files and matching Blender bundles. A queued
    # input carries no executable code path: its content key identifies the trusted recipe.
    for path in sorted(archive.glob("*/*.py")):
        version = path.parent.name
        if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or not re.fullmatch("[0-9a-f]{64}", path.stem):
            continue
        if job_key(extension, source_hash, version, path.stem, ash_license) == key:
            if path.is_symlink() or fingerprint(path)[0] != path.stem:
                raise ValueError("Installed export recipe checksum mismatch")
            return version, path
    if job_key(extension, source_hash, VERSION, fingerprint(EXPORTER)[0], ash_license) == key:
        return VERSION, EXPORTER
    raise ValueError("No installed export recipe matches this input and job ID")


def valid_id(key):
    if not re.fullmatch("[0-9a-f]{64}", key):
        raise ValueError("Expected a 64-character lowercase hexadecimal job ID")
    return key


def keep_intact_result(root, result):
    # The caller holds publish.lock while deciding whether to keep or move the result.
    if not os.path.lexists(result):
        return False
    if result_intact(result):
        return True
    preserved = Path(tempfile.mkdtemp(prefix=result.name + "-", dir=root / "damaged"))
    result.rename(preserved / "previous")
    return False


def submit(root, source, ash_license=None):
    ext = source.suffix.lower()
    if ext not in FORMATS or not source.is_file():
        raise ValueError("Select a packed .blend or a self-contained .fbx or .glb model")
    with tempfile.TemporaryDirectory(dir=root / "staging") as staging:
        job = Path(staging) / "job"
        job.mkdir()
        with (job / ("source" + ext)).open("xb") as out:
            digest, size = fingerprint(source, out)
        if not size:
            raise ValueError("Empty source")
        key = job_key(ext, digest, VERSION, fingerprint(EXPORTER)[0], ash_license)
        if ash_license is not None:
            (job / "ash-license.sha256").write_text(ash_license, encoding="ascii")
        with lock(root, "publish.lock"):
            if (not keep_intact_result(root, root / "results" / key)
                    and not any((root / name / key).exists() for name in ("queue", "failed"))):
                job.rename(root / "queue" / key)
        return key


def status(root, key):
    valid_id(key)
    result = root / "results" / key
    if os.path.lexists(result):
        return {"state": "ready" if result_intact(result) else "damaged", "directory": str(result)}
    error = root / "failed" / key / "error.txt"
    if error.is_file():
        return {"state": "failed", "error": error.read_text(encoding="utf-8")}
    if (root / "queue" / key).is_dir():
        return {"state": "queued"}
    raise ValueError("Unknown job ID")


def retry(root, key):
    valid_id(key)
    with lock(root, "publish.lock"):
        failed = root / "failed" / key
        if not (failed / "error.txt").is_file():
            raise ValueError("Only a failed job can be retried")
        for marker in ATTEMPTS:
            (failed / marker).unlink(missing_ok=True)
        failed.rename(root / "queue" / key)
        (root / "queue" / key / "error.txt").unlink()


def gltf_integer(value):
    if type(value) is int:
        return value
    # Inspect the exact fractional part before converting. Keep exponent notation
    # within double-precision magnitude to avoid expanding unbounded exponents.
    if isinstance(value, Decimal):
        if value.is_zero():
            return 0
        if value.adjusted() <= 308 and value == value.to_integral_value():
            return int(value)
    return None


def reject_gltf_json_constant(literal):
    raise ValueError(f"glTF model.gltf contains an invalid JSON number: {literal}")


def check_gltf(output):
    try:
        doc = json.loads((output / "model.gltf").read_text(encoding="utf-8"),
                         parse_float=Decimal, parse_constant=reject_gltf_json_constant)
    except RecursionError as error:
        raise ValueError("glTF model.gltf exceeds the JSON nesting limit") from error
    except InvalidOperation as error:
        raise ValueError("glTF model.gltf contains an unsupported numeric literal") from error
    if not isinstance(doc, dict):
        raise ValueError("Expected a glTF document object")
    asset = doc.get("asset")
    buffers = doc.get("buffers")
    images = doc.get("images", [])
    if not isinstance(asset, dict) or asset.get("version") != "2.0" or not isinstance(buffers, list) or not buffers:
        raise ValueError("Missing glTF 2.0 geometry buffer")
    if not isinstance(images, list):
        raise ValueError("Expected a glTF images array")
    buffer_paths = []
    for buffer in buffers:
        if not isinstance(buffer, dict):
            raise ValueError("Expected a glTF buffer object")
        sidecar = gltf_sidecar(output, buffer.get("uri"))
        size = gltf_integer(buffer.get("byteLength"))
        if size is None or size <= 0 or sidecar.stat().st_size != size:
            raise ValueError("glTF buffer length does not match its sidecar")
        buffer_paths.append(sidecar)
    views = doc.get("bufferViews", [])
    if not isinstance(views, list):
        raise ValueError("Expected a glTF bufferViews array")
    for view in views:
        if not isinstance(view, dict):
            raise ValueError("Expected a glTF bufferView object")
        buffer_index = gltf_integer(view.get("buffer"))
        offset = gltf_integer(view.get("byteOffset", 0))
        length = gltf_integer(view.get("byteLength"))
        if (buffer_index is None or not 0 <= buffer_index < len(buffers)
                or offset is None or offset < 0
                or length is None or length <= 0
                or offset + length > buffers[buffer_index]["byteLength"]):
            raise ValueError("glTF bufferView has an invalid buffer or byte range")
        view.update(buffer=buffer_index, byteOffset=offset, byteLength=length)
        if "byteStride" in view:
            stride = gltf_integer(view["byteStride"])
            if stride is None or not 4 <= stride <= 252 or stride % 4:
                raise ValueError("glTF bufferView has an invalid byte stride")
            view["byteStride"] = stride
        if "target" in view:
            target = gltf_integer(view["target"])
            if target is None:
                raise ValueError("glTF bufferView target must be an integer")
            if target == 34963 and "byteStride" in view:  # ELEMENT_ARRAY_BUFFER
                raise ValueError("glTF index bufferView must omit byteStride")
    accessors = doc.get("accessors", [])
    if not isinstance(accessors, list):
        raise ValueError("Expected a glTF accessors array")
    for accessor in accessors:
        if not isinstance(accessor, dict):
            raise ValueError("Expected a glTF accessor object")
        if "bufferView" in accessor:
            index = gltf_integer(accessor["bufferView"])
            if index is None or not 0 <= index < len(views):
                raise ValueError("glTF accessor references a missing or invalid bufferView")
            check_dense_accessor(accessor, views[index])
        elif "byteOffset" in accessor:
            raise ValueError("glTF accessor byteOffset requires a bufferView")
        elif "sparse" not in accessor:
            accessor_layout(accessor, "accessor")
            positive_accessor_count(accessor)
        if "sparse" in accessor:
            sparse = accessor["sparse"]
            if not isinstance(sparse, dict):
                raise ValueError("Expected a glTF sparse accessor object")
            sparse_count = positive_accessor_count(sparse, "sparse accessor")
            accessor_count = positive_accessor_count(accessor)
            if sparse_count > accessor_count:
                raise ValueError("glTF sparse accessor count must not exceed the accessor count")
            sparse_views = {}
            for name in ("indices", "values"):
                source = sparse.get(name)
                index = gltf_integer(source.get("bufferView")) if isinstance(source, dict) else None
                if index is None or not 0 <= index < len(views):
                    raise ValueError(f"glTF sparse accessor {name} references a missing or invalid bufferView")
                if "byteStride" in views[index] or "target" in views[index]:
                    raise ValueError(f"glTF sparse accessor {name} bufferView must omit byteStride and target")
                sparse_views[name] = views[index]
            indices = sparse["indices"]
            component_type = gltf_integer(indices.get("componentType"))
            index_sizes = {5121: 1, 5123: 2, 5125: 4}
            if component_type not in index_sizes:
                raise ValueError("glTF sparse indices require an unsigned integer componentType")
            width = index_sizes[component_type]
            offset = gltf_integer(indices.get("byteOffset", 0))
            view = sparse_views["indices"]
            if (offset is None or offset < 0 or offset % width
                    or view.get("byteOffset", 0) % width
                    or offset + sparse_count * width > view["byteLength"]):
                raise ValueError("glTF sparse indices have an invalid byte offset or range")
            check_sparse_values(accessor, sparse["values"], sparse_views["values"], sparse_count)
            check_sparse_index_values(buffer_paths[view["buffer"]], view.get("byteOffset", 0) + offset,
                                      width, sparse_count, accessor_count)
    for image in images:
        if not isinstance(image, dict):
            raise ValueError("Expected a glTF image object")
        embedded = "bufferView" in image
        if embedded == ("uri" in image):
            raise ValueError("glTF image requires exactly one of uri or bufferView")
        if embedded:
            mime_type = image.get("mimeType")
            if not isinstance(mime_type, str) or not mime_type.strip():
                raise ValueError("glTF embedded image requires a nonempty mimeType")
            index = gltf_integer(image["bufferView"])
            if index is None or not 0 <= index < len(views):
                raise ValueError("glTF embedded image references a missing or invalid bufferView")
            if "byteStride" in views[index]:
                raise ValueError("glTF embedded image bufferView must omit byteStride")
            continue
        gltf_sidecar(output, image["uri"])


def check_sparse_index_values(path, offset, width, count, accessor_count):
    index_struct = struct.Struct({1: "<B", 2: "<H", 4: "<I"}[width])
    previous = -1
    with path.open("rb") as stream:
        stream.seek(offset)
        while count:
            chunk_count = min(count, 16384)
            byte_count = chunk_count * width
            data = stream.read(byte_count)
            if len(data) != byte_count:
                raise ValueError("glTF sparse index values are truncated")
            for (index,) in index_struct.iter_unpack(data):
                if not previous < index < accessor_count:
                    raise ValueError("glTF sparse index values must increase strictly and stay within the accessor count")
                previous = index
            count -= chunk_count


def positive_accessor_count(accessor, section="accessor"):
    count = gltf_integer(accessor.get("count"))
    if count is None or count <= 0:
        raise ValueError(f"glTF {section} count must be a positive integer")
    return count


def check_dense_accessor(accessor, view):
    width, element_stride, last_element_size = accessor_layout(accessor, "accessor")
    count = positive_accessor_count(accessor)
    offset = gltf_integer(accessor.get("byteOffset", 0))
    stride = view.get("byteStride", element_stride)
    if stride < element_stride:
        raise ValueError("glTF accessor has an invalid byte stride")
    if (offset is None or offset < 0
            or offset % width or view.get("byteOffset", 0) % width
            or offset + (count - 1) * stride + last_element_size > view["byteLength"]):
        raise ValueError("glTF accessor has an invalid byte offset or range")
    if accessor["type"].startswith("MAT") and offset % 4:
        raise ValueError("glTF matrix accessor byteOffset requires four-byte alignment")


def gltf_float_bound(value):
    # glTF stores decimal spellings of IEEE-754 single-precision bounds.
    try:
        rounded = struct.unpack("<f", struct.pack("<f", float(value)))[0]
    except OverflowError:
        rounded = math.inf
    if not math.isfinite(rounded):
        raise ValueError("glTF accessor bounds must round to finite FLOAT values")
    return rounded


def accessor_layout(accessor, section):
    component_sizes = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}
    dimensions = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT2": 2, "MAT3": 3, "MAT4": 4}
    component_type = gltf_integer(accessor.get("componentType"))
    shape = accessor.get("type")
    if (component_type not in component_sizes
            or not isinstance(shape, str) or shape not in dimensions):
        raise ValueError(f"glTF {section} requires a valid accessor type and componentType")
    normalized = accessor.get("normalized", False)
    if not isinstance(normalized, bool):
        raise ValueError("glTF accessor normalized must be a boolean")
    if normalized and component_type in (5125, 5126):
        raise ValueError("glTF accessor normalized must be false for UNSIGNED_INT and FLOAT")
    width = component_sizes[component_type]
    dimension = dimensions[shape]
    matrix = shape.startswith("MAT")
    component_count = dimension * dimension if matrix else dimension
    integer_ranges = {
        5120: (-128, 127), 5121: (0, 255),
        5122: (-32768, 32767), 5123: (0, 65535),
        5125: (0, 4294967295),
    }
    integer_range = integer_ranges.get(component_type)
    component_bounds = {}
    for name in ("min", "max"):
        if name not in accessor:
            continue
        bounds = accessor[name]
        if (not isinstance(bounds, list) or len(bounds) != component_count
                or any(type(value) not in (int, Decimal) for value in bounds)):
            raise ValueError(f"glTF accessor {name} must contain {component_count} numeric components")
        if integer_range is not None:
            lower, upper = integer_range
            # The bounds use raw component values even when normalized is true.
            for value in bounds:
                integer = gltf_integer(value)
                if integer is None or not lower <= integer <= upper:
                    raise ValueError(f"glTF accessor {name} must contain integers in [{lower}, {upper}]")
            component_bounds[name] = bounds
        else:
            component_bounds[name] = [gltf_float_bound(value) for value in bounds]
    if ("min" in component_bounds and "max" in component_bounds
            and any(lower > upper for lower, upper in zip(component_bounds["min"], component_bounds["max"]))):
        raise ValueError("glTF accessor min must not exceed max for any component")
    last_element_size = stride = dimension * width
    if matrix:
        column_stride = (last_element_size + 3) // 4 * 4
        stride = dimension * column_stride
        # Only padding between columns is needed to read the final element.
        last_element_size += (dimension - 1) * column_stride
    return width, stride, last_element_size


def check_sparse_values(accessor, values, view, count):
    width, stride, last_element_size = accessor_layout(accessor, "sparse values")
    offset = gltf_integer(values.get("byteOffset", 0))
    if (offset is None or offset < 0 or offset % width
            or view.get("byteOffset", 0) % width
            or offset + (count - 1) * stride + last_element_size > view["byteLength"]):
        raise ValueError("glTF sparse values have an invalid byte offset or range")


def gltf_sidecar(output, uri):
    if not isinstance(uri, str):
        raise ValueError("Missing glTF resource URI")
    location = urlsplit(uri)
    path = PurePosixPath(unquote(location.path))
    sidecar = output / path
    if (location.scheme or location.netloc or location.query or location.fragment
            or path.is_absolute() or ".." in path.parts or "\\" in str(path)
            or not sidecar.is_file()):
        raise ValueError(f"Missing or non-local glTF resource: {uri}")
    return sidecar


def export_files(output):
    directories = [output]
    while directories:
        for path in directories.pop().iterdir():
            mode = path.lstat().st_mode
            if stat.S_ISDIR(mode):
                directories.append(path)
            elif stat.S_ISREG(mode):
                yield path
            else:
                raise ValueError(f"Unexpected output type: {path.name}")


def result_intact(output):
    try:
        if output.is_symlink() or not stat.S_ISREG((output / "receipt.json").lstat().st_mode):
            return False
        record = json.loads((output / "receipt.json").read_text(encoding="utf-8"))
        if record["schema"] != SCHEMA or record["jobId"] != output.name:
            return False
        if "materialVariant" in record or "ownerLicenseEvidenceSha256" in record:
            if (record.get("materialVariant") != "ash-pbr.v1" or record.get("sourceExtension") not in FORMATS
                    or job_key(record["sourceExtension"], valid_id(record["sourceSha256"]), record["blenderVersion"],
                               valid_id(record["exporterSha256"]), valid_id(record["ownerLicenseEvidenceSha256"])) != output.name):
                return False
        files = set()
        for item in record["files"]:
            path = PurePosixPath(item["path"])
            file = output / path
            if (path.is_absolute() or ".." in path.parts or path in files
                    or file.resolve() != file or not stat.S_ISREG(file.lstat().st_mode)
                    or fingerprint(file) != (item["sha256"], item["size"])):
                return False
            files.add(path)
        expected = {p.relative_to(output) for p in export_files(output) if p != output / "receipt.json"}
        if files != expected or not all(PurePosixPath(n) in files for n in ("model.fbx", "model.glb", "model.gltf")):
            return False
        check_gltf(output)
        return True
    except (OSError, ValueError, TypeError, KeyError, RuntimeError):
        return False


def receipt(output, key, source_hash, version, recipe, ash_license=None, source_ext=None):
    files = []
    for path in sorted(export_files(output)):
        digest, size = fingerprint(path)
        if not size:
            raise ValueError(f"Empty output: {path.name}")
        files.append({"path": path.relative_to(output).as_posix(), "size": size, "sha256": digest})
    with (output / "model.fbx").open("rb") as fbx:
        if not fbx.read(23).startswith(b"Kaydara FBX Binary  \x00\x1a\x00"):
            raise ValueError("Invalid binary FBX")
    glb = output / "model.glb"
    with glb.open("rb") as handle:
        if handle.read(12) != struct.pack("<4sII", b"glTF", 2, glb.stat().st_size):
            raise ValueError("Invalid GLB 2.0 header or length")
    check_gltf(output)
    with (output / "receipt.json").open("x", encoding="utf-8") as handle:
        json.dump({"schema": SCHEMA, "jobId": key, "blenderVersion": version,
                   "exporterSha256": fingerprint(recipe)[0], "sourceSha256": source_hash,
                   **({"materialVariant": "ash-pbr.v1", "ownerLicenseEvidenceSha256": ash_license, "sourceExtension": source_ext}
                      if ash_license is not None else {}), "files": files}, handle, indent=2)
        handle.write("\n")


def sandbox(source, output, version, recipe):
    args = ["/usr/bin/bwrap", "--unshare-all", "--die-with-parent", "--new-session", "--cap-drop", "ALL",
            "--clearenv", "--setenv", "HOME", "/tmp", "--setenv", "TMPDIR", "/tmp",
            "--setenv", "PATH", "/blender", "--setenv", "LANG", "C.UTF-8",
            "--setenv", "OPENBLAS_NUM_THREADS", "1", "--proc", "/proc", "--dev", "/dev",
            "--tmpfs", "/tmp", "--dir", "/etc", "--dir", "/input", "--dir", "/tool",
            "--ro-bind", "/usr/lib", "/usr/lib", "--symlink", "usr/lib", "/lib",
            "--ro-bind", "/usr/lib64", "/usr/lib64", "--symlink", "usr/lib64", "/lib64"]
    for common in ("/etc/ld.so.cache", "/etc/fonts", "/usr/share/fonts", "/usr/share/fontconfig",
                   "/usr/share/locale", "/usr/share/color"):
        if Path(common).exists():
            args.extend(["--ro-bind", common, common])
    bundle = f"/opt/worldforge-blender/blender-{version}-linux-x64"
    return [*args, "--ro-bind", bundle, "/blender", "--ro-bind", str(recipe), "/tool/export.py",
            "--ro-bind", str(source), "/input/" + source.name, "--bind", str(output), "/output",
            "--chdir", "/output", "/blender/blender", "--background", "--factory-startup", "--disable-autoexec",
            "--threads", "2", "--python-exit-code", "1", "--python", "/tool/export.py", "--",
            "/input/" + source.name, "/output"]


def process(root, job):
    key = valid_id(job.name)
    working = root / "work" / key
    # A killed process leaves the immutable input queued. Restart from a clean output.
    if working.exists():
        shutil.rmtree(working)
    result = root / "results" / key
    with lock(root, "publish.lock"):
        if keep_intact_result(root, result):
            shutil.rmtree(job)
            return
    working.mkdir()
    output = working / "output"
    output.mkdir()
    log_path = working / "blender.log"
    try:
        sources = [p for p in job.iterdir() if p.name in {"source" + ext for ext in FORMATS}]
        if len(sources) != 1 or not stat.S_ISREG(sources[0].lstat().st_mode):
            raise ValueError("Expected exactly one regular model source")
        source = sources[0]
        source_hash = fingerprint(source)[0]
        license_path = job / "ash-license.sha256"
        ash_license = None
        if os.path.lexists(license_path):
            if license_path.is_symlink() or not license_path.is_file() or license_path.stat().st_size != 64:
                raise ValueError("Invalid material-variant license reference")
            ash_license = valid_id(license_path.read_text(encoding="ascii"))
        version, recipe = select_recipe(source.suffix, source_hash, key, ash_license=ash_license)
        # A hard-killed worker cannot quarantine its input. Limit restarts across service invocations.
        for marker in ATTEMPTS:
            try:
                (job / marker).touch(exist_ok=False)
                break
            except FileExistsError:
                continue
        else:
            raise ValueError("Worker interrupted twice; inspect the source and retry this job explicitly")
        with log_path.open("wb") as log:
            command = sandbox(source, output, version, recipe)
            if ash_license is not None:
                command.append("ash-pbr.v1")
            subprocess.run(command, stdin=subprocess.DEVNULL, stdout=log,
                           stderr=subprocess.STDOUT, check=True, timeout=900)
        receipt(output, key, source_hash, version, recipe, ash_license, source.suffix)
        with lock(root, "publish.lock"):
            output.rename(result)
    except (OSError, ValueError, KeyError, subprocess.SubprocessError) as error:
        tail = ""
        if log_path.exists():
            with log_path.open("rb") as handle:
                handle.seek(max(0, log_path.stat().st_size - 3200))
                tail = handle.read().decode("utf-8", errors="replace")
        reason = f"Blender exit {error.returncode}" if isinstance(error, subprocess.CalledProcessError) else str(error)
        (job / "error.txt").write_text(reason + "\n" + tail, encoding="utf-8")
        with lock(root, "publish.lock"):
            job.rename(root / "failed" / key)
        print(f"failed {key}", flush=True)
    else:
        shutil.rmtree(job)
        print(f"ready {key}", flush=True)
    finally:
        shutil.rmtree(working)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    submission = commands.add_parser("submit")
    submission.add_argument("source", type=Path)
    submission.add_argument("--ash-license", type=Path, help="Create an ash PBR variant and bind its owner-supplied license evidence file")
    for name in ("status", "retry"):
        commands.add_parser(name).add_argument("job_id")
    commands.add_parser("drain")
    args = parser.parse_args()
    os.umask(0o077)
    if os.geteuid() == 0:
        user = pwd.getpwnam("unityarpg")
        os.initgroups(user.pw_name, user.pw_gid)
        os.setgid(user.pw_gid)
        os.setuid(user.pw_uid)
    prepare(ROOT)
    if args.command == "submit":
        ash_license = None
        if args.ash_license is not None:
            if (args.ash_license.is_symlink() or not args.ash_license.is_file()
                    or not 0 < args.ash_license.stat().st_size <= 16 * 1024 * 1024):
                raise ValueError("Expected a nonempty local license evidence file up to 16 MiB")
            ash_license = fingerprint(args.ash_license)[0]
        print(submit(ROOT, args.source, ash_license))
    elif args.command == "status":
        print(json.dumps(status(ROOT, args.job_id), ensure_ascii=False))
    elif args.command == "retry":
        retry(ROOT, args.job_id)
    else:
        with lock(ROOT, "worker.lock"):
            for job in sorted((ROOT / "queue").iterdir()):
                if re.fullmatch("[0-9a-f]{64}", job.name) and job.is_dir() and not job.is_symlink():
                    process(ROOT, job)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError) as exc:
        sys.exit(str(exc))
