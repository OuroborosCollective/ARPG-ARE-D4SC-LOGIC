"""Stage release-only Unity verification sources in an isolated imported Assets tree."""
import argparse
from codecs import BOM_UTF8
from contextlib import ExitStack
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import tempfile


COMPILE_INPUT_SUFFIXES = (".cs", ".asmdef", ".asmref")
DRIVER_DESTINATION = "ForgeReleaseVerification"
RUNTIME_ASSEMBLY = Path("Forge.ReleaseVerification.asmdef")
EDITOR_ASSEMBLY = Path("Editor/Forge.ReleaseVerification.Editor.asmdef")
PLAYMODE_ASSEMBLY = Path("Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef")
DRIVER_ASSEMBLY_SETTINGS = {
    # Both drivers are required outside Unity Test Framework runs.
    EDITOR_ASSEMBLY: {
        "includePlatforms": ["Editor"],
        "defineConstraints": [],
        "optionalUnityReferences": [],
    },
    RUNTIME_ASSEMBLY: {"defineConstraints": [], "optionalUnityReferences": []},
    PLAYMODE_ASSEMBLY: {
        "optionalUnityReferences": ["TestAssemblies"],
        "defineConstraints": ["UNITY_INCLUDE_TESTS"],
    },
}
# Names used by the driver assemblies and their Unity references.
DRIVER_ASSEMBLY_NAMES = {
    EDITOR_ASSEMBLY: "AshenCrypt.ForgeVerification.Editor",
    RUNTIME_ASSEMBLY: "AshenCrypt.ForgeVerification",
    PLAYMODE_ASSEMBLY: "AshenCrypt.ForgeVerification.Tests",
}
# Dependencies used by the checked-in verification driver sources.
DRIVER_ASSEMBLY_REFERENCES = {
    EDITOR_ASSEMBLY: (
        "AshenCrypt.ForgeVerification",
        "AshenCrypt.MemoryForge.Samples",
        "AshenCrypt.MemoryForge.Editor",
        "Unity.RenderPipelines.Universal.Runtime",
    ),
    RUNTIME_ASSEMBLY: (
        "AshenCrypt.MemoryForge",
        "AshenCrypt.MemoryForge.Integration",
        "AshenCrypt.MemoryForge.Samples",
    ),
    PLAYMODE_ASSEMBLY: (
        "AshenCrypt.ForgeVerification",
        "AshenCrypt.MemoryForge.Samples",
    ),
}
# The editor builder adds PlayerEvidence to the Linux verification scene.
DRIVER_REQUIRED_PLATFORMS = {
    EDITOR_ASSEMBLY: ("Editor",),
    RUNTIME_ASSEMBLY: ("Editor", "LinuxStandalone64"),
    PLAYMODE_ASSEMBLY: ("Editor",),
}
# The documented build entry points, player evidence, and PlayMode tests.
REQUIRED_DRIVER_INPUTS = {
    *DRIVER_ASSEMBLY_NAMES,
    Path("Editor/ReleaseBuilder.cs"),
    Path("PlayerEvidence.cs"),
    Path("Tests/Runtime/PlayerEvidenceCleanupTests.cs"),
}
# ProjectSettings/ProjectSettings.asset keeps this identity across checkout copies.
GAME_PRODUCT_GUID = "2794d92efbfd9710793d8d076ea0eaa1"
# Assemblies referenced by the release verification runtime and editor drivers.
# The core is engine-free. The Editor assembly is only needed in the Editor;
# Core, Integration and Samples are also required by the Linux and Android builds.
PACKAGE_PLAYER_PLATFORMS = ("Editor", "LinuxStandalone64", "Android")
# Match the named dependencies used by the exported Memory Forge assemblies.
PACKAGE_EDITOR_ASSEMBLY = Path("Editor/AshenCrypt.MemoryForge.Editor.asmdef")
PACKAGE_ASSEMBLY_REQUIREMENTS = {
    Path("Core/AshenCrypt.MemoryForge.asmdef"): (False, PACKAGE_PLAYER_PLATFORMS, ()),
    Path("Unity/AshenCrypt.MemoryForge.Integration.asmdef"): (
        True, PACKAGE_PLAYER_PLATFORMS, ("AshenCrypt.MemoryForge",),
    ),
    Path("Samples/RememberingVillage/AshenCrypt.MemoryForge.Samples.asmdef"): (
        True, PACKAGE_PLAYER_PLATFORMS, ("AshenCrypt.MemoryForge", "AshenCrypt.MemoryForge.Integration"),
    ),
    PACKAGE_EDITOR_ASSEMBLY: (
        True, ("Editor",),
        ("AshenCrypt.MemoryForge", "AshenCrypt.MemoryForge.Integration", "AshenCrypt.MemoryForge.Samples"),
    ),
}


