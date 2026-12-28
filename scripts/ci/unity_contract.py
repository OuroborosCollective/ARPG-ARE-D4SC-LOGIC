"""Fail-closed *static* checks for a Unity project and Android APK artifacts.

Neither this module nor its tests execute the Unity Editor or prove that an
APK launches. They validate wiring and produce a SHA-bound artifact receipt.
"""

import argparse
import hashlib
import json
import lzma
import os
from pathlib import Path
import re
import stat
import struct
import sys
import tempfile
from urllib.parse import urlsplit
import zipfile
import zlib

VERSION = '6000.7.1f1'
VERSION_WITH_REVISION = f'{VERSION} (d6f3d73be958)'
PACKAGE_NAME = re.compile(r'[a-z0-9._-]+')
REQUIRED_FILES = (
    'ProjectSettings/ProjectVersion.txt',
    'Packages/manifest.json',
    'Assets/Editor/ArpgBuildTools.cs',
    'Assets/Scripts/Runtime/ArenaRuntime.cs',
    'Assets/Scripts/Core/ArpgSimulation.cs',
    'Assets/Tests/PlayMode/ArenaBootSmokeTests.cs',
    '.github/workflows/unity-playmode-smoke.yml',
    '.github/workflows/unity-android-build.yml',
)


def _unique_manifest_object(pairs):
    fields = {}
    for key, value in pairs:
        if key in fields:
            raise ValueError(f'Duplicate Unity manifest key: {key!r}')
        fields[key] = value
    return fields


def _reject_manifest_constant(token):
    raise ValueError(f'Invalid JSON constant in Unity manifest: {token}')


def _validate_manifest_unicode(manifest):
    # json.loads combines valid escaped pairs but preserves lone surrogate code units.
    surrogate = re.compile(r'[\ud800-\udfff]')
    pending = [manifest]
    while pending:
        item = pending.pop()
        if isinstance(item, dict):
            pending.extend(item)
            pending.extend(item.values())
        elif isinstance(item, list):
            pending.extend(item)
        elif isinstance(item, str) and surrogate.search(item):
            raise ValueError('Unity manifest contains an unpaired Unicode surrogate')


def _has_playmode_pr_trigger(workflow):
    # Check the repository's block-style event mapping. A matching key in a
    # job, a script, or an event's inputs cannot enable the PR trigger.
    lines = [line for line in workflow.removeprefix('\ufeff').splitlines()
             if (content := line.lstrip(' \t')) and not content.startswith('#')]
    # One workflow is one YAML document. Only outer document markers can
    # surround its mapping; a boundary inside it must never hide other content.
    if lines and re.fullmatch(r'---(?:[ \t]+(?:#.*)?)?', lines[0]):
        lines = lines[1:]
    if lines and re.fullmatch(r'\.\.\.(?:[ \t]+(?:#.*)?)?', lines[-1]):
        lines = lines[:-1]
    if any(re.match(r'(?:---|\.\.\.)(?=[ \t]|$)', line) for line in lines):
        return False
    on_key = re.compile(r"""(?:on|'on'|"on")[ \t]*:(.*)""")
    # Include inline values when looking for a second top-level key.
    event_blocks = [(index, match[1]) for index, line in enumerate(lines)
                    if (match := on_key.fullmatch(line))]
    if len(event_blocks) != 1:
        return False
    (index, value), = event_blocks
    # A comment immediately after the colon is not a YAML mapping value.
    if not re.fullmatch(r"(?:[ \t]+(?:#.*)?)?", value):
        return False

    event_indent = None
    event_names = set()
    in_pull_request = False
    event_key = re.compile(r"""([a-z_]+|'[a-z_]+'|"[a-z_]+")[ \t]*:((?:[ \t].*)?)""")
    # The workflow delegates skipping to the base branch classifier. Event
    # options could suppress the run before that classifier gets to execute.
    empty_event = re.compile(r"(?:[ \t]+\{[ \t]*\})?(?:[ \t]+#.*)?[ \t]*")
    for line in lines[index + 1:]:
        stripped = line.lstrip(' ')
        indent = len(line) - len(stripped)
        # A tab cannot indent an event key. Deeper tabs may be scalar content.
        if stripped.startswith('\t') and (event_indent is None or indent <= event_indent):
            return False
        if indent == 0:
            break
        if event_indent is None:
            event_indent = indent
        elif indent < event_indent:
            # Only a top-level line can close the event mapping.
            return False
        if indent == event_indent:
            # Every direct entry must be a key in the block event mapping.
            match = event_key.fullmatch(stripped)
            if match is None:
                return False
            event_name = match[1][1:-1] if match[1][0] in ("'", '"') else match[1]
            if event_name in event_names:
                return False
            event_names.add(event_name)
            in_pull_request = event_name == 'pull_request'
            if in_pull_request and not empty_event.fullmatch(match[2]):
                return False
        elif in_pull_request and indent > event_indent:
            return False
    return 'pull_request' in event_names


