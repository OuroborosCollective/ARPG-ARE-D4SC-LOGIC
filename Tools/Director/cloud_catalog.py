"""Private Unity Cloud catalog and version-bound asset intake for the existing Director."""

import contextlib
import hashlib
import json
import os
import re
import shutil
import sys
import tempfile
from collections import Counter, deque
from datetime import datetime, timezone
from pathlib import Path, PurePosixPath
from uuid import UUID


SCHEMA = "ashen.director.cloud-catalog.v1"
CLIENT_COMMIT = "13699105f4fa0aa1ed9b1e9deada9b14849f36e1"
ASSET_ID = re.compile(r"[0-9a-f]{24}")
PAGE_LIMIT = 2000
MAX_FILE_BYTES = 160 * 1024 * 1024
MAX_BUNDLE_BYTES = 400 * 1024 * 1024
MAX_BUNDLE_FILES = 400
MAX_DEPENDENCIES = 80
MAX_PREVIEW_BYTES = 6 * 1024 * 1024
SOURCE_EXTENSIONS = frozenset({
    ".fbx", ".obj", ".mtl", ".glb", ".gltf", ".bin", ".prefab", ".mat",
    ".anim", ".controller", ".overridecontroller", ".png", ".jpg", ".jpeg",
    ".tga", ".dds", ".psd", ".exr", ".hdr", ".tif", ".tiff",
    ".wav", ".ogg", ".mp3", ".aiff",
})
IMAGE_EXTENSIONS = frozenset({".png", ".jpg", ".jpeg"})
FIELDS = (
    "name", "description", "tags", "primaryType", "versionNumber", "status",
    "isFrozen", "updated", "sourceProjectId", "systemMetadata", "metadata",
    "previewFileUrl", "files.filePath", "files.fileSize",
)
CATEGORIES = {
    "buildings": ("Gebäude", "building house wall roof tower castle church door gate window stairs arch floor tavern bridge ruins dungeon gebäude haus mauer tor"),
    "landscape": ("Landschaft", "landscape terrain cliff mountain river lake ground hill soil sand mud rock boulder landscape landschaft fels gelände"),
    "vegetation": ("Vegetation", "tree forest grass plant bush fern flower roots foliage mushroom pflanze baum gras"),
    "characters": ("Personen und Kreaturen", "character humanoid npc human creature monster animal horse wolf bear skeletal skeleton zombie person figur wolf bär"),
    "weapons": ("Waffen", "weapon sword axe bow dagger spear mace halberd crossbow hammer staff waffe schwert axt speer"),
    "armour": ("Rüstung", "armour armor shield helmet cuirass gauntlet greave bracer chestplate boots chainmail rüstung schild helm"),
    "accessories": ("Accessoires", "accessory belt pouch ring necklace amulet backpack earring cloak quiver gürtel ring amulett"),
    "props": ("Umgebungsobjekte", "prop barrel crate chair table shelf bench plank torch candle vase wagon cart book pottery bottle furniture clutter deko fass kiste tisch"),
    "textures": ("Texturen", "texture albedo normalmap roughness metallic heightmap atlas pbr textur"),
    "materials": ("Materialien", "material shader materialien"),
    "images": ("Bilder", "image sprite icon picture image bild"),
    "animations": ("Animationen", "animation locomotion anim animationen"),
    "audio": ("Audio", "audio sound music ambience musik"),
    "effects": ("Effekte", "vfx particle effect decal effekt"),
    "other": ("Weitere Dateien", ""),
}
SYNONYMS = {
    "tor": ("gate", "door", "portal"), "holz": ("wood", "wooden"),
    "stein": ("stone", "rock"), "schild": ("shield",), "tisch": ("table",),
    "mauer": ("wall",), "bogen": ("arch", "bow"), "dach": ("roof",),
    "fass": ("barrel", "cask"), "schwert": ("sword",), "rüstung": ("armor", "armour"),
}
QUALITY_FIELDS = {
    "triangleCount": {"trianglecount", "triangles", "numberoftriangles"},
    "polygonCount": {"polygoncount", "polygons", "numberofpolygons"},
    "vertexCount": {"vertexcount", "vertices", "numberofvertices"},
    "materialCount": {"materialcount", "numberofmaterials"},
    "meshCount": {"meshcount", "numberofmeshes"},
    "instanceCount": {"instancecount", "numberofinstances"},
}