def require_unlinked(path):
    if path.is_symlink():
        raise ValueError("Symbolic links are not supported for verification staging: " + str(path))


def raise_scan_error(error):
    raise error


def register_compile_path(root, spelling, spellings, label):
    # Distinct paths and their parent folders must stay distinct when moved
    # to a case-insensitive filesystem, including at assembly boundaries.
    while True:
        key = spelling.casefold()
        previous = spellings.get(key)
        if previous is not None:
            if previous != spelling and Path(previous) != Path(spelling):
                raise ValueError(f"Conflicting {label} paths: {root / previous} and {root / spelling}")
            # This exact path's ancestors were checked when it was first seen.
            return
        spellings[key] = spelling
        if spelling == ".":
            return
        # Walk the already normalized relative path without making a Path per folder.
        spelling = spelling.rpartition("/")[0] or "."


def source_files(source):
    # The resolved checkout owns Tools/ForgeReleaseVerification; neither
    # component may redirect the scan outside that checkout.
    require_unlinked(source.parent)
    require_unlinked(source)
    try:
        source.stat()
    except FileNotFoundError:
        return []
    reject_case_alias(source.parent, "verification source")
    reject_case_alias(source, "verification source")
    # The receipt must cover the whole checkout tree, so a partial scan is an error.
    files = []
    aliases_by_directory = {}
    for directory, subdirectories, names in os.walk(source, onerror=raise_scan_error):
        parent = Path(directory)
        relative_parent = None
        # Reuse the walk's entries, saving only collisions involving directories.
        # An ordinary file can also alias a directory containing compile inputs.
        if subdirectories:
            siblings = {}
            for name in subdirectories:
                siblings.setdefault(name.casefold(), []).append(name)
            for name in names:
                entries = siblings.get(name.casefold())
                if entries is not None:
                    entries.append(name)
            for entries in siblings.values():
                if len(entries) > 1:
                    for name in entries:
                        aliases_by_directory[parent / name] = entries
        for subdirectory in subdirectories:
            path = parent / subdirectory
            require_unlinked(path)
            if path.suffix.lower() in COMPILE_INPUT_SUFFIXES:
                raise ValueError("Expected a regular verification compile source: " + str(path))
        for name in names:
            if not name.lower().endswith(COMPILE_INPUT_SUFFIXES):
                continue
            path = parent / name
            # Only dotfiles need pathlib's version-specific suffix check.
            if name.startswith(".") and path.suffix.lower() not in COMPILE_INPUT_SUFFIXES:
                continue
            # One non-following lookup establishes both the link and file type.
            mode = path.lstat().st_mode
            if stat.S_ISLNK(mode):
                raise ValueError("Symbolic links are not supported for verification staging: " + str(path))
            if not stat.S_ISREG(mode):
                raise ValueError("Expected a regular verification compile source: " + str(path))
            if relative_parent is None:
                relative_parent = parent.relative_to(source)
            files.append(relative_parent / name)
    if os.name == "nt":
        files.sort()
    else:
        # Compute the POSIX component order once per path, rather than
        # invoking Path comparisons throughout the sort.
        files.sort(key=lambda path: path.parts)
    spellings = {}
    for path in files:
        register_compile_path(source, path.as_posix(), spellings, "verification source")
    # Only look up compile directories if the walk found a sibling collision.
    if not aliases_by_directory:
        return files
    # The compile index already includes every ancestor. Keep only exact
    # matches so a sibling without compile inputs cannot replace the real path.
    conflicting = []
    for path in aliases_by_directory:
        relative = path.relative_to(source)
        registered = spellings.get(relative.as_posix().casefold())
        if registered is not None and Path(registered) == relative:
            conflicting.append(source / registered)
    if conflicting:
        path = min(conflicting)
        alias = min(name for name in aliases_by_directory[path] if name != path.name)
        raise ValueError(f"Conflicting verification source paths: {path.with_name(alias)} and {path}")
    return files