def _is_registry_url(value):
    # urlsplit tolerates or strips some malformed characters; reject them first.
    if not isinstance(value, str) or any(
        c.isspace() or ord(c) < 32 or c in '\\\x7f<>"{}|^`' for c in value
    ):
        return False
    # urlsplit does not validate percent escapes in the URL components.
    if re.search(r'%(?![0-9A-Fa-f]{2})', value):
        return False
    try:
        parsed = urlsplit(value)
        port = parsed.port  # Access validates the optional port.
    except ValueError:
        return False
    userinfo, _, host_and_port = parsed.netloc.rpartition('@')
    # urlsplit tolerates some raw delimiters in userinfo. Brackets may only
    # enclose the entire host, followed by an optional port (RFC 3986).
    if any(character in userinfo for character in '@[]'):
        return False
    if ('[' in host_and_port or ']' in host_and_port) and not re.fullmatch(
        r'\[[^\[\]]+\](?::[0-9]*)?', host_and_port
    ):
        return False
    if any('[' in component or ']' in component
           for component in (parsed.path, parsed.query, parsed.fragment)):
        return False
    return parsed.scheme in ('http', 'https') and bool(parsed.hostname) and port != 0


def _scoped_registry_errors(registries):
    if not isinstance(registries, list):
        return ['Unity manifest scopedRegistries must be an array']

    def nonblank_string(value):
        return isinstance(value, str) and bool(value.strip())

    errors = []
    for index, registry in enumerate(registries):
        if not isinstance(registry, dict):
            errors.append(f'Unity scoped registry at index {index} must be an object')
            continue
        if not nonblank_string(registry.get('name')):
            errors.append(f'Invalid Unity scoped registry name at index {index}')
        if not _is_registry_url(registry.get('url')):
            errors.append(f'Invalid Unity scoped registry url at index {index}')
        scopes = registry.get('scopes')
        if not isinstance(scopes, list) or any(not nonblank_string(scope) for scope in scopes):
            errors.append(f'Invalid Unity scoped registry scopes at index {index}')
    return errors