class CatalogError(Exception):
    """An intentional, safe-to-report catalog failure."""


def fail(message):
    raise CatalogError(message)


def clean(value, size=240):
    return " ".join(value.split())[:size] if isinstance(value, str) else ""


def mapping(value):
    return value if isinstance(value, dict) else {}


def words(value):
    value = re.sub(r"([a-zäöü0-9])([A-ZÄÖÜ])", r"\1 \2", value)
    return re.findall(r"[^\W_]+", value.casefold(), flags=re.UNICODE)


def stamp():
    return datetime.now(timezone.utc).isoformat(timespec="seconds")


def asset_key(asset_id, version):
    if not isinstance(asset_id, str) or not ASSET_ID.fullmatch(asset_id):
        fail("INVALID_ASSET_ID")
    if not isinstance(version, str):
        fail("INVALID_ASSET_VERSION")
    try:
        normalized = str(UUID(version))
    except ValueError:
        fail("INVALID_ASSET_VERSION")
    if normalized != version:
        fail("INVALID_ASSET_VERSION")
    return asset_id, version


def safe_relative(value):
    if not isinstance(value, str) or len(value) > 400 or "\\" in value or ":" in value:
        fail("INVALID_CLOUD_FILE_PATH")
    if any(part in ("", ".", "..") or part.endswith((".", " ")) or
           len(part) > 180 or any(ord(char) < 32 for char in part) for part in value.split("/")):
        fail("INVALID_CLOUD_FILE_PATH")
    return PurePosixPath(value)


def quality_stats(row):
    values = {}
    for metadata in (mapping(row.get("metadata")), mapping(row.get("systemMetadata"))):
        for label, amount in metadata.items():
            key = "".join(words(label))
            if isinstance(amount, dict):
                amount = amount.get("value")
            if isinstance(amount, str) and amount.isdecimal() and len(amount) <= 12:
                amount = int(amount)
            if type(amount) is int and 0 <= amount < 10**12:
                for field, names in QUALITY_FIELDS.items():
                    if key in names:
                        values[field] = amount
    return values


def record(row):
    asset_id, version = asset_key(row.get("assetId"), row.get("assetVersion"))
    name = clean(row.get("name")) or asset_id
    tags = sorted({clean(tag, 100) for tag in row.get("tags") or [] if clean(tag, 100)})[:25]
    sysmeta = mapping(row.get("systemMetadata"))
    file_paths = sorted({clean(f.get("filePath"), 300) for f in row.get("files") or []
                         if isinstance(f, dict) and f.get("filePath")})[:40]
    package_folder = next((p.split("/")[1] for p in file_paths if p.startswith("Assets/") and p.count("/") > 1), "")
    primary = clean(row.get("primaryType"))
    signal = set(words(" ".join([name, primary, *tags, *file_paths])))
    groups = [key for key, (_, terms) in CATEGORIES.items() if signal.intersection(terms.split())]
    if primary == "2D Asset" and not {"textures", "images"}.intersection(groups):
        groups.append("images")
    origin = clean(sysmeta.get("copyOrigin"))
    return {
        "assetId": asset_id, "version": version, "name": name, "primaryType": primary,
        "description": clean(row.get("description"), 300), "tags": tags,
        "categories": groups or ["other"], "categoryEvidence": "name_tags_path_type",
        "origin": origin, "packageId": clean(sysmeta.get("assetStorePackage")),
        "packageVersion": clean(str(sysmeta.get("assetStorePackageVersion") or "")),
        "packageFolder": package_folder, "filePaths": file_paths, "quality": quality_stats(row),
        "previewAvailable": bool(row.get("previewFileUrl") or row.get("previewFile")),
        "versionNumber": row["versionNumber"] if type(row.get("versionNumber")) is int else None,
        "updated": clean(row.get("updated"), 80), "frozen": row.get("isFrozen") is True,
        "status": clean(row.get("status")),
    }