def content_digest(path):
    digest = hashlib.sha256()
    with path.open("rb") as source:
        while chunk := source.read(256 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def reject_case_alias(path, label):
    reject_case_aliases(path.parent, (path.name,), label)


def reject_case_aliases(parent, names, label):
    # Inspect directory entries even if the filesystem resolves a differently
    # spelled entry through the expected path.
    expected_names = {name.casefold(): name for name in names}
    for sibling in os.listdir(parent):
        expected = expected_names.get(sibling.casefold())
        if expected is not None and sibling != expected:
            raise ValueError(f"Conflicting {label} paths: {parent / sibling} and {parent / expected}")


def destination_spellings(files):
    planned_by_parent = {}
    for path in files:
        parts = path.parts
        while parts:
            parent, name = parts[:-1], parts[-1]
            expected_names = planned_by_parent.get(parent)
            if expected_names is None:
                expected_names = planned_by_parent[parent] = {}
            key = name.casefold()
            if expected_names.get(key) == name:
                # This exact path and its ancestors are already indexed.
                break
            expected_names[key] = name
            parts = parent
    return planned_by_parent


def validate_destination_directory(directory):
    try:
        mode = directory.lstat().st_mode
    except FileNotFoundError:
        return False
    if stat.S_ISLNK(mode):
        raise ValueError("Symbolic links are not supported for verification staging: " + str(directory))
    if not stat.S_ISDIR(mode):
        raise ValueError("Expected a directory for verification sources: " + str(directory))
    return True


def validate_destination_directories(destination, planned_by_parent):
    if not planned_by_parent or not validate_destination_directory(destination):
        # There can be no existing descendants; staging creates the root as needed.
        return
    # Visit parents first so a file blocking a subtree is reported at its own path.
    missing_prefix = ()
    # POSIX Path order is component order. Keep Windows Path comparison for
    # its case-insensitive ordering, but avoid allocating paths to sort on POSIX.
    order = (lambda parts: Path(*parts)) if os.name == "nt" else None
    for parts in sorted((parts for parts in planned_by_parent if parts), key=order):
        # Descendants of an absent directory are contiguous in component order.
        if missing_prefix and parts[:len(missing_prefix)] == missing_prefix:
            continue
        directory = destination.joinpath(*parts)
        missing_prefix = () if validate_destination_directory(directory) else parts


def reject_stale_inputs(destination, planned_by_parent):
    require_unlinked(destination)
    reject_case_alias(destination, "verification destination")
    stale = []
    if destination.exists():
        if not destination.is_dir():
            raise ValueError("Expected a directory for verification sources: " + str(destination))
        # A partial scan cannot establish that the staged tree has no stale sources.
        for directory, subdirectories, names in os.walk(destination, onerror=raise_scan_error):
            parent = Path(directory)
            # A differently spelled parent is rejected in its own parent scan.
            relative_parent = parent.relative_to(destination)
            expected_names = planned_by_parent.get(relative_parent.parts, {})
            if expected_names:
                for name in subdirectories + names:
                    expected = expected_names.get(name.casefold())
                    if expected is not None and name != expected:
                        raise ValueError(f"Conflicting verification destination paths: {parent / name} and {parent / expected}")
            for subdirectory in subdirectories:
                path = parent / subdirectory
                require_unlinked(path)
                if path.suffix.lower() in COMPILE_INPUT_SUFFIXES:
                    raise ValueError("Expected a file for the verification source: " + str(path))
            for name in names:
                if not name.lower().endswith(COMPILE_INPUT_SUFFIXES):
                    continue
                path = parent / name
                # Match the checkout scan: only dotfiles need pathlib's suffix rules.
                if name.startswith(".") and path.suffix.lower() not in COMPILE_INPUT_SUFFIXES:
                    continue
                require_unlinked(path)
                # A planned directory cannot have a compile input suffix.
                # Only stale files need a relative path for the diagnostic.
                if expected_names.get(name.casefold()) != name:
                    stale.append(relative_parent / name)
    if stale:
        raise ValueError("Unexpected verification sources; use a clean verification project "
                         "or remove these stale files: " + ", ".join(map(str, sorted(stale))))


def remove_published_link(copy, staged_identity):
    try:
        current = copy.lstat()
    except FileNotFoundError:
        return
    # Leave a replacement at this path alone; we only published the staged inode.
    if os.path.samestat(current, staged_identity):
        copy.unlink(missing_ok=True)


def read_assembly_json(assembly, label, kind):
    def unique_fields(pairs):
        fields = {}
        for key, value in pairs:
            if key in fields:
                raise ValueError(f"Duplicate JSON field {key!r}")
            fields[key] = value
        return fields

    def reject_non_json_number(token):
        raise ValueError(f"Invalid JSON number {token}")

    contents = assembly.read_bytes()
    try:
        return contents, json.loads(
            contents.decode("utf-8-sig"),
            object_pairs_hook=unique_fields,
            parse_constant=reject_non_json_number,
        )
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError(f"Invalid {label} assembly {kind}: {assembly}") from error
    except (ValueError, RecursionError) as error:
        # Decoder limits and validation hooks do not raise JSONDecodeError.
        raise ValueError(f"{error} in {label} assembly {kind}: {assembly}") from error


def is_guid_reference(reference, label, assembly):
    if not reference[:5].lower() == "guid:":
        return False
    if not re.fullmatch(r"[0-9a-fA-F]{32}", reference[5:]):
        raise ValueError(f"Invalid assembly GUID reference in {label} assembly: {assembly}")
    return True


def read_assembly_definition(assembly, label, *, no_engine_references=None):
    contents, definition = read_assembly_json(assembly, label, "definition")
    name = definition.get("name") if isinstance(definition, dict) else None
    if not isinstance(name, str) or not name.strip():
        raise ValueError(f"Expected an assembly name in {label} assembly: {assembly}")
    if no_engine_references is not None and definition.get("noEngineReferences", False) is not no_engine_references:
        expected = "true" if no_engine_references else "false"
        raise ValueError(f"Expected noEngineReferences = {expected} in {label} assembly: {assembly}")
    for field in ("allowUnsafeCode", "autoReferenced", "noEngineReferences", "overrideReferences"):
        if field in definition and not isinstance(definition[field], bool):
            raise ValueError(f"Expected {field} to be a boolean in {label} assembly: {assembly}")
    references = definition.get("references", [])
    if not isinstance(references, list) or any(
        not isinstance(reference, str) or not reference.strip() for reference in references
    ):
        raise ValueError(f"Expected a list of references with nonempty entries in {label} assembly: {assembly}")
    # Unity permits either names or GUIDs, but requires one form per list.
    reference_forms = {is_guid_reference(reference, label, assembly) for reference in references}
    if len(reference_forms) > 1:
        raise ValueError(f"Cannot mix assembly names and GUIDs in references in {label} assembly: {assembly}")
    for field in ("defineConstraints", "optionalUnityReferences", "precompiledReferences"):
        values = definition.get(field, [])
        if not isinstance(values, list) or any(not isinstance(value, str) for value in values):
            raise ValueError(f"Expected {field} to be a list of strings in {label} assembly: {assembly}")
    version_defines = definition.get("versionDefines", [])
    if not isinstance(version_defines, list) or any(
        not isinstance(entry, dict)
        or any(not isinstance(entry.get(field), str) for field in ("name", "expression", "define"))
        for entry in version_defines
    ):
        raise ValueError(f"Expected versionDefines to be a list of objects with string name, "
                         f"expression and define fields in {label} assembly: {assembly}")
    for field in ("includePlatforms", "excludePlatforms"):
        platforms = definition.get(field, [])
        if not isinstance(platforms, list) or any(not isinstance(name, str) for name in platforms):
            raise ValueError(f"Expected {field} to be a list of platform names in {label} assembly: {assembly}")
    if definition.get("includePlatforms") and definition.get("excludePlatforms"):
        raise ValueError(f"Cannot combine includePlatforms and excludePlatforms in {label} assembly: {assembly}")
    return contents, definition


def read_assembly_reference(assembly, label):
    contents, definition = read_assembly_json(assembly, label, "reference")
    reference = definition.get("reference") if isinstance(definition, dict) else None
    if not isinstance(reference, str) or not reference.strip():
        raise ValueError(f"Expected a nonempty reference in {label} assembly reference: {assembly}")
    is_guid_reference(reference, label, assembly)
    # Unity resolves names and GUIDs against the full verification project.
    return contents


def read_named_assembly(assembly, expected_name, label, *, required_settings=None,
                        required_references=(), required_platforms=(), no_engine_references):
    contents, definition = read_assembly_definition(
        assembly, label, no_engine_references=no_engine_references,
    )
    if definition["name"] != expected_name:
        raise ValueError(f"Expected {label} assembly name {expected_name} in: {assembly}")
    if required_settings:
        for field, expected in required_settings.items():
            # Omitted list settings have the same meaning as an empty list.
            if definition.get(field, []) != expected:
                raise ValueError(f"Expected {field} = {expected} in {label} assembly: {assembly}")
    missing = sorted(set(required_references).difference(definition.get("references", [])))
    if missing:
        raise ValueError(f"Missing references in {label} assembly {assembly}: {', '.join(missing)}")
    if required_platforms:
        included = {name.lower() for name in definition.get("includePlatforms", [])}
        excluded = {name.lower() for name in definition.get("excludePlatforms", [])}
        for platform in required_platforms:
            if included and platform.lower() not in included:
                raise ValueError(f"Expected includePlatforms to allow {platform} in {label} assembly: {assembly}")
            if platform.lower() in excluded:
                raise ValueError(f"Expected excludePlatforms to allow {platform} in {label} assembly: {assembly}")
    return contents


def assembly_name_key(name):
    # ASCII characters map one-to-one under both lowercase operations.
    if name.isascii():
        return name.lower()
    # Unity's loader lowercases individual UTF-16 code units without expanding them.
    def lower_code_unit(character):
        lowered = character.lower()
        return lowered if ord(character) <= 0xFFFF and len(lowered) == 1 else character

    return "".join(map(lower_code_unit, name))


def register_assembly_name(names, name, assembly):
    key = assembly_name_key(name)
    if key in names:
        raise ValueError(f"Duplicate assembly name {name}: {names[key]} and {assembly}")
    names[key] = assembly


def register_assembly_file(folders, path, label):
    # Unity assigns scripts by folder and rejects a second asmdef or asmref there.
    folder = str(path.parent).lower()
    if folder in folders:
        raise ValueError(f"Multiple assembly files in one {label} folder: {folders[folder]} and {path}")
    folders[folder] = path


def imported_assembly_names(package, destination):
    required_assemblies = {package / relative for relative in PACKAGE_ASSEMBLY_REQUIREMENTS}
    names = {assembly_name_key(path.stem): path for path in required_assemblies}
    names.update({assembly_name_key(name): destination / relative
                  for relative, name in DRIVER_ASSEMBLY_NAMES.items()})
    compile_path_spellings = {}
    sibling_aliases = {}
    assembly_files_by_folder = {}
    for directory, subdirectories, files in os.walk(package, onerror=raise_scan_error):
        parent = Path(directory)
        prefix = None
        subdirectories.sort()
        # os.walk does not descend into directory links; reject them instead
        # of reporting a successful scan of an incomplete package tree.
        for subdirectory in subdirectories:
            require_unlinked(parent / subdirectory)
        sibling_spellings = {}
        for filename in sorted(files + subdirectories):
            previous = sibling_spellings.setdefault(filename.casefold(), filename)
            is_alias = previous != filename
            lowercase_name = filename.lower()
            is_compile_candidate = lowercase_name.endswith(COMPILE_INPUT_SUFFIXES)
            # Metadata and other assets still participate in alias detection.
            if not is_alias and not is_compile_candidate:
                continue
            assembly = parent / filename
            if prefix is None:
                # Asset-only directories without aliases never enter the compile index.
                relative_parent = parent.relative_to(package).as_posix()
                prefix = "" if relative_parent == "." else relative_parent + "/"
            if is_alias:
                key = (prefix + filename).casefold()
                sibling_aliases.setdefault(key, (parent / previous, assembly))
            if not is_compile_candidate:
                continue
            # Only dotfiles need pathlib's version-specific suffix check.
            if filename.startswith(".") and assembly.suffix.lower() not in COMPILE_INPUT_SUFFIXES:
                continue
            is_script = lowercase_name.endswith(".cs")
            register_compile_path(package, prefix + filename, compile_path_spellings,
                                  "Memory Forge compile")
            # Inspect the entry itself once: compile inputs must be regular files, not links.
            mode = assembly.lstat().st_mode
            if stat.S_ISLNK(mode):
                raise ValueError("Symbolic links are not supported for verification staging: " + str(assembly))
            if not stat.S_ISREG(mode):
                kind = "C# source" if is_script else "assembly file"
                raise ValueError(f"Expected a regular Memory Forge {kind}: {assembly}")
            if is_script:
                continue  # Unity compiles it, but it has no assembly declaration to inspect.
            register_assembly_file(assembly_files_by_folder, assembly, "Memory Forge package")
            if lowercase_name.endswith(".asmref"):
                read_assembly_reference(assembly, "Memory Forge")
                continue
            if assembly in required_assemblies:
                continue
            _, definition = read_assembly_definition(assembly, "Memory Forge")
            register_assembly_name(names, definition["name"], assembly)
    # A folder with no compile inputs can still alias a compile input's parent.
    for key, (first, second) in sibling_aliases.items():
        if (relative := compile_path_spellings.get(key)) is not None:
            compile_path = package / relative
            alias = second if first == compile_path else first
            raise ValueError(f"Conflicting Memory Forge compile paths: {compile_path} and {alias}")
    return names


def require_imported_package(assets):
    namespace = assets / "AshenCrypt"
    package = namespace / "MemoryForge"
    for directory in (assets, namespace, package):
        require_unlinked(directory)
    reject_case_alias(assets, "verification Assets")
    if not package.is_dir():
        raise ValueError("Import the Memory Forge package into the verification project first")
    reject_case_alias(namespace, "Memory Forge import")
    reject_case_alias(package, "Memory Forge import")
    for relative, (needs_engine, platforms, references) in PACKAGE_ASSEMBLY_REQUIREMENTS.items():
        assembly = package / relative
        for parent in reversed(relative.parents):
            if parent != Path("."):
                require_unlinked(package / parent)
        require_unlinked(assembly)
        if not assembly.is_file():
            raise ValueError("Import the Memory Forge package into the verification project first; "
                             "missing regular assembly definition: " + str(assembly))
        # Release dependencies must compile without custom symbols or test runs.
        settings = {"defineConstraints": [], "optionalUnityReferences": []}
        if relative == PACKAGE_EDITOR_ASSEMBLY:
            # The exported Editor assembly uses UnityEditor APIs.
            settings["includePlatforms"] = ["Editor"]
        read_named_assembly(
            assembly, relative.stem, "Memory Forge",
            required_settings=settings,
            no_engine_references=not needs_engine, required_platforms=platforms,
            required_references=references,
        )
    return imported_assembly_names(package, assets / DRIVER_DESTINATION)


def is_game_project(target):
    settings = target / "ProjectSettings/ProjectSettings.asset"
    if not settings.is_file():
        return False
    with settings.open(encoding="utf-8-sig") as source:
        for line in source:
            key, _, value = line.partition(":")
            if key.strip() != "productGUID":
                continue
            guid = value.partition("#")[0].strip()
            if len(guid) >= 2 and guid[0] in ("'", '"') and guid[-1] == guid[0]:
                guid = guid[1:-1]
            if guid.lower() == GAME_PRODUCT_GUID:
                return True
    return False


def isolated_project_path(project, repository):
    # Validate the caller's path with the filesystem before expanding links
    # ourselves: valid targets can still have an untraversable alias chain.
    try:
        Path(project).stat()
    except (FileNotFoundError, NotADirectoryError):
        # Keep the existing diagnostics for missing imports and invalid '..' steps.
        pass
    checked = set()
    resolving = set()

    def check(directory):
        for candidate in (directory, *directory.parents):
            if candidate not in checked:
                if candidate == repository or is_game_project(candidate):
                    raise ValueError("Use an isolated verification project outside the game checkout")
                checked.add(candidate)

    def walk(path, current):
        if path.is_absolute():
            current = Path(path.anchor)
            parts = path.parts[1:]
        else:
            parts = path.parts
        for part in parts:
            if part == "..":
                # A parent step still traverses the preceding directory on disk.
                if not current.is_dir():
                    raise ValueError("Expected a directory before '..': " + str(current))
                current = current.parent
            else:
                child = current / part
                if child.is_symlink():
                    # Check where the link lives before following it out of the tree.
                    check(current)
                    if child in resolving:
                        raise ValueError("Symbolic link loop in verification project path: " + str(child))
                    resolving.add(child)
                    current = walk(child.readlink(), current)
                    resolving.remove(child)
                else:
                    current = child
        return current

    target = walk(Path(project), Path.cwd())
    check(target)
    return target


def prepare(project):
    repository = Path(__file__).resolve().parents[2]
    target = isolated_project_path(project, repository)
    assets = target / "Assets"
    assembly_names = require_imported_package(assets)
    source = repository / "Tools/ForgeReleaseVerification"
    destination = assets / DRIVER_DESTINATION
    files = source_files(source)
    if not files:
        raise ValueError("No verification compile sources found in: " + str(source))
    missing_driver_inputs = sorted(REQUIRED_DRIVER_INPUTS.difference(files))
    if missing_driver_inputs:
        raise ValueError("Missing required verification driver inputs: "
                         + ", ".join(str(source / path) for path in missing_driver_inputs))
    # The spelling index already contains every required parent, including the root.
    planned_by_parent = destination_spellings(files)
    reject_stale_inputs(destination, planned_by_parent)
    validate_destination_directories(destination, planned_by_parent)
    # Reuse the paths across staging phases; all filesystem checks remain live.
    inputs = [(path, source / path, destination / path) for path in files]
    # Read every checkout input before the first write. A regular file can
    # still be unreadable, even when the directory scan and stat succeed.
    source_digests = {}
    extra_driver_names = {}
    assembly_files = []
    assembly_names.update({assembly_name_key(name): source / path
                           for path, name in DRIVER_ASSEMBLY_NAMES.items()})
    for path, original, _ in inputs:
        suffix = path.suffix.lower()
        if path in DRIVER_ASSEMBLY_NAMES:
            assembly_files.append(original)
            contents = read_named_assembly(
                original, DRIVER_ASSEMBLY_NAMES[path], "verification driver",
                required_settings=DRIVER_ASSEMBLY_SETTINGS.get(path),
                required_references=DRIVER_ASSEMBLY_REFERENCES[path],
                required_platforms=DRIVER_REQUIRED_PLATFORMS.get(path, ()),
                no_engine_references=False,  # All staged assemblies use UnityEngine types.
            )
            source_digests[path] = hashlib.sha256(contents).hexdigest()
        elif suffix == ".asmdef":
            assembly_files.append(original)
            contents, definition = read_assembly_definition(original, "verification driver")
            name = definition["name"]
            register_assembly_name(assembly_names, name, original)
            extra_driver_names[name] = original
            source_digests[path] = hashlib.sha256(contents).hexdigest()
        elif suffix == ".asmref":
            assembly_files.append(original)
            contents = read_assembly_reference(original, "verification driver")
            source_digests[path] = hashlib.sha256(contents).hexdigest()
        elif path in REQUIRED_DRIVER_INPUTS:
            # Required C# drivers must at least contain code input; Unity checks its validity.
            contents = original.read_bytes()
            if not contents.removeprefix(BOM_UTF8).strip():
                raise ValueError("Required verification C# source is blank: " + str(original))
            source_digests[path] = hashlib.sha256(contents).hexdigest()
        else:
            source_digests[path] = content_digest(original)
    # Check folder conflicts after validating file contents, in source order.
    assembly_files_by_folder = {}
    for assembly in assembly_files:
        register_assembly_file(assembly_files_by_folder, assembly, "verification driver")
    # Filtering the sorted source list preserves the staging order.
    missing = []
    for path, original, copy in inputs:
        # Check existence and type without following links or repeating a lookup.
        try:
            mode = copy.lstat().st_mode
        except FileNotFoundError:
            missing.append((path, original, copy))
            continue
        if stat.S_ISLNK(mode):
            raise ValueError("Symbolic links are not supported for verification staging: " + str(copy))
        if not stat.S_ISREG(mode):
            raise ValueError("Expected a file for the verification source: " + str(copy))
        if content_digest(copy) != source_digests[path]:
            raise ValueError("Existing verification source differs: " + str(copy))
    with ExitStack() as cleanup:
        staged_files = {}
        staging_by_parent = {}
        # Copy and verify the whole batch before exposing any new compile input.
        for index, (path, original, copy) in enumerate(missing):
            staging = staging_by_parent.get(copy.parent)
            if staging is None:
                copy.parent.mkdir(parents=True, exist_ok=True)
                staging = Path(cleanup.enter_context(
                    tempfile.TemporaryDirectory(prefix=".staging-", dir=copy.parent)
                ))
                staging_by_parent[copy.parent] = staging
            staged = staging / f"{index}.tmp"
            shutil.copy2(original, staged)
            if content_digest(staged) != source_digests[path]:
                raise ValueError("Verification source changed during staging: " + str(copy))
            staged_files[copy] = staged
        # Roll back only files published by this call if a later step fails.
        with ExitStack() as rollback:
            for copy, staged in staged_files.items():
                # A hard link publishes the complete staged file without replacing
                # a name created since validation. Staging is on the same filesystem.
                staged_identity = staged.stat()
                try:
                    os.link(staged, copy)
                except FileExistsError as error:
                    raise ValueError("Verification destination appeared during staging: " + str(copy)) from error
                rollback.callback(remove_published_link, copy, staged_identity)
            # Cleanup can fail after publishing. Keep rollback armed and use the
            # saved inode identities because the temporary paths may be gone.
            cleanup.close()
            # Revalidate before issuing a receipt, even when every file was reused.
            current_sources = source_files(source)
            if current_sources != files:
                changed = sorted(set(files).symmetric_difference(current_sources))
                raise ValueError("Checkout verification source list changed during staging: "
                                 + ", ".join(str(source / path) for path in changed))
            for path, original, _ in inputs:
                if content_digest(original) != source_digests[path]:
                    raise ValueError("Checkout verification source changed during staging: "
                                     + str(original))
            # An unrelated compile input may appear after the initial scan.
            reject_stale_inputs(destination, planned_by_parent)
            # Confirm that the receipt still describes all destination files.
            for path, _, copy in inputs:
                if not copy.is_file() or content_digest(copy) != source_digests[path]:
                    raise ValueError("Verification destination changed during staging: " + str(copy))
            assembly_names = require_imported_package(assets)
            for name, assembly in extra_driver_names.items():
                register_assembly_name(assembly_names, name, assembly)
            rollback.pop_all()

    # Source paths are already normalized and relative to the checkout's driver folder.
    receipt_prefix = str(destination.relative_to(target)) + os.sep
    receipt = [
        {"path": f"{receipt_prefix}{path}", "sha256": source_digests[path]}
        for path in files
    ]
    return {"destination": str(destination), "files": receipt}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path, help="Isolated Unity verification project")
    project = parser.parse_args().project
    try:
        receipt = prepare(project)
    except (OSError, ValueError) as error:
        parser.exit(1, f"{parser.prog}: {error}\n")
    print(json.dumps(receipt, indent=2))