def inspect_project(root):
    """Report static wiring errors; empty result does not imply successful build."""
    root = Path(root)
    errors = []
    files = {}
    source_errors = []
    for relative in REQUIRED_FILES:
        p = root / relative
        try:
            # Unlike is_file(), stat() distinguishes permission errors from absence.
            if not stat.S_ISREG(p.stat().st_mode):
                errors.append('Missing source file: ' + relative)
                continue
            text = p.read_text(encoding='utf-8')
            if '\x00' in text:
                source_errors.append('Source file contains a NUL byte: ' + relative)
                continue
            if not text.removeprefix('\ufeff').strip():
                source_errors.append('Source file is blank: ' + relative)
                continue
            files[relative] = text
        except (FileNotFoundError, NotADirectoryError):
            errors.append('Missing source file: ' + relative)
        except UnicodeDecodeError:
            source_errors.append('Source file is not valid UTF-8: ' + relative)
        except OSError:
            source_errors.append('Cannot read source file: ' + relative)
    if source_errors:
        # The wiring checks below require nonblank, decoded source text.
        return errors + source_errors
    ver = files.get('ProjectSettings/ProjectVersion.txt', '').removeprefix('\ufeff')
    editor_versions = re.findall(r'^m_EditorVersion[ \t]*:([^\n]*)$', ver, re.MULTILINE)
    if [value.strip() for value in editor_versions] != [VERSION]:
        errors.append('Pinned Unity version does not match ' + VERSION)
    else:
        editor_revisions = re.findall(r'^m_EditorVersionWithRevision[ \t]*:([^\n]*)$', ver, re.MULTILINE)
        if [value.strip() for value in editor_revisions] != [VERSION_WITH_REVISION]:
            errors.append('Pinned Unity revision does not match ' + VERSION_WITH_REVISION)
    try:
        manifest = json.loads(
            files.get('Packages/manifest.json', '{}'),
            object_pairs_hook=_unique_manifest_object,
            parse_constant=_reject_manifest_constant,
        )
        _validate_manifest_unicode(manifest)
    except (ValueError, RecursionError):
        errors.append('Invalid Unity packages manifest')
    else:
        dependencies = manifest.get('dependencies', {}) if isinstance(manifest, dict) else None
        if not isinstance(dependencies, dict):
            errors.append('Invalid Unity packages manifest')
        else:
            if 'com.unity.test-framework' not in dependencies:
                errors.append('Unity Test Framework package is missing')
            for package, reference in dependencies.items():
                if not PACKAGE_NAME.fullmatch(package):
                    errors.append(f'Invalid Unity package name: {package!r}')
                # References can also be paths or Git URLs; do not require a registry version.
                if not isinstance(reference, str) or not reference.strip() or '\x00' in reference:
                    errors.append(f'Invalid Unity package reference: {package!r}')
        if isinstance(manifest, dict) and 'scopedRegistries' in manifest:
            errors.extend(_scoped_registry_errors(manifest['scopedRegistries']))
        if isinstance(manifest, dict) and 'testables' in manifest:
            testables = manifest['testables']
            if not isinstance(testables, list):
                errors.append('Unity manifest testables must be an array')
            else:
                # Packages listed here need not be direct dependencies (e.g. embedded packages).
                for index, package in enumerate(testables):
                    if not isinstance(package, str) or not PACKAGE_NAME.fullmatch(package):
                        errors.append(f'Invalid Unity testables package name at index {index}: {package!r}')
    ed = files.get('Assets/Editor/ArpgBuildTools.cs', '')
    for guard in ('BuildAndroidApk', 'BuildReportGuard', 'BuildPipeline.BuildPlayer',
                  'BuildResult.Succeeded', 'BuildTarget.Android', 'AndroidArchitecture.ARM64',
                  'ScriptingImplementation.IL2CPP', 'Builds/ARE-Ashen-Crypt.apk'):
        if guard not in ed:
            errors.append('Missing Android build method requirement: ' + guard)
    play = files.get('.github/workflows/unity-playmode-smoke.yml', '')
    if not _has_playmode_pr_trigger(play):
        errors.append('Unity playmode smoke must have pull_request trigger')
    # Owner decision 2026-12-17 (option A): pull requests that cannot change the Unity project skip the licence queue,
    # but only by main's own rule, never because the classification failed, and a replaced run stops before activation.
    if 'git show "$BASE_SHA:scripts/ci/unity_relevant.py"' not in play:
        errors.append('Unity PlayMode skip must use the base branch classifier, not the pull request copy')
    if "needs.changes.result != 'success' || " not in play:
        errors.append('Unity PlayMode skip must fail closed when the classification job fails')
    stop = play.find('- name: Stop a run that a newer push replaced')
    runner = play.find('game-ci/unity-test-runner')
    if stop < 0 or runner < 0 or stop > runner:
        errors.append('A superseded Unity PlayMode run must stop before the licence is activated')
    if 'for attempt in 1 2 3' not in play or '^[0-9a-f]{40}$' not in play:
        errors.append('The superseded check must retry and compare only a validated head commit SHA')
    for wfname in ('.github/workflows/unity-playmode-smoke.yml',
                  '.github/workflows/unity-android-build.yml'):
        wf = files.get(wfname, '')
        expected_count = 2 if wfname.endswith('unity-playmode-smoke.yml') else 1
        editor_pins = re.findall(r"(?m)^[ \t]*unityVersion:[ \t]*'([^']+)'[ \t]*$", wf)
        if editor_pins != [VERSION] * expected_count:
            errors.append('Unity workflow editor pin mismatch in ' + wfname)
        if 'Fail closed if Unity credentials are missing' not in wf:
            errors.append('Missing credential guard in ' + wfname)
        if wfname == '.github/workflows/unity-playmode-smoke.yml':
            # PlayMode uses the repository's Personal-license credentials path.
            # UNITY_LICENSE may be declared as an empty optional fallback, but
            # it must not replace the required email/password guard.
            if any(token not in wf for token in ('UNITY_EMAIL', 'UNITY_PASSWORD')):
                errors.append('Missing explicit credentials env in ' + wfname)
        elif 'UNITY_LICENSE' not in wf or 'UNITY_EMAIL' not in wf or 'UNITY_PASSWORD' not in wf:
            errors.append('Missing explicit license env in ' + wfname)
    android = files.get('.github/workflows/unity-android-build.yml', '')
    if re.findall(r'(?:^|\s)--unity-version[ \t]+([^\s\\]+)', android) != [VERSION]:
        errors.append('Android receipt editor pin mismatch')
    if 'apk-receipt' not in android or 'apk-receipt.json' not in android:
        errors.append('Missing SHA-bound APK artifact receipt verification')
    if 'if-no-files-found: error' not in android:
        errors.append('Missing fail-closed artifact upload check')
    if 'github.sha' not in android:
        errors.append('Missing source SHA binding')
    return errors