def write_json(path, value):
    with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=path.parent, delete=False) as handle:
        temp = Path(handle.name)
        try:
            json.dump(value, handle, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
            handle.flush()
            os.fsync(handle.fileno())
            temp.replace(path)
        finally:
            temp.unlink(missing_ok=True)


def digest(path):
    checksum = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            checksum.update(chunk)
    return checksum.hexdigest()


class UnityCloud:
    def __init__(self, config):
        root = Path(config["clientRoot"]).resolve(strict=True)
        git_dir = root / ".git"
        commit = (git_dir / "HEAD").read_text(encoding="ascii").strip()
        if commit.startswith("ref: "):
            ref = commit[5:]
            if not ref.startswith("refs/"):
                fail("INVALID_UNITY_CLOUD_CLIENT_REF")
            ref_file = git_dir / safe_relative(ref)
            if ref_file.is_file():
                commit = ref_file.read_text(encoding="ascii").strip()
            else:
                suffix = " " + ref
                commit = next((line[:40] for line in (git_dir / "packed-refs").read_text(encoding="ascii").splitlines()
                               if len(line) == 40 + len(suffix) and line.endswith(suffix)), "")
        if commit != CLIENT_COMMIT:
            fail("UNITY_CLOUD_CLIENT_REVISION_MISMATCH")
        sys.path.insert(0, str(root / "Asset_Manager_MCP"))
        os.environ["UAP_MCP_HOME"] = config["authCache"]
        os.environ["UNITY_LOG_PROXY"] = "0"
        from am_utils import am_init, am_rest
        self.api = am_rest
        self.session = am_init.get_session()
        self.org, self.project = config["organizationId"], config["projectId"]

    def pages(self):
        seen_tokens = set()
        token = None
        for _ in range(PAGE_LIMIT):
            pagination = {"limit": 100, "sortingField": "name"}
            if token:
                pagination["token"] = token
            data = self.api._post(self.session, self.api._proj(self.project, "assets", "search"),
                                  json={"pagination": pagination, "includeFields": list(FIELDS)})
            self.api._raise(data)
            payload = data.json()
            if not isinstance(payload.get("assets"), list):
                fail("INVALID_CLOUD_SEARCH_RESPONSE")
            yield payload["assets"]
            token = payload.get("next")
            if not token:
                return
            if not isinstance(token, str) or token in seen_tokens:
                fail("CLOUD_PAGINATION_DID_NOT_ADVANCE")
            seen_tokens.add(token)
        fail("CLOUD_PAGINATION_LIMIT_REACHED")

    def details(self, key):
        response = self.api._get(self.session, self.api._proj(self.project, "assets", key[0], "versions", key[1]),
                                 params={"IncludeFields": list(FIELDS)})
        self.api._raise(response)
        row = record(response.json())
        if (row["assetId"], row["version"]) != key:
            fail("CLOUD_ASSET_IDENTITY_MISMATCH")
        return row

    def files(self, key, dataset_name):
        for dataset in self.api.get_dataset_list(self.session, self.org, self.project, *key):
            if dataset.name == dataset_name:
                for item in self.api.get_file_list(self.session, self.org, self.project, *key, dataset.id):
                    yield dataset.id, item

    def dependencies(self, key):
        for ref in self.api.list_asset_references(self.session, self.org, self.project, *key, "Source"):
            if ref.source_asset_id != key[0] or ref.source_asset_version not in ("", key[1]):
                continue
            if not ref.is_valid:
                fail("INVALID_CLOUD_ASSET_REFERENCE")
            version = ref.target_asset_version
            if not version and ref.target_asset_label:
                target = self.api.get_asset_version_by_label(
                    self.session, self.org, self.project, ref.target_asset_id, ref.target_asset_label,
                )
                if target.id != ref.target_asset_id:
                    fail("CLOUD_DEPENDENCY_IDENTITY_MISMATCH")
                version = target.version
            yield asset_key(ref.target_asset_id, version)

    def download(self, key, dataset, item, path, limit):
        import resource

        if not item.has_bytes:
            fail("CLOUD_FILE_UPLOAD_INCOMPLETE")
        if item.size and item.size > limit:
            fail("CLOUD_FILE_SIZE_LIMIT_EXCEEDED")
        soft, hard = resource.getrlimit(resource.RLIMIT_FSIZE)
        bound = min(x for x in (limit, soft, hard) if x != resource.RLIM_INFINITY)
        try:
            resource.setrlimit(resource.RLIMIT_FSIZE, (bound, hard))
            self.api.download_file(self.session, self.org, self.project, *key, dataset, item.id, str(path))
        finally:
            resource.setrlimit(resource.RLIMIT_FSIZE, (soft, hard))
        size = path.stat().st_size
        if size < 1 or size > limit or item.size and item.size != size:
            fail("CLOUD_FILE_SIZE_MISMATCH")
        return size


def search_rows(rows, query, category, package, offset, limit):
    terms = words(query)
    ranked = []
    for row in rows:
        if category and category not in row["categories"]:
            continue
        if package and package.casefold() not in " ".join((row["packageId"], row["packageFolder"])).casefold():
            continue
        name_words = set(words(row["name"]))
        haystack = set(words(" ".join([row["name"], row["description"], row["primaryType"], row["packageId"],
                                       row["packageFolder"], *row["tags"], *row["filePaths"]])))
        groups = [(term, *SYNONYMS.get(term, ())) for term in terms]
        if not all(any(word.startswith(prefix) for word in haystack for prefix in group) for group in groups):
            continue
        rank = sum(3 if term in name_words else 1 for term in terms if term in haystack)
        ranked.append((-rank, row["name"].casefold(), row["assetId"], row["version"], row))
    ranked.sort(key=lambda hit: hit[:4])
    return len(ranked), [hit[4] for hit in ranked[offset:offset + limit]]


@contextlib.contextmanager
def catalog_workspace(directory):
    import fcntl

    # Serialize allocation and cleanup. Each active transfer keeps a separate
    # directory lock which the kernel drops even on timeout or SIGKILL.
    with (directory / ".allocation.lock").open("a") as guard:
        fcntl.flock(guard, fcntl.LOCK_EX)
        for abandoned in directory.glob(".transfer-*"):
            with contextlib.ExitStack() as cleanup:
                fd = os.open(abandoned, os.O_DIRECTORY | os.O_NOFOLLOW)
                cleanup.callback(os.close, fd)
                try:
                    fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
                except BlockingIOError:
                    continue
                shutil.rmtree(abandoned)
        working = Path(tempfile.mkdtemp(prefix=".transfer-", dir=directory))
        active = os.open(working, os.O_DIRECTORY | os.O_NOFOLLOW)
        try:
            fcntl.flock(active, fcntl.LOCK_EX)
            fcntl.flock(guard, fcntl.LOCK_UN)
            yield working
        finally:
            fcntl.flock(guard, fcntl.LOCK_EX)
            try:
                shutil.rmtree(working)
            finally:
                os.close(active)


class Catalog:
    def __init__(self, config_path):
        if not config_path.is_file():
            fail("CLOUD_CATALOG_NOT_CONFIGURED")
        self.config = json.loads(config_path.read_bytes())
        if self.config.get("schema") != SCHEMA:
            fail("UNSUPPORTED_CLOUD_CATALOG_CONFIG")
        for key in ("organizationId", "projectId"):
            if str(UUID(self.config[key])) != self.config[key]:
                fail("INVALID_CLOUD_SCOPE")
        if not re.fullmatch(r"[0-9]{6,20}", self.config["organizationNumber"]):
            fail("INVALID_CLOUD_SCOPE")
        self.root = config_path.parent / "asset-catalog"
        self.root.mkdir(mode=0o700, exist_ok=True)
        if self.root.is_symlink() or self.root.stat().st_mode & 0o077:
            fail("CLOUD_CATALOG_CACHE_NOT_PRIVATE")
        self.snapshot = self.root / "catalog.json"
        self.cloud = None

    def client(self):
        if self.cloud is None:
            self.cloud = UnityCloud(self.config)
        return self.cloud

    def read(self):
        if not self.snapshot.is_file():
            fail("CLOUD_CATALOG_REFRESH_REQUIRED")
        raw = self.snapshot.read_bytes()
        doc = json.loads(raw)
        if (doc.get("schema"), doc.get("projectId"), doc.get("organizationId")) != (
            SCHEMA, self.config["projectId"], self.config["organizationId"],
        ):
            fail("CLOUD_CATALOG_SNAPSHOT_SCOPE_MISMATCH")
        doc["snapshotSha256"] = hashlib.sha256(raw).hexdigest()
        return doc

    def refresh(self):
        import fcntl

        with (self.root / "refresh.lock").open("a") as lock:
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError:
                fail("CLOUD_CATALOG_REFRESH_IN_PROGRESS")
            counts = {"startedAt": stamp(), "pages": 0, "receivedEntries": 0}
            index = {}
            for page in self.client().pages():
                counts["pages"] += 1
                for item in page:
                    row = record(item)
                    index[row["assetId"], row["version"]] = row
                    counts["receivedEntries"] += 1
            rows = [index[key] for key in sorted(index)]
            metadata = {
                "schema": SCHEMA, "projectId": self.config["projectId"], "organizationId": self.config["organizationId"],
                **counts, "refreshedAt": stamp(), "entries": len(rows),
                "packageEntries": sum(bool(row["packageId"]) for row in rows),
                "packages": len({row["packageId"] for row in rows if row["packageId"]}),
                "previewEntries": sum(row["previewAvailable"] for row in rows),
                "measuredEntries": sum(bool(row["quality"]) for row in rows),
                "categoryCounts": dict(Counter(key for row in rows for key in row["categories"])),
            }
            write_json(self.snapshot, {**metadata, "assets": rows})
            metadata["snapshotSha256"] = digest(self.snapshot)
        return metadata

    def summary(self, doc):
        return {key: value for key, value in doc.items() if key != "assets"}

    def present(self, row):
        base = f"https://cloud.unity.com/organizations/{self.config['organizationNumber']}/projects/{self.config['projectId']}/assets"
        quality = row["quality"]
        return {**row, "cloudUrl": f"{base}?assetId={row['assetId']}:{row['version']}",
                "qualitySource": "Unity Cloud metadata" if quality else None}

    def search(self, args):
        doc = self.read()
        category = args.get("category", "")
        if category and category not in CATEGORIES:
            fail("UNKNOWN_ASSET_CATEGORY")
        offset, limit = args.get("offset", 0), args.get("limit", 20)
        if type(offset) is not int or type(limit) is not int or not 0 <= offset <= PAGE_LIMIT * 100 or not 1 <= limit <= 60:
            fail("INVALID_CATALOG_PAGE")
        count, rows = search_rows(doc["assets"], clean(args.get("query"), 320), category,
                                  clean(args.get("package")), offset, limit)
        return {"total": count, "offset": offset, "entries": doc["entries"], "refreshedAt": doc["refreshedAt"],
                "snapshotSha256": doc["snapshotSha256"],
                "categories": [{"id": key, "name": name} for key, (name, _) in CATEGORIES.items()],
                "assets": [self.present(row) for row in rows]}

    def selected(self, args):
        key = asset_key(args.get("assetId"), args.get("version"))
        doc = self.read()
        row = next((a for a in doc["assets"] if (a["assetId"], a["version"]) == key), None)
        if row is None:
            fail("ASSET_VERSION_NOT_IN_CATALOG")
        expected = args.get("updated")
        if not isinstance(expected, str) or row["updated"] != expected:
            fail("CATALOG_ASSET_CHANGED_RESELECT")
        actual = self.client().details(key)
        if actual["updated"] != expected:
            fail("CLOUD_ASSET_CHANGED_REFRESH")
        return key, actual

    def details(self, args):
        key, row = self.selected(args)
        files = [{"path": f.path, "hasBytes": f.has_bytes} for _, f in self.client().files(key, "Source")]
        deps = [{"assetId": dep[0], "version": dep[1]} for dep in sorted(set(self.client().dependencies(key)))]
        return {"asset": self.present(row), "sourceFiles": files, "dependencies": deps}

    def preview(self, args):
        key, row = self.selected(args)
        options = [(dataset, f) for dataset, f in self.client().files(key, "Preview")
                   if f.has_bytes and safe_relative(f.path).suffix.casefold() in IMAGE_EXTENSIONS]
        if not options:
            fail("NO_PREVIEW_IMAGE_IN_CLOUD")
        dataset, file = min(options, key=lambda pair: pair[1].path)
        directory = self.root / "previews"
        directory.mkdir(mode=0o700, exist_ok=True)
        name = f"{key[0]}-{key[1]}-{hashlib.sha256(row['updated'].encode()).hexdigest()[:16]}"
        dest = directory / (name + safe_relative(file.path).suffix.casefold())
        if not dest.is_file():
            with catalog_workspace(directory) as folder:
                tmp = Path(folder) / dest.name
                self.client().download(key, dataset, file, tmp, MAX_PREVIEW_BYTES)
                with tmp.open("rb") as stream:
                    head = stream.read(8)
                if not (head.startswith(b"\x89PNG\r\n\x1a\n") or head.startswith(b"\xff\xd8\xff")):
                    fail("INVALID_CLOUD_PREVIEW_IMAGE")
                if self.client().details(key)["updated"] != row["updated"]:
                    fail("CLOUD_ASSET_CHANGED_DURING_DOWNLOAD")
                tmp.replace(dest)
        return {"previewPath": str(dest), "sha256": digest(dest), "asset": self.present(row)}

    def stage(self, args):
        if args.get("execute") is not True:
            fail("EXPLICIT_ASSET_STAGE_REQUIRED")
        key, row = self.selected(args)
        client = self.client()
        queue = deque([key])
        inspected = {key: row}
        visited = set()
        planned = []
        while queue:
            current = queue.popleft()
            if current in visited:
                continue
            visited.add(current)
            if len(visited) > MAX_DEPENDENCIES:
            if len(visited) - 1 > MAX_DEPENDENCIES:
                fail("CLOUD_ASSET_DEPENDENCY_LIMIT_EXCEEDED")
            if current not in inspected:
                inspected[current] = client.details(current)
            source = list(client.files(current, "Source"))
            if not source or not any(not f.path.casefold().endswith(".meta") for _, f in source):
                fail("CLOUD_ASSET_SOURCE_FILES_MISSING")
            paired = {f.path for _, f in source}
            for dataset, item in source:
                path = safe_relative(item.path)
                if path.suffix.casefold() == ".meta":
                    if item.path[:-5] not in paired:
                        fail("CLOUD_ASSET_ORPHAN_META")
                    kind = path.with_suffix("").suffix.casefold()
                else:
                    kind = path.suffix.casefold()
                if kind not in SOURCE_EXTENSIONS:
                    fail("UNSUPPORTED_CLOUD_SOURCE_FORMAT:" + (kind or "none"))
                if not item.has_bytes:
                    fail("CLOUD_FILE_UPLOAD_INCOMPLETE")
                planned.append((current, dataset, item, path))
            if len(planned) > MAX_BUNDLE_FILES:
                fail("CLOUD_ASSET_FILE_LIMIT_EXCEEDED")
            queue.extend(sorted(set(client.dependencies(current))))

        directory = self.root / "staged"
        directory.mkdir(mode=0o700, exist_ok=True)
        identity = [[*k, inspected[k]["updated"]] for k in sorted(inspected)]
        name = f"{key[0]}-{key[1]}-{hashlib.sha256(json.dumps(identity).encode()).hexdigest()[:20]}"
        destination = directory / name
        with catalog_workspace(directory) as working:
            temp = Path(working) / "bundle"
            temp.mkdir(mode=0o700)
            bundle_files = []
            occupied = set()
            total = 0
            for current, dataset, item, path in planned:
                if path.as_posix().casefold() in occupied:
                    fail("CLOUD_ASSET_SOURCE_PATH_CONFLICT")
                occupied.add(path.as_posix().casefold())
                file = temp / "source" / path
                file.parent.mkdir(parents=True, exist_ok=True)
                room = min(MAX_FILE_BYTES, MAX_BUNDLE_BYTES - total)
                if room < 1:
                    fail("CLOUD_ASSET_BUNDLE_SIZE_LIMIT_EXCEEDED")
                size = client.download(current, dataset, item, file, room)
                total += size
                bundle_files.append({"path": path.as_posix(), "bytes": size, "sha256": digest(file),
                                     "assetId": current[0], "version": current[1]})
            if any(client.details(k)["updated"] != details["updated"] for k, details in inspected.items()):
                fail("CLOUD_ASSET_CHANGED_DURING_DOWNLOAD")
            manifest = {"schema": SCHEMA, "projectId": self.config["projectId"], "assetId": key[0],
                        "version": key[1], "updated": row["updated"], "name": row["name"],
                        "packageId": row["packageId"], "packageVersion": row["packageVersion"],
                        "files": sorted(bundle_files, key=lambda f: f["path"]), "bytes": total,
                        "dependencyCount": len(visited) - 1}
            write_json(temp / "manifest.json", manifest)
            try:
                temp.rename(destination)
            except OSError:
                if not (destination / "manifest.json").is_file():
                    raise
                existing = json.loads((destination / "manifest.json").read_bytes())
                if existing != manifest or any(digest(destination / "source" / f["path"]) != f["sha256"] for f in bundle_files):
                    fail("CLOUD_ASSET_STAGE_CONTENT_DRIFT")
        return {"bundlePath": str(destination), "manifestSha256": digest(destination / "manifest.json"), **manifest}


def execute(config_path, args):
    catalog = Catalog(config_path)
    action = args.get("action")
    if action == "refresh":
        return catalog.refresh()
    if action == "status":
        return catalog.summary(catalog.read())
    if action == "search":
        return catalog.search(args)
    if action == "details":
        return catalog.details(args)
    if action == "preview":
        return catalog.preview(args)
    if action == "stage":
        return catalog.stage(args)
    fail("UNKNOWN_CLOUD_CATALOG_ACTION")


def bind_director_lifetime(parent_pid):
    # The catalog runs on the Linux Director host. The kernel also releases
    # the worker's file locks when the Director is killed during a transfer.
    import ctypes
    import signal

    pr_set_pdeathsig = 1
    libc = ctypes.CDLL(None, use_errno=True)
    if libc.prctl(pr_set_pdeathsig, signal.SIGKILL, 0, 0, 0) != 0:
        raise OSError(ctypes.get_errno(), "cannot bind catalog worker lifetime")
    if os.getppid() != parent_pid:
        # The Director may already have exited before prctl was installed.
        sys.exit(1)


def main():
    try:
        if len(sys.argv) == 3:
            bind_director_lifetime(int(sys.argv[2]))
        args = json.load(sys.stdin)
        data = execute(Path(sys.argv[1]), args)
        result = {"ok": True, "action": "asset_catalog", "data": data}
    except CatalogError as error:
        result = {"ok": False, "action": "asset_catalog", "error": str(error)}
    except Exception as error:
        response = getattr(error, "response", None)
        status = getattr(response, "status_code", None)
        result = {"ok": False, "action": "asset_catalog", "error": type(error).__name__, "httpStatus": status}
    print(json.dumps(result, ensure_ascii=False))


if __name__ == "__main__":
    main()