def _zip64_extra(extra):
    offset = 0
    while offset + 4 <= len(extra):
        field_id, length = struct.unpack_from('<HH', extra, offset)
        offset += 4
        if offset + length > len(extra):
            break
        if field_id == 1:
            return extra[offset:offset + length]
        offset += length
    return None


def _local_zip_sizes(apk, header):
    compressed, uncompressed, name_length, extra_length = struct.unpack_from('<IIHH', header, 18)
    requires_zip64 = 0xffffffff in (compressed, uncompressed)
    if not extra_length and not requires_zip64:
        return compressed, uncompressed

    # Python 3.10 can write both actual 32-bit sizes and the corresponding
    # ZIP64 pair. Each recorded size must agree with the central directory.
    apk.seek(name_length, os.SEEK_CUR)
    extra = apk.read(extra_length)
    if len(extra) != extra_length:
        return None
    zip64 = _zip64_extra(extra)
    if zip64 is None:
        return None if requires_zip64 else (compressed, uncompressed)
    if len(zip64) < 16:
        return None
    uncompressed64, compressed64 = struct.unpack_from('<QQ', zip64)
    if compressed not in (0xffffffff, compressed64) or uncompressed not in (0xffffffff, uncompressed64):
        return None
    return compressed64, uncompressed64


def _descriptor_matches(apk, header, entry, boundary):
    name_length, extra_length = struct.unpack_from('<HH', header, 26)
    extra_start = entry.header_offset + len(header) + name_length
    descriptor_start = extra_start + extra_length + entry.compress_size
    if descriptor_start + 12 > boundary:
        return False
    apk.seek(extra_start)
    zip64 = _zip64_extra(apk.read(extra_length)) is not None
    zip64 |= max(entry.compress_size, entry.file_size) > 0xffffffff
    expected = struct.pack('<IQQ' if zip64 else '<III',
                           entry.CRC, entry.compress_size, entry.file_size)
    apk.seek(descriptor_start)
    data = apk.read(min(len(expected) + 4, boundary - descriptor_start))
    # A signature is optional, and an unsigned descriptor's CRC can equal it.
    return data.startswith(expected) or data.startswith(b'PK\x07\x08' + expected)


def _verify_deflate(apk, header, entry, kind):
    # ZipExtFile can stop at the declared file size without consuming the
    # whole compressed stream. Require its end marker and exact input size.
    name_length, extra_length = struct.unpack_from('<HH', header, 26)
    apk.seek(entry.header_offset + len(header) + name_length + extra_length)
    inflater = zlib.decompressobj(-zlib.MAX_WBITS)
    remaining = entry.compress_size
    pending = b''
    size = crc = 0
    while not inflater.eof:
        if not pending and remaining:
            pending = apk.read(min(64 * 1024, remaining))
            if not pending:
                break
            remaining -= len(pending)
        limit = min(1024 * 1024, entry.file_size - size + 1)
        chunk = inflater.decompress(pending, limit)
        pending = inflater.unconsumed_tail
        size += len(chunk)
        if size > entry.file_size:
            raise ValueError(f'{kind} ZIP entry size mismatch: ' + entry.filename)
        crc = zlib.crc32(chunk, crc)
        if not remaining and not pending and len(chunk) < limit:
            break
    if not inflater.eof or inflater.unused_data or remaining:
        raise ValueError(f'{kind} ZIP invalid DEFLATE stream: ' + entry.filename)
    if crc != entry.CRC:
        raise zipfile.BadZipFile('Bad CRC for ' + entry.filename)
    return size


_BUNDLE_REQUIRED = frozenset({
    'BundleConfig.pb', 'base/manifest/AndroidManifest.xml', 'base/dex/classes.dex',
    'base/lib/arm64-v8a/libil2cpp.so', 'base/lib/arm64-v8a/libunity.so',
})
_WINDOWS_REQUIRED = frozenset({
    'ARE Ashen Crypt.exe', 'UnityPlayer.dll', 'ARE Ashen Crypt_Data/globalgamemanagers',
    'ARE Ashen Crypt_Data/Managed/AreArpg.Runtime.dll',
    'ARE Ashen Crypt_Data/Managed/AreArpg.Core.dll',
})


def inspect_apk(path):
    """Check the existing arm64 APK profile without executing it."""
    return inspect_player_archive(path, 'APK')


def inspect_player_archive(path, kind):
    """Verify ZIP structure, payloads and mandatory files, without installing or running the game."""
    if kind not in ('APK', 'AAB', 'Windows'):
        raise ValueError('Unknown player archive type')
    path = Path(path)
    if not path.is_file():
        raise ValueError(f'{kind} missing or suspiciously small')

    def file_identity(metadata):
        # Ignore access time: reading the file can update it.
        return (metadata.st_dev, metadata.st_ino, metadata.st_size,
                metadata.st_mtime_ns, metadata.st_ctime_ns)

    digest = hashlib.sha256()
    with path.open('rb') as apk:
        initial = os.fstat(apk.fileno())
        if initial.st_size < 1024:
            raise ValueError(f'{kind} missing or suspiciously small')
        if not zipfile.is_zipfile(apk):
            raise ValueError(f'{kind} does not have a valid ZIP container')
        with zipfile.ZipFile(apk) as zf:
            names = set()
            nonempty_names = set()
            for entry in zf.infolist():
                # zipfile truncates filename at NUL; use the original name to
                # ensure a malformed entry cannot count as a required player file.
                if '\x00' in entry.orig_filename:
                    raise ValueError(f'{kind} ZIP entry name contains a NUL byte: {entry.orig_filename!r}')
                if entry.flag_bits & 0x1:  # ZIP general-purpose encryption flag.
                    raise ValueError(f'{kind} contains an encrypted ZIP entry')
                if entry.filename in names:
                    raise ValueError(f'{kind} duplicate ZIP entry: ' + entry.filename)
                names.add(entry.filename)
                if entry.file_size > 0:
                    nonempty_names.add(entry.filename)
            if kind == 'APK':
                if 'AndroidManifest.xml' not in nonempty_names:
                    raise ValueError(f'{kind} missing or empty Android manifest')
                if 'classes.dex' not in nonempty_names:
                    raise ValueError(f'{kind} missing or empty primary DEX (classes.dex)')
                if not {'lib/arm64-v8a/libil2cpp.so', 'lib/arm64-v8a/libunity.so'} <= nonempty_names:
                    raise ValueError(f'{kind} missing or empty arm64 Unity IL2CPP runtime')
            else:
                required = _BUNDLE_REQUIRED if kind == 'AAB' else _WINDOWS_REQUIRED
                if not required <= nonempty_names:
                    raise ValueError(f'{kind} missing or empty required player files')
            # Only read ZIP payloads once the required entries are present.
            offsets = sorted(entry.header_offset for entry in zf.infolist())
            boundaries = dict(zip(offsets, offsets[1:] + [zf.start_dir]))
            try:
                for entry in zf.infolist():
                    # zipfile validates payloads with central directory metadata.
                    # Check the corresponding local fields before reading the payload.
                    apk.seek(entry.header_offset)
                    header = apk.read(30)
                    if len(header) != 30 or header[:4] != b'PK\x03\x04':
                        raise ValueError(f'{kind} corrupt ZIP entry: ' + entry.filename)
                    # zipfile uses the central directory encryption flag when opening a payload.
                    local_flags = int.from_bytes(header[6:8], 'little')
                    if local_flags & 0x1:
                        raise ValueError(f'{kind} contains an encrypted ZIP entry')
                    # zipfile checks this flag only in the central directory.
                    if (local_flags | entry.flag_bits) & (1 << 5):
                        raise ValueError(f'{kind} ZIP unsupported compressed patch data: ' + entry.filename)
                    if int.from_bytes(header[8:10], 'little') != entry.compress_type:
                        raise ValueError(f'{kind} ZIP compression method mismatch: ' + entry.filename)
                    descriptor_flag = 0x08
                    if (local_flags ^ entry.flag_bits) & descriptor_flag:
                        raise ValueError(f'{kind} ZIP data descriptor flag mismatch: ' + entry.filename)
                    # With a data descriptor, the local CRC and sizes may be placeholders.
                    if not (local_flags & descriptor_flag):
                        if int.from_bytes(header[14:18], 'little') != entry.CRC:
                            raise ValueError(f'{kind} ZIP local CRC mismatch: ' + entry.filename)
                        if _local_zip_sizes(apk, header) != (entry.compress_size, entry.file_size):
                            raise ValueError(f'{kind} ZIP local size mismatch: ' + entry.filename)
                    elif not _descriptor_matches(apk, header, entry, boundaries[entry.header_offset]):
                        raise ValueError(f'{kind} ZIP data descriptor mismatch: ' + entry.filename)
                    # STORE copies bytes unchanged; zipfile can stop at the declared
                    # uncompressed size even if more stored bytes are present.
                    if entry.compress_type == zipfile.ZIP_STORED and entry.compress_size != entry.file_size:
                        raise ValueError(f'{kind} ZIP stored size mismatch: ' + entry.filename)
                    size = 0
                    with zf.open(entry) as payload:
                        # Opening checks the local name and prevents entry overlaps.
                        if entry.compress_type != zipfile.ZIP_DEFLATED:
                            for chunk in iter(lambda: payload.read(1024 * 1024), b''):
                                size += len(chunk)
                    if entry.compress_type == zipfile.ZIP_DEFLATED:
                        size = _verify_deflate(apk, header, entry, kind)
                    if size != entry.file_size:
                        raise ValueError(f'{kind} ZIP entry size mismatch: ' + entry.filename)
                    # Preserve corruption diagnostics above. A sound ZIP payload is
                    # unsupported by our packaging tools if its method is neither STORE nor DEFLATE.
                    if entry.compress_type not in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED):
                        target = 'Android' if kind != 'Windows' else 'Windows'
                        raise ValueError(f'{kind} ZIP compression method {entry.compress_type} '
                                         f'is not supported by {target}: {entry.filename}')
            except zipfile.BadZipFile as error:
                raise ValueError(f'{kind} corrupt ZIP entry: ' + entry.filename) from error
            except NotImplementedError as error:
                raise ValueError(f'{kind} contains an unsupported ZIP compression method') from error
            except zlib.error as error:
                raise ValueError(f'{kind} contains invalid DEFLATE data') from error
            except lzma.LZMAError as error:
                raise ValueError(f'{kind} contains invalid LZMA data') from error
            except OSError as error:
                # ZIP payload reads (including BZIP2 decoding) may raise OSError.
                raise ValueError(f'Cannot read {kind} ZIP entry: {entry.filename}: {error}') from error
        apk.seek(0)
        for chunk in iter(lambda: apk.read(1024 * 1024), b''):
            digest.update(chunk)
        try:
            current = path.stat()
        except FileNotFoundError as error:
            raise ValueError(f'{kind} changed during inspection') from error
        if file_identity(initial) != file_identity(current):
            raise ValueError(f'{kind} changed during inspection')
    return {'size_bytes': initial.st_size, 'sha256': digest.hexdigest()}


def create_apk_receipt(apk_path, receipt_path, source_sha, unity_version, run_id):
    """Bind an inspected artifact to a known full Git commit SHA and a CI run ID."""
    if re.fullmatch('[0-9a-f]{40}', source_sha) is None:
        raise ValueError('source revision must be an exact 40-digit hexadecimal commit SHA')
    if unity_version != VERSION:
        raise ValueError('Unity Editor version mismatch')
    run_id = str(run_id)
    if not re.fullmatch(r'[1-9][0-9]*', run_id):
        raise ValueError('GitHub Actions run ID must be a positive ASCII decimal integer')
    target = Path(receipt_path)
    try:
        same_file = target.samefile(apk_path)
    except FileNotFoundError:
        same_file = False
    if same_file:
        raise ValueError('receipt path points to the input APK')
    result = inspect_apk(apk_path)
    receipt = {
        'schema': 'are.arpg.android-build-receipt.v1',
        'artifact_name': Path(apk_path).name,
        'source_commit_sha': source_sha,
        'unity_editor_version': unity_version,
        'github_actions_run_id': run_id,
        'apk_sha256': result['sha256'],
        'apk_size_bytes': result['size_bytes'],
        'signature_status': 'not-verified',
        'android_install_status': 'not-verified',
        'android_runtime_status': 'not-verified',
    }
    target.parent.mkdir(parents=True, exist_ok=True)
    # Publish complete JSON without opening the destination or following its symlinks.
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(
            mode='w', encoding='utf-8', dir=target.parent, delete=False,
        ) as output:
            temporary = Path(output.name)
            output.write(json.dumps(receipt, sort_keys=True, indent=2) + '\n')
        temporary.replace(target)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)
    return receipt


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('command', choices=('preflight', 'apk-receipt'))
    parser.add_argument('--project', type=Path, default=Path('.'))
    parser.add_argument('--apk', type=Path)
    parser.add_argument('--receipt', type=Path)
    parser.add_argument('--source-sha')
    parser.add_argument('--unity-version', default=VERSION)
    parser.add_argument('--run-id')
    args = parser.parse_args()
    if args.command == 'preflight':
        problems = inspect_project(args.project)
        if problems:
            for p in problems:
                print('PREFLIGHT ERROR: ' + p)
            return 1
        print('Static Unity/Android configuration contract PASS; actual Unity runtime UNVERIFIED')
        return 0
    if not all((args.apk, args.receipt, args.source_sha, args.run_id)):
        parser.error('apk-receipt requires --apk --receipt --source-sha --run-id')
    try:
        receipt = create_apk_receipt(args.apk, args.receipt,
                                     args.source_sha, args.unity_version, args.run_id)
    except (ValueError, OSError, zipfile.BadZipFile) as error:
        print(f'APK RECEIPT ERROR: {error}', file=sys.stderr)
        return 1
    print(json.dumps(receipt, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
