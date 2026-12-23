import errno
import hashlib
import io
import json
import os
import re
import runpy
import shutil
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

from scripts.forge.prepare_release_verification import prepare


class ReleaseVerificationPreparationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.project = Path(temporary.name)
        self.install_package_fixture(self.project)
        self.destination = self.project / "Assets/ForgeReleaseVerification"

    @staticmethod
    def install_package_fixture(project):
        relative = Path("Assets/AshenCrypt/MemoryForge")
        source = Path(__file__).resolve().parents[2] / relative
        package = project / relative
        for assembly in source.rglob("*.asmdef"):
            copy = package / assembly.relative_to(source)
            copy.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(assembly, copy)
        return package

    def test_cli_rejects_missing_or_extra_project_paths_before_staging(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for paths in ([], [str(self.project), str(self.project / "other")]):
            with self.subTest(paths=paths):
                result = subprocess.run(
                    [sys.executable, str(script), *paths],
                    capture_output=True, text=True, check=False,
                )
                self.assertFalse(self.destination.exists())
                self.assertEqual(2, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn("usage:", result.stderr)

    def test_cli_reports_a_missing_package_without_a_traceback(self):
        shutil.rmtree(self.project / "Assets/AshenCrypt/MemoryForge")
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("Import the Memory Forge package", result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_a_blank_imported_assembly_name(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Extra/Extra.asmdef"
        assembly.parent.mkdir()
        assembly.write_text(json.dumps({"name": " \t "}), encoding="utf-8")

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False, timeout=10,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("Expected an assembly name in Memory Forge assembly", result.stderr)
        self.assertIn(str(assembly), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_a_case_alias_of_the_verification_assets_root(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assets = self.project / "Assets"
        alias = self.project / "assets"
        # On a case-insensitive volume, use only the incorrectly spelled entry.
        if alias.exists():
            intermediate = assets.with_name("RenameAssets")
            assets.rename(intermediate)
            intermediate.rename(alias)
        else:
            alias.mkdir()
        marker = alias / "README.txt"
        marker.write_text("unrelated to staging", encoding="utf-8")
        command = [sys.executable, str(script), str(self.project)]

        result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("Conflicting verification Assets paths", result.stderr)
        self.assertIn(str(assets), result.stderr)
        self.assertIn(str(alias), result.stderr)
        self.assertEqual("unrelated to staging", marker.read_text(encoding="utf-8"))
        self.assertFalse(self.destination.exists())

    def test_cli_refuses_a_second_copy_of_the_game_project(self):
        checkout = Path(__file__).resolve().parents[2]
        settings = self.project / "ProjectSettings/ProjectSettings.asset"
        settings.parent.mkdir()
        shutil.copyfile(checkout / "ProjectSettings/ProjectSettings.asset", settings)
        script = checkout / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("outside the game checkout", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_refuses_project_nested_under_a_game_copy(self):
        checkout = Path(__file__).resolve().parents[2]
        settings = Path("ProjectSettings/ProjectSettings.asset")
        game_copy = self.project / "copied-game"
        (game_copy / settings).parent.mkdir(parents=True)
        shutil.copyfile(checkout / settings, game_copy / settings)
        target = game_copy / "Assets/Fixtures/Verification"
        self.install_package_fixture(target)
        # Even a nested project with its own identity is inside the game's Assets.
        (target / settings).parent.mkdir()
        (target / settings).write_text(
            "PlayerSettings:\n  productGUID: 0123456789abcdef0123456789abcdef\n", encoding="utf-8",
        )
        script = checkout / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(target)], capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("outside the game checkout", result.stderr)
        self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_refuses_project_link_under_a_game_copy(self):
        checkout = Path(__file__).resolve().parents[2]
        settings = Path("ProjectSettings/ProjectSettings.asset")
        game_copy = self.project / "copied-game"
        (game_copy / settings).parent.mkdir(parents=True)
        shutil.copyfile(checkout / settings, game_copy / settings)
        game_assets = game_copy / "Assets"
        game_assets.mkdir()
        portal = game_assets / "Verification"
        portal.symlink_to(self.project, target_is_directory=True)
        script = checkout / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(portal)], capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("outside the game checkout", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_refuses_an_alias_through_a_game_copy(self):
        checkout = Path(__file__).resolve().parents[2]
        settings = Path("ProjectSettings/ProjectSettings.asset")
        game_copy = self.project / "copied-game"
        (game_copy / settings).parent.mkdir(parents=True)
        shutil.copyfile(checkout / settings, game_copy / settings)
        game_assets = game_copy / "Assets"
        game_assets.mkdir()
        portal = game_assets / "Verification"
        portal.symlink_to(self.project, target_is_directory=True)
        alias = self.project / "shortcut"
        alias.symlink_to(game_assets, target_is_directory=True)
        # Both the typed path and its final resolved path are outside the game.
        direct_alias = self.project / "direct-shortcut"
        direct_alias.symlink_to(portal, target_is_directory=True)
        for target in (alias / "Verification", direct_alias):
            with self.subTest(target=target):
                result = subprocess.run(
                    [sys.executable, str(checkout / "scripts/forge/prepare_release_verification.py"),
                     str(target)], capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn("outside the game checkout", result.stderr)
                self.assertFalse(self.destination.exists())

    def test_stages_through_an_alias_outside_the_game(self):
        alias = self.project / "shortcut"
        alias.symlink_to(".", target_is_directory=True)

        receipt = prepare(alias)

        self.assertEqual(str(self.destination), receipt["destination"])
        self.assertTrue(receipt["files"])

    def test_cli_rejects_an_alias_chain_the_filesystem_cannot_traverse(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        alias = self.project
        for index in range(64):
            link = self.project / f"alias-{index}"
            link.symlink_to(alias, target_is_directory=True)
            alias = link

        with self.assertRaises(OSError) as error:
            alias.stat()
        self.assertEqual(errno.ELOOP, error.exception.errno)
        result = subprocess.run(
            [sys.executable, str(script), str(alias)], capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn(str(alias), result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_stages_in_a_sibling_project_when_called_from_a_game_checkout(self):
        checkout = Path(__file__).resolve().parents[2]
        game_copy = self.project / "copied-game"
        settings = Path("ProjectSettings/ProjectSettings.asset")
        (game_copy / settings).parent.mkdir(parents=True)
        shutil.copyfile(checkout / settings, game_copy / settings)
        target = self.project / "verification"
        self.install_package_fixture(target)

        result = subprocess.run(
            [sys.executable, str(checkout / "scripts/forge/prepare_release_verification.py"),
             "../verification"], cwd=game_copy, capture_output=True, text=True, check=False,
        )

        self.assertEqual(0, result.returncode, result.stderr)
        self.assertTrue((target / "Assets/ForgeReleaseVerification").is_dir())

    def test_cli_rejects_parent_steps_through_non_directories(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        (self.project / "file").write_text("not a directory", encoding="utf-8")
        (self.project / "dangling").symlink_to("missing", target_is_directory=True)

        for component in ("missing", "file", "dangling"):
            with self.subTest(component=component):
                result = subprocess.run(
                    [sys.executable, str(script), f"{component}/.."],
                    cwd=self.project, capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn("Expected a directory before '..'", result.stderr)
                self.assertFalse(self.destination.exists())

    def test_stages_in_a_separate_project_with_its_own_product_guid(self):
        settings = self.project / "ProjectSettings/ProjectSettings.asset"
        settings.parent.mkdir()
        settings.write_text("PlayerSettings:\n  productGUID: 0123456789abcdef0123456789abcdef\n",
                            encoding="utf-8")

        receipt = prepare(self.project)

        self.assertEqual(str(self.destination), receipt["destination"])
        self.assertTrue(receipt["files"])

    def test_cli_refuses_equivalent_spellings_of_the_game_product_guid(self):
        checkout = Path(__file__).resolve().parents[2]
        settings = Path("ProjectSettings/ProjectSettings.asset")
        original = (checkout / settings).read_text(encoding="utf-8")
        guid = re.search(r"^\s*productGUID:\s*([0-9a-f]+)$", original, re.MULTILINE)[1]
        script = checkout / "scripts/forge/prepare_release_verification.py"

        for value in (guid.upper(), f'"{guid}"', f"'{guid}' # same GUID", f"{guid} # same GUID"):
            with self.subTest(value=value), tempfile.TemporaryDirectory() as project:
                target = Path(project)
                self.install_package_fixture(target)
                edited = target / settings
                edited.parent.mkdir()
                edited.write_text(original.replace(f"productGUID: {guid}", f"productGUID: {value}"),
                                  encoding="utf-8")
                result = subprocess.run(
                    [sys.executable, str(script), project], capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn("outside the game checkout", result.stderr)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_an_empty_memory_forge_import(self):
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        shutil.rmtree(package)
        package.mkdir()
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn("AshenCrypt.MemoryForge.asmdef", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_invalid_or_misnamed_package_assembly(self):
        assembly = (self.project / "Assets/AshenCrypt/MemoryForge/Unity"
                    / "AshenCrypt.MemoryForge.Integration.asmdef")
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for contents in ("{", "[]", '{"name":"Other.Integration"}'):
            with self.subTest(contents=contents):
                assembly.write_text(contents, encoding="utf-8")
                result = subprocess.run(
                    [sys.executable, str(script), str(self.project)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertNotIn("Traceback", result.stderr)
                self.assertFalse(self.destination.exists())

    def test_cli_rejects_test_only_or_constrained_package_assemblies(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for relative, field, value in (
            ("Core/AshenCrypt.MemoryForge.asmdef", "defineConstraints", ["UNITY_INCLUDE_TESTS"]),
            ("Unity/AshenCrypt.MemoryForge.Integration.asmdef", "optionalUnityReferences", ["TestAssemblies"]),
            ("Samples/RememberingVillage/AshenCrypt.MemoryForge.Samples.asmdef", "defineConstraints", None),
            ("Editor/AshenCrypt.MemoryForge.Editor.asmdef", "defineConstraints", ["MEMORY_FORGE_EXPERIMENTAL"]),
        ):
            with self.subTest(assembly=relative, field=field), tempfile.TemporaryDirectory() as project:
                target = Path(project)
                assembly = self.install_package_fixture(target) / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition[field] = value
                assembly.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(field, result.stderr)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_imported_editor_assembly_enabled_for_players(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = (
            self.project / "Assets/AshenCrypt/MemoryForge/Editor/AshenCrypt.MemoryForge.Editor.asmdef"
        )
        definition = json.loads(assembly.read_text(encoding="utf-8"))
        for platforms in (None, [], ["Editor", "Android"]):
            with self.subTest(platforms=platforms):
                if platforms is None:
                    definition.pop("includePlatforms", None)
                else:
                    definition["includePlatforms"] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(self.project)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("includePlatforms", result.stderr)
                self.assertFalse(self.destination.exists())

    def test_cli_rejects_duplicate_assembly_name_in_imported_package(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        original = package / "Core/AshenCrypt.MemoryForge.asmdef"
        duplicate = package / "OldCore/Backup.asmdef"
        duplicate.parent.mkdir()
        shutil.copyfile(original, duplicate)

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("Duplicate assembly name AshenCrypt.MemoryForge", result.stderr)
        self.assertIn(str(original), result.stderr)
        self.assertIn(str(duplicate), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_conflicting_assembly_files_in_one_imported_folder(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for filename, definition in (
            ("Extra.asmdef", {"name": "Fixture.Extra"}),
            ("Extra.asmref", {"reference": "AshenCrypt.MemoryForge"}),
        ):
            with self.subTest(filename=filename), tempfile.TemporaryDirectory() as directory:
                project = Path(directory)
                package = self.install_package_fixture(project)
                core = package / "Core/AshenCrypt.MemoryForge.asmdef"
                extra = core.with_name(filename)
                extra.write_text(json.dumps(definition), encoding="utf-8")
                command = [sys.executable, str(script), str(project)]

                result = subprocess.run(command, capture_output=True, text=True, check=False)

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn("Multiple assembly files in one Memory Forge package folder", result.stderr)
                self.assertIn(str(core), result.stderr)
                self.assertIn(str(extra), result.stderr)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

                separate = package / "Extras"
                separate.mkdir()
                extra.rename(separate / filename)
                result = subprocess.run(command, capture_output=True, text=True, check=False)
                self.assertEqual(0, result.returncode, result.stderr)

    def test_cli_rejects_linked_or_nonregular_imported_assembly_references(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        extras = self.project / "Assets/AshenCrypt/MemoryForge/Extras"
        extras.mkdir()
        original = self.project / "Valid.asmref"
        original.write_text('{"reference": "AshenCrypt.MemoryForge"}', encoding="utf-8")
        reference = extras / "Extra.asmref"
        command = [sys.executable, str(script), str(self.project)]

        for create, diagnostic in (
            (lambda: reference.symlink_to(original), "Symbolic links"),
            (lambda: reference.symlink_to(original.parent, target_is_directory=True), "Symbolic links"),
            (reference.mkdir, "Expected a regular"),
        ):
            with self.subTest(diagnostic=diagnostic):
                create()
                try:
                    result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
                finally:
                    if not reference.is_symlink() and reference.is_dir():
                        reference.rmdir()
                    else:
                        reference.unlink()

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(diagnostic, result.stderr)
                self.assertIn(str(reference), result.stderr)
                self.assertFalse(self.destination.exists())

    def test_cli_rejects_duplicate_fields_in_required_assembly_definition(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        valid = assembly.read_text(encoding="utf-8")
        # The last name is valid, so a parser that silently takes it issues a receipt.
        assembly.write_text(valid.replace("{", '{"name":"Other.Assembly",', 1), encoding="utf-8")

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("Duplicate JSON field 'name'", result.stderr)
        self.assertIn(str(assembly), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_non_json_numbers_in_required_assembly_definition(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        valid = assembly.read_text(encoding="utf-8")
        assembly.write_text(valid.replace("{", '{"extra":{"value":NaN},', 1), encoding="utf-8")

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False, timeout=10,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("NaN", result.stderr)
        self.assertIn(str(assembly), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_reports_assembly_json_integer_limit_with_the_input_path(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        valid = assembly.read_text(encoding="utf-8")
        assembly.write_text(valid.replace("{", '{"extra":' + "9" * 5000 + ",", 1), encoding="utf-8")

        result = subprocess.run(
            [sys.executable, "-X", "int_max_str_digits=4300", str(script), str(self.project)],
            capture_output=True, text=True, check=False, timeout=10,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertNotIn("Traceback", result.stderr)
        self.assertIn(str(assembly), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_reports_deeply_nested_assembly_json_with_the_input_path(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        valid = assembly.read_text(encoding="utf-8")
        nested = "[" * 2000 + "0" + "]" * 2000
        assembly.write_text(valid.replace("{", '{"extra":' + nested + ",", 1), encoding="utf-8")

        # Use the standard library's Python decoder so the test does not depend
        # on the native decoder's platform-specific stack limit.
        launcher = (
            "import runpy, sys; "
            "sys.modules['_json'] = None; "
            "sys.setrecursionlimit(1000); "
            "script = sys.argv.pop(1); "
            "runpy.run_path(script, run_name='__main__')"
        )
        result = subprocess.run(
            [sys.executable, "-c", launcher, str(script), str(self.project)],
            capture_output=True, text=True, check=False, timeout=10,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn(str(assembly), result.stderr)
        self.assertNotIn("Traceback", result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_imported_assembly_colliding_with_verification_driver(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        imported = self.project / "Assets/AshenCrypt/MemoryForge/ConflictingDriver.asmdef"
        name = "AshenCrypt.ForgeVerification"
        imported.write_text(json.dumps({"name": name}), encoding="utf-8")

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn(f"Duplicate assembly name {name}", result.stderr)
        self.assertIn(str(imported), result.stderr)
        self.assertIn(str(self.destination / "Forge.ReleaseVerification.asmdef"), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_malformed_references_in_imported_core_assembly(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        definition = json.loads(assembly.read_text(encoding="utf-8"))

        for references in (None, "AshenCrypt.Other", [False]):
            with self.subTest(references=references), tempfile.TemporaryDirectory() as directory:
                project = Path(directory)
                package = self.install_package_fixture(project)
                malformed = package / assembly.relative_to(self.project / "Assets/AshenCrypt/MemoryForge")
                malformed.write_text(json.dumps({**definition, "references": references}), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn("Expected a list of references", result.stderr)
                self.assertIn(str(malformed), result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_missing_references_in_imported_assemblies(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for relative, missing in (
            ("Unity/AshenCrypt.MemoryForge.Integration.asmdef", "AshenCrypt.MemoryForge"),
            ("Samples/RememberingVillage/AshenCrypt.MemoryForge.Samples.asmdef", "AshenCrypt.MemoryForge.Integration"),
            ("Editor/AshenCrypt.MemoryForge.Editor.asmdef", "AshenCrypt.MemoryForge.Samples"),
        ):
            with self.subTest(assembly=relative), tempfile.TemporaryDirectory() as project:
                target = Path(project)
                assembly = self.install_package_fixture(target) / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["references"].remove(missing)
                assembly.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("Missing references", result.stderr)
                self.assertIn(missing, result.stderr)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_imported_assemblies_that_exclude_required_platforms(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for relative, field, platforms in (
            ("Core/AshenCrypt.MemoryForge.asmdef", "excludePlatforms", ["LinuxStandalone64"]),
            ("Unity/AshenCrypt.MemoryForge.Integration.asmdef", "includePlatforms", ["Editor", "LinuxStandalone64"]),
            ("Samples/RememberingVillage/AshenCrypt.MemoryForge.Samples.asmdef", "excludePlatforms", ["Editor"]),
            ("Editor/AshenCrypt.MemoryForge.Editor.asmdef", "includePlatforms", ["Android"]),
        ):
            with self.subTest(assembly=relative, field=field), tempfile.TemporaryDirectory() as project:
                target = Path(project)
                assembly = self.install_package_fixture(target) / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition[field] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode)
                self.assertEqual("", result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(field, result.stderr)
                self.assertFalse((target / self.destination.relative_to(self.project)).exists())

    def test_cli_rejects_disabled_engine_references_on_imported_unity_assemblies(self):
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for relative in (
            "Unity/AshenCrypt.MemoryForge.Integration.asmdef",
            "Samples/RememberingVillage/AshenCrypt.MemoryForge.Samples.asmdef",
            "Editor/AshenCrypt.MemoryForge.Editor.asmdef",
        ):
            with self.subTest(assembly=relative), tempfile.TemporaryDirectory() as project:
                project = Path(project)
                import_path = project / package.relative_to(self.project)
                shutil.copytree(package, import_path)
                assembly = import_path / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["noEngineReferences"] = True
                assembly.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertIn("noEngineReferences", result.stderr)
                self.assertIn(str(assembly), result.stderr)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

    def test_cli_requires_engine_free_imported_core_assembly(self):
        assembly = self.project / "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        exported = json.loads(assembly.read_text(encoding="utf-8"))
        for fields in ({}, {"noEngineReferences": False}, {"noEngineReferences": "true"}):
            with self.subTest(fields=fields):
                definition = exported.copy()
                definition.pop("noEngineReferences")
                definition.update(fields)
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                result = subprocess.run(
                    [sys.executable, str(script), str(self.project)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertIn("noEngineReferences = true", result.stderr)
                self.assertIn(str(assembly), result.stderr)
                self.assertFalse(self.destination.exists())

    def test_linked_package_paths_are_rejected_before_staging(self):
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        with tempfile.TemporaryDirectory() as outside:
            for link in (package, package.parent):
                with self.subTest(link=link):
                    moved = Path(outside) / link.name
                    link.rename(moved)
                    try:
                        link.symlink_to(moved, target_is_directory=True)
                        with self.assertRaisesRegex(ValueError, re.escape(str(link))):
                            prepare(self.project)
                        self.assertFalse(self.destination.exists())
                    finally:
                        link.unlink()
                        moved.rename(link)
                        # Isolate the subtests even when the old code stages files.
                        if self.destination.exists():
                            shutil.rmtree(self.destination)

    def test_cli_rejects_linked_directory_inside_imported_package(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        extras = self.project / "Assets/AshenCrypt/MemoryForge/Extras"
        extras.mkdir()
        link = extras / "Shared"
        command = [sys.executable, str(script), str(self.project)]

        with tempfile.TemporaryDirectory() as outside:
            external_assembly = Path(outside) / "Shared.asmdef"
            external_assembly.write_text('{"name": "MemoryForge.Shared"}', encoding="utf-8")
            link.symlink_to(outside, target_is_directory=True)
            result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)

            self.assertEqual(1, result.returncode, result.stdout)
            self.assertEqual("", result.stdout)
            self.assertIn("Symbolic links", result.stderr)
            self.assertIn(str(link), result.stderr)
            self.assertFalse(self.destination.exists())

            link.unlink()
            link.mkdir()
            shutil.copyfile(external_assembly, link / external_assembly.name)
            result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
            self.assertEqual(0, result.returncode, result.stderr)

    def test_cli_rejects_linked_csharp_source_inside_imported_package(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        imported = self.project / "Assets/AshenCrypt/MemoryForge/Core/Shared.CS"
        command = [sys.executable, str(script), str(self.project)]

        with tempfile.TemporaryDirectory() as outside:
            external = Path(outside) / "Shared.cs"
            external.write_text("internal class Shared {}", encoding="utf-8")
            imported.symlink_to(external)

            result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
            self.assertEqual(1, result.returncode)
            self.assertEqual("", result.stdout)
            self.assertIn("Symbolic links", result.stderr)
            self.assertIn(str(imported), result.stderr)
            self.assertFalse(self.destination.exists())

            imported.unlink()
            shutil.copyfile(external, imported)
            result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertTrue(self.destination.is_dir())

    def test_cli_rejects_csharp_directory_inside_imported_package(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        imported = self.project / "Assets/AshenCrypt/MemoryForge/Core/Shared.CS"
        imported.mkdir()
        command = [sys.executable, str(script), str(self.project)]

        result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn(str(imported), result.stderr)
        self.assertFalse(self.destination.exists())

        imported.rmdir()
        imported.write_text("internal class Shared {}", encoding="utf-8")
        result = subprocess.run(command, capture_output=True, text=True, check=False, timeout=10)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertTrue(self.destination.is_dir())

    def test_package_replaced_with_link_during_cleanup_rolls_back(self):
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        original_cleanup = tempfile.TemporaryDirectory.cleanup
        with tempfile.TemporaryDirectory() as outside:
            moved = Path(outside) / package.name

            def cleanup_with_link(staging):
                original_cleanup(staging)
                if not package.is_symlink():
                    package.rename(moved)
                    package.symlink_to(moved, target_is_directory=True)

            with patch.object(tempfile.TemporaryDirectory, "cleanup", cleanup_with_link):
                with self.assertRaisesRegex(ValueError, re.escape(str(package))):
                    prepare(self.project)

            self.assertTrue(package.is_symlink())
            self.assertTrue(moved.is_dir())
            self.assertFalse(any(self.destination.rglob("*.cs")))
            self.assertFalse(any(self.destination.rglob("*.asmdef")))

    def test_cli_reports_a_copy_error_without_emitting_a_receipt(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        stdout, stderr = io.StringIO(), io.StringIO()
        with (
            patch.object(sys, "argv", [str(script), str(self.project)]),
            patch("shutil.copy2", side_effect=PermissionError("verification storage is read-only")),
            redirect_stdout(stdout),
            redirect_stderr(stderr),
            self.assertRaises(SystemExit) as exit_status,
        ):
            runpy.run_path(str(script), run_name="__main__")

        self.assertEqual(1, exit_status.exception.code)
        self.assertEqual("", stdout.getvalue())
        self.assertIn("verification storage is read-only", stderr.getvalue())

    def test_incomplete_copy_leaves_no_compile_file_and_allows_a_retry(self):
        def interrupted_copy(source, target):
            target.write_bytes(b"partial")
            raise OSError("simulated interrupted copy")

        with patch("shutil.copy2", side_effect=interrupted_copy):
            with self.assertRaisesRegex(OSError, "simulated interrupted copy"):
                prepare(self.project)

        self.assertEqual([], [path for path in self.destination.rglob("*") if not path.is_dir()])
        receipt = prepare(self.project)
        self.assertTrue(receipt["files"])

    def test_later_copy_failure_keeps_all_new_compile_files_out_of_assets(self):
        real_copy = shutil.copy2
        copied = []

        def fail_second_copy(source, target):
            copied.append(source)
            if len(copied) == 2:
                target.write_bytes(b"partial")
                raise OSError("simulated failure on the second source")
            return real_copy(source, target)

        with patch("shutil.copy2", side_effect=fail_second_copy):
            with self.assertRaisesRegex(OSError, "failure on the second source"):
                prepare(self.project)

        self.assertEqual(2, len(copied))
        self.assertEqual([], [path for path in self.destination.rglob("*") if path.is_file()])
        self.assertGreaterEqual(len(prepare(self.project)["files"]), 2)

    def test_later_publish_failure_removes_only_new_compile_inputs(self):
        receipt = prepare(self.project)
        inputs = sorted(self.project / entry["path"] for entry in receipt["files"])
        existing, *missing = inputs
        self.assertGreaterEqual(len(missing), 2)
        existing_bytes = existing.read_bytes()
        for path in missing:
            path.unlink()

        real_link = os.link

        def fail_second_publish(staged, target):
            if target == missing[1]:
                raise PermissionError("simulated publish failure")
            return real_link(staged, target)

        with patch("os.link", fail_second_publish):
            with self.assertRaisesRegex(PermissionError, "simulated publish failure"):
                prepare(self.project)

        self.assertEqual(existing_bytes, existing.read_bytes())
        self.assertEqual([], [path for path in missing if path.exists()])
        self.assertEqual(receipt, prepare(self.project))

    def test_cleanup_failure_removes_new_compile_inputs_and_keeps_reused_inputs(self):
        receipt = prepare(self.project)
        existing, *missing = [self.project / entry["path"] for entry in receipt["files"]]
        existing_stat = existing.stat()
        for path in missing:
            path.unlink()

        class InterruptedCleanup(tempfile.TemporaryDirectory):
            def cleanup(self):
                super().cleanup()
                if all(path.is_file() for path in missing):
                    raise OSError("simulated staging cleanup failure")

        with patch("tempfile.TemporaryDirectory", InterruptedCleanup):
            with self.assertRaisesRegex(OSError, "simulated staging cleanup failure"):
                prepare(self.project)

        self.assertTrue(os.path.samestat(existing_stat, existing.stat()))
        self.assertEqual([], [path for path in missing if path.exists()])
        self.assertEqual(receipt, prepare(self.project))

    def test_cli_rejects_a_stale_compile_input_added_during_publish(self):
        receipt = prepare(self.project)
        existing, *missing = sorted(self.project / item["path"] for item in receipt["files"])
        existing_bytes = existing.read_bytes()
        self.assertTrue(missing)
        for path in missing:
            path.unlink()

        stale = self.destination / "Retired.asmref"
        real_link = os.link

        def publish_with_stale_input(staged, target):
            real_link(staged, target)
            stale.write_bytes(b"retired assembly reference")

        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        stdout, stderr = io.StringIO(), io.StringIO()
        with (
            patch.object(sys, "argv", [str(script), str(self.project)]),
            patch("os.link", publish_with_stale_input),
            redirect_stdout(stdout),
            redirect_stderr(stderr),
            self.assertRaises(SystemExit) as exit_status,
        ):
            runpy.run_path(str(script), run_name="__main__")

        self.assertEqual(1, exit_status.exception.code)
        self.assertEqual("", stdout.getvalue())
        self.assertIn("Unexpected verification sources", stderr.getvalue())
        self.assertIn("Retired.asmref", stderr.getvalue())
        self.assertEqual(b"retired assembly reference", stale.read_bytes())
        self.assertEqual(existing_bytes, existing.read_bytes())
        self.assertFalse(any(path.exists() for path in missing))
        stale.unlink()
        self.assertEqual(receipt, prepare(self.project))

    def test_package_removed_during_publish_prevents_receipt_and_rolls_back(self):
        receipt = prepare(self.project)
        reused, restored = sorted(self.project / entry["path"] for entry in receipt["files"])[:2]
        reused_identity = reused.stat()
        restored.unlink()
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        real_link = os.link

        def publish_without_package(staged, target):
            real_link(staged, target)
            shutil.rmtree(package)

        with patch("os.link", publish_without_package):
            with self.assertRaisesRegex(ValueError, "Import the Memory Forge package"):
                prepare(self.project)

        self.assertFalse(restored.exists())
        self.assertTrue(os.path.samestat(reused_identity, reused.stat()))
        self.install_package_fixture(self.project)
        self.assertEqual(receipt, prepare(self.project))

    def test_missing_package_assembly_during_publish_rolls_back(self):
        receipt = prepare(self.project)
        reused, restored = sorted(self.project / entry["path"] for entry in receipt["files"])[:2]
        reused_identity = reused.stat()
        restored.unlink()
        assembly = (self.project / "Assets/AshenCrypt/MemoryForge/Samples/RememberingVillage"
                    / "AshenCrypt.MemoryForge.Samples.asmdef")
        real_link = os.link

        def publish_without_sample_assembly(staged, target):
            real_link(staged, target)
            assembly.unlink()

        with patch("os.link", publish_without_sample_assembly):
            with self.assertRaisesRegex(ValueError, re.escape(str(assembly))):
                prepare(self.project)

        self.assertFalse(restored.exists())
        self.assertTrue(os.path.samestat(reused_identity, reused.stat()))
        self.install_package_fixture(self.project)
        self.assertEqual(receipt, prepare(self.project))

    def test_preparation_rejects_a_reused_input_changed_during_publish(self):
        receipt = prepare(self.project)
        reused, restored = sorted(self.project / entry["path"] for entry in receipt["files"])[:2]
        original = reused.read_bytes()
        restored.unlink()
        real_link = os.link
        changed = b"// changed verification input"

        def publish_with_changed_input(staged, target):
            real_link(staged, target)
            reused.write_bytes(changed)

        with patch("os.link", publish_with_changed_input):
            with self.assertRaisesRegex(ValueError, "Verification destination changed"):
                prepare(self.project)

        self.assertEqual(changed, reused.read_bytes())
        self.assertFalse(restored.exists())
        reused.write_bytes(original)
        self.assertEqual(receipt, prepare(self.project))

    def test_preparation_rejects_a_published_input_removed_or_replaced_during_publish(self):
        real_link = os.link
        for replacement in (None, b"replacement from another writer"):
            with self.subTest(replacement=replacement):
                receipt = prepare(self.project)
                first, second, *_ = sorted(self.project / item["path"] for item in receipt["files"])
                first.unlink()
                second.unlink()

                def publish_with_lost_input(staged, target):
                    real_link(staged, target)
                    if target == second:
                        first.unlink()
                        if replacement is not None:
                            first.write_bytes(replacement)

                with patch("os.link", publish_with_lost_input):
                    with self.assertRaisesRegex(ValueError, "Verification destination changed"):
                        prepare(self.project)

                self.assertFalse(second.exists())
                if replacement is None:
                    self.assertFalse(first.exists())
                else:
                    self.assertEqual(replacement, first.read_bytes())
                    first.unlink()
                self.assertEqual(receipt, prepare(self.project))

    def test_publish_preserves_a_destination_created_after_validation(self):
        inputs = sorted(self.project / entry["path"] for entry in prepare(self.project)["files"])
        for path in inputs:
            path.unlink()
        first, conflict, *_ = inputs
        competing_bytes = b"new contents from another writer"
        real_replace, real_link = os.replace, os.link

        def create_conflict_before(publish):
            def run(source, target, *args, **kwargs):
                if Path(target) == conflict:
                    conflict.write_bytes(competing_bytes)
                return publish(source, target, *args, **kwargs)
            return run

        with (
            patch("os.replace", create_conflict_before(real_replace)),
            patch("os.link", create_conflict_before(real_link)),
        ):
            with self.assertRaisesRegex(ValueError, "destination appeared"):
                prepare(self.project)

        self.assertEqual(competing_bytes, conflict.read_bytes())
        self.assertFalse(first.exists())

    def test_checkout_changes_during_publish_roll_back_only_new_inputs(self):
        real_link = os.link
        with tempfile.TemporaryDirectory() as checkout:
            script = Path(checkout) / "scripts/forge/prepare_release_verification.py"
            source = Path(checkout) / "Tools/ForgeReleaseVerification"
            shutil.copytree(Path(__file__).resolve().parents[2] / "Tools/ForgeReleaseVerification", source)
            for name in ("Reused.cs", "New.cs"):
                (source / name).write_bytes(b"// original checkout input")
            with patch.dict(prepare.__globals__, {"__file__": str(script)}):
                initial = prepare(self.project)
                published = self.destination / "New.cs"
                reused = self.destination / "Reused.cs"
                for mutation in ("added", "removed", "modified"):
                    with self.subTest(mutation=mutation):
                        published.unlink()

                        def publish_and_change_checkout(staged, target):
                            real_link(staged, target)
                            if mutation == "added":
                                (source / "Added.asmref").write_bytes(b"{}")
                            elif mutation == "removed":
                                (source / "Reused.cs").unlink()
                            else:
                                (source / "New.cs").write_bytes(b"// changed checkout input")

                        try:
                            with patch("os.link", publish_and_change_checkout):
                                with self.assertRaisesRegex(ValueError, "Checkout verification source"):
                                    prepare(self.project)
                            self.assertFalse(published.exists())
                            self.assertEqual(b"// original checkout input", reused.read_bytes())
                        finally:
                            (source / "Added.asmref").unlink(missing_ok=True)
                            for name in ("Reused.cs", "New.cs"):
                                (source / name).write_bytes(b"// original checkout input")
                            published.unlink(missing_ok=True)
                            retried = prepare(self.project)
                        self.assertEqual(initial, retried)

    def test_reuse_rejects_changes_detected_after_initial_destination_read(self):
        with tempfile.TemporaryDirectory() as checkout:
            checkout = Path(checkout)
            script = checkout / "scripts/forge/prepare_release_verification.py"
            source = checkout / "Tools/ForgeReleaseVerification/Existing.cs"
            shutil.copytree(Path(__file__).resolve().parents[2] / "Tools/ForgeReleaseVerification", source.parent)
            original = b"// original"
            changed = b"// changed"
            source.write_bytes(original)
            with patch.dict(prepare.__globals__, {"__file__": str(script)}):
                initial = prepare(self.project)
                existing = self.destination / "Existing.cs"
                stale = self.destination / "Unexpected.asmref"
                real_digest = prepare.__globals__["content_digest"]

                for mutation, expected in (
                    (source, "Checkout verification source changed"),
                    (existing, "Verification destination changed"),
                    (stale, "Unexpected verification sources"),
                ):
                    with self.subTest(path=mutation):
                        mutated = False

                        def mutate_after_read(path):
                            nonlocal mutated
                            digest = real_digest(path)
                            if path == existing and not mutated:
                                mutation.write_bytes(changed)
                                mutated = True
                            return digest

                        try:
                            with patch.dict(prepare.__globals__, {"content_digest": mutate_after_read}):
                                with self.assertRaisesRegex(ValueError, expected):
                                    prepare(self.project)
                            self.assertEqual(changed, mutation.read_bytes())
                            if mutation != existing:
                                self.assertEqual(original, existing.read_bytes())
                        finally:
                            source.write_bytes(original)
                            existing.write_bytes(original)
                            stale.unlink(missing_ok=True)

                before = existing.stat()
                self.assertEqual(initial, prepare(self.project))
                after = existing.stat()
                self.assertEqual(before.st_ino, after.st_ino)
                self.assertEqual(before.st_mtime_ns, after.st_mtime_ns)

    def test_no_compile_sources_fails_without_emitting_a_receipt(self):
        with tempfile.TemporaryDirectory() as checkout:
            checkout = Path(checkout)
            script_path = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(Path(__file__).resolve().parents[2] / script_path, script)
            source = checkout / "Tools/ForgeReleaseVerification"

            for has_source_directory in (False, True):
                with self.subTest(has_source_directory=has_source_directory):
                    if has_source_directory:
                        source.mkdir(parents=True)
                        (source / "README.md").write_text("No code present", encoding="utf-8")
                    result = subprocess.run(
                        [sys.executable, str(script), str(self.project)],
                        capture_output=True, text=True, check=False,
                    )
                    self.assertNotEqual(0, result.returncode)
                    self.assertIn("No verification compile sources found", result.stderr)
                    self.assertIn(str(source), result.stderr)
                    self.assertEqual("", result.stdout)
                    self.assertFalse(self.destination.exists())

    def test_cli_rejects_incomplete_checkout_verification_driver(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        source_path = Path("Tools/ForgeReleaseVerification")
        for missing in (
            "PlayerEvidence.cs",
            "Editor/ReleaseBuilder.cs",
            "Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef",
            "Tests/Runtime/PlayerEvidenceCleanupTests.cs",
        ):
            with self.subTest(missing=missing), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                project = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / source_path, checkout / source_path)
                (checkout / source_path / missing).unlink()
                self.install_package_fixture(project)

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode)
                self.assertIn(missing, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_blank_required_driver_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        source_path = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            checkout = root / "checkout"
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            source = checkout / source_path
            shutil.copytree(original / source_path, source)
            command = [sys.executable, str(script)]
            for name, blank in (
                ("Editor/ReleaseBuilder.cs", b""),
                ("PlayerEvidence.cs", b" \r\n\t"),
                ("Tests/Runtime/PlayerEvidenceCleanupTests.cs", bytes.fromhex("efbbbf") + b"\n"),
            ):
                with self.subTest(name=name):
                    project = root / Path(name).stem
                    self.install_package_fixture(project)
                    driver = source / name
                    contents = driver.read_bytes()
                    driver.write_bytes(blank)
                    try:
                        result = subprocess.run([*command, str(project)], capture_output=True, text=True, check=False, timeout=10)
                    finally:
                        driver.write_bytes(contents)
                    self.assertEqual(1, result.returncode, result.stdout)
                    self.assertIn(str(driver), result.stderr)
                    self.assertEqual("", result.stdout)
                    self.assertFalse((project / "Assets" / self.destination.name).exists())

            # Optional source files are not required to provide driver code.
            (source / "Optional.cs").touch()
            result = subprocess.run([*command, str(self.project)], capture_output=True, text=True, check=False, timeout=10)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertTrue((self.destination / "Optional.cs").is_file())

    def test_cli_rejects_malformed_references_in_extra_assemblies(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for references in (None, "AshenCrypt.MemoryForge", [False], [""], ["AshenCrypt.MemoryForge", " \t"]):
                    with self.subTest(location=location, references=references), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Extra.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({
                            "name": "Fixture.Extra", "references": references,
                        }), encoding="utf-8")

                        result = subprocess.run(
                            [sys.executable, str(script), str(target)],
                            capture_output=True, text=True, check=False,
                        )
                        extra.unlink()

                        self.assertEqual(1, result.returncode, result.stdout)
                        self.assertIn("Expected a list of references", result.stderr)
                        self.assertIn(str(extra), result.stderr)
                        self.assertEqual("", result.stdout)
                        self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_requires_one_reference_form_per_assembly(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        names = ["AshenCrypt.MemoryForge", "AshenCrypt.MemoryForge.Integration"]
        guids = ["GUID:1234567890abcdef1234567890abcdef", "gUiD:abcdef1234567890abcdef1234567890"]
        cases = (
            ([names[0], guids[0]], 1),
            ([guids[1], names[0]], 1),
            (names, 0),
            (guids, 0),
        )
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for references, expected_exit in cases:
                    with self.subTest(location=location, references=references), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Extra.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({
                            "name": "Fixture.Extra", "references": references,
                        }), encoding="utf-8")
                        try:
                            result = subprocess.run(
                                [sys.executable, str(script), str(target)],
                                capture_output=True, text=True, check=False,
                            )
                        finally:
                            extra.unlink()

                        self.assertEqual(expected_exit, result.returncode, result.stdout + result.stderr)
                        destination = target / "Assets/ForgeReleaseVerification"
                        if expected_exit:
                            self.assertIn("Cannot mix assembly names and GUIDs", result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())
                        else:
                            self.assertTrue(destination.is_dir())

    def test_cli_rejects_malformed_guid_references_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for suffix in ("asmdef", "asmref"):
                    for value in ("GUID:", "guid:1234", "GUID:" + "z" * 32):
                        with self.subTest(location=location, suffix=suffix, value=value):
                            with tempfile.TemporaryDirectory() as target_dir:
                                target = Path(target_dir)
                                package = self.install_package_fixture(target)
                                root = package if location == "package" else checkout / driver
                                reference = root / f"Extras/Extra.{suffix}"
                                reference.parent.mkdir(exist_ok=True)
                                payload = ({"name": "Fixture.Extra", "references": [value]}
                                           if suffix == "asmdef" else {"reference": value})
                                reference.write_text(json.dumps(payload), encoding="utf-8")
                                try:
                                    result = subprocess.run(
                                        [sys.executable, str(script), str(target)],
                                        capture_output=True, text=True, check=False,
                                    )
                                finally:
                                    reference.unlink()

                                self.assertEqual(1, result.returncode, result.stdout + result.stderr)
                                self.assertEqual("", result.stdout)
                                self.assertIn("Invalid assembly GUID reference", result.stderr)
                                self.assertIn(str(reference), result.stderr)
                                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_checks_platform_filters_in_extra_assemblies(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            ({"includePlatforms": "Editor"}, "includePlatforms"),
            ({"excludePlatforms": [False]}, "excludePlatforms"),
            ({"includePlatforms": ["Editor"], "excludePlatforms": ["Android"]},
             "Cannot combine includePlatforms and excludePlatforms"),
            ({"includePlatforms": ["Android"], "excludePlatforms": []}, None),
            ({"excludePlatforms": ["Editor"]}, None),
        )
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for filters, error in cases:
                    with self.subTest(location=location, filters=filters), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Extra.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({"name": "Fixture.Extra", **filters}), encoding="utf-8")

                        result = subprocess.run(
                            [sys.executable, str(script), str(target)],
                            capture_output=True, text=True, check=False,
                        )
                        extra.unlink()

                        destination = target / "Assets/ForgeReleaseVerification"
                        if error is None:
                            self.assertEqual(0, result.returncode, result.stderr)
                            self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                        else:
                            self.assertEqual(1, result.returncode, result.stdout)
                            self.assertIn(error, result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())

    def test_cli_checks_define_constraints_in_extra_assemblies(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            (None, "defineConstraints"),
            ("ENABLE_EXTRA", "defineConstraints"),
            (["ENABLE_EXTRA", False], "defineConstraints"),
            (["ENABLE_EXTRA || !UNITY_EDITOR"], None),
        )
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for constraints, error in cases:
                    with self.subTest(location=location, constraints=constraints), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Extra.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({"name": "Fixture.Extra", "defineConstraints": constraints}), encoding="utf-8")

                        result = subprocess.run(
                            [sys.executable, str(script), str(target)],
                            capture_output=True, text=True, check=False,
                        )
                        extra.unlink()

                        destination = target / "Assets/ForgeReleaseVerification"
                        if error is None:
                            self.assertEqual(0, result.returncode, result.stderr)
                            self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                        else:
                            self.assertEqual(1, result.returncode, result.stdout)
                            self.assertIn(error, result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())

    def test_cli_rejects_malformed_optional_unity_references_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for references in (None, "TestAssemblies", ["TestAssemblies", False], ["TestAssemblies"]):
                    with self.subTest(location=location, references=references), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Extra.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({
                            "name": "Fixture.Extra", "optionalUnityReferences": references,
                        }), encoding="utf-8")
                        result = subprocess.run(
                            [sys.executable, str(script), str(target)],
                            capture_output=True, text=True, check=False,
                        )
                        extra.unlink()

                        destination = target / "Assets/ForgeReleaseVerification"
                        if references == ["TestAssemblies"]:
                            self.assertEqual(0, result.returncode, result.stderr)
                            self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                        else:
                            self.assertEqual(1, result.returncode, result.stdout)
                            self.assertIn("optionalUnityReferences", result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())

    def test_cli_requires_boolean_assembly_flags_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        valid_flags = {
            "allowUnsafeCode": False,
            "autoReferenced": True,
            "noEngineReferences": False,
            "overrideReferences": False,
        }
        invalid_flags = {
            "allowUnsafeCode": "false",
            "autoReferenced": 1,
            "noEngineReferences": None,
            "overrideReferences": [],
        }
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for field, invalid in (*invalid_flags.items(), (None, None)):
                    with self.subTest(location=location, field=field), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Flags.asmdef"
                        flags = valid_flags if field is None else {**valid_flags, field: invalid}
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({"name": "Fixture.Flags", **flags}), encoding="utf-8")
                        try:
                            result = subprocess.run(
                                [sys.executable, str(script), str(target)],
                                capture_output=True, text=True, check=False,
                            )
                        finally:
                            extra.unlink()
                        destination = target / "Assets/ForgeReleaseVerification"
                        if field is None:
                            self.assertEqual(0, result.returncode, result.stderr)
                            self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                        else:
                            self.assertEqual(1, result.returncode, result.stdout)
                            self.assertIn(field, result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())

    def test_cli_requires_precompiled_reference_lists_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            (None, False),
            ("Example.dll", False),
            (["Example.dll", False], False),
            (["Example.dll"], True),
        )
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location in ("package", "driver"):
                for references, valid in cases:
                    with self.subTest(location=location, references=references), tempfile.TemporaryDirectory() as target_dir:
                        target = Path(target_dir)
                        package = self.install_package_fixture(target)
                        parent = package if location == "package" else checkout / driver
                        extra = parent / "Extras/Plugins.asmdef"
                        extra.parent.mkdir(exist_ok=True)
                        extra.write_text(json.dumps({
                            "name": "Fixture.Plugins",
                            "overrideReferences": True,
                            "precompiledReferences": references,
                        }), encoding="utf-8")
                        try:
                            result = subprocess.run(
                                [sys.executable, str(script), str(target)],
                                capture_output=True, text=True, check=False,
                            )
                        finally:
                            extra.unlink()
                        destination = target / "Assets/ForgeReleaseVerification"
                        if valid:
                            self.assertEqual(0, result.returncode, result.stderr)
                            self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                        else:
                            self.assertEqual(1, result.returncode, result.stdout)
                            self.assertIn("precompiledReferences", result.stderr)
                            self.assertIn(str(extra), result.stderr)
                            self.assertEqual("", result.stdout)
                            self.assertFalse(destination.exists())

    def test_cli_validates_version_define_records_before_staging(self):
        repository = Path(__file__).resolve().parents[2]
        driver = Path("Tools/ForgeReleaseVerification")
        script_path = Path("scripts/forge/prepare_release_verification.py")
        entry = {"name": "com.unity.modules.terrain", "expression": "[1.0.0,2.0.0)",
                 "define": "FIXTURE_HAS_TERRAIN"}
        cases = (
            (None, False),
            (entry, False),
            (["FIXTURE_HAS_TERRAIN"], False),
            ([dict(entry, define=True)], False),
            ([{"name": entry["name"], "define": entry["define"]}], False),
            ([entry], True),
        )
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(repository / script_path, script)
            shutil.copytree(repository / driver, checkout / driver)
            for location in ("package", "driver"):
                for version_defines, valid in cases:
                    with self.subTest(location=location, version_defines=version_defines):
                        with tempfile.TemporaryDirectory() as target_dir:
                            target = Path(target_dir)
                            package = self.install_package_fixture(target)
                            parent = package if location == "package" else checkout / driver
                            assembly = parent / "Extras/Versioned.asmdef"
                            assembly.parent.mkdir(exist_ok=True)
                            assembly.write_text(json.dumps({
                                "name": "Fixture.Versioned",
                                "versionDefines": version_defines,
                            }), encoding="utf-8")
                            try:
                                result = subprocess.run(
                                    [sys.executable, str(script), str(target)],
                                    capture_output=True, text=True, check=False,
                                )
                            finally:
                                assembly.unlink()
                            destination = target / "Assets/ForgeReleaseVerification"
                            if valid:
                                self.assertEqual(0, result.returncode, result.stderr)
                                self.assertEqual(str(destination), json.loads(result.stdout)["destination"])
                            else:
                                self.assertEqual(1, result.returncode, result.stdout)
                                self.assertIn("versionDefines", result.stderr)
                                self.assertIn(str(assembly), result.stderr)
                                self.assertEqual("", result.stdout)
                                self.assertFalse(destination.exists())

    def test_cli_rejects_extra_driver_assembly_with_an_existing_name(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for name, original_path in (
            ("AshenCrypt.ForgeVerification", driver / "Forge.ReleaseVerification.asmdef"),
            ("AshenCrypt.MemoryForge", Path("Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef")),
        ):
            with self.subTest(name=name), tempfile.TemporaryDirectory() as directory:
                checkout = Path(directory)
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                extra = checkout / driver / "Extra.asmdef"
                extra.write_text(json.dumps({"name": name}), encoding="utf-8")
                with tempfile.TemporaryDirectory() as target_dir:
                    target = Path(target_dir)
                    self.install_package_fixture(target)
                    conflicting = (target if original_path.parts[0] == "Assets" else checkout) / original_path

                    result = subprocess.run(
                        [sys.executable, str(script), str(target)],
                        capture_output=True, text=True, check=False,
                    )

                    self.assertEqual(1, result.returncode, result.stdout)
                    self.assertIn(f"Duplicate assembly name {name}", result.stderr)
                    self.assertIn(str(extra), result.stderr)
                    self.assertIn(str(conflicting), result.stderr)
                    self.assertEqual("", result.stdout)
                    self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_driver_paths_that_collide_ignoring_case(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for first, second, conflicts in (
            ("Extras/Probe.cs", "Extras/probe.cs", ("Extras/Probe.cs", "Extras/probe.cs")),
            ("Extras/One.cs", "extras/Two.cs", ("Extras", "extras")),
        ):
            with self.subTest(paths=(first, second)), tempfile.TemporaryDirectory() as directory:
                checkout = Path(directory) / "checkout"
                target = Path(directory) / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                source = checkout / driver
                shutil.copytree(original / driver, source)
                self.install_package_fixture(target)
                for relative in (first, second):
                    path = source / relative
                    path.parent.mkdir(exist_ok=True)
                    path.write_text("// Verification fixture\n", encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertIn("Conflicting verification source paths", result.stderr)
                for relative in conflicts:
                    self.assertIn(str(source / relative), result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_assembly_names_differing_only_by_case(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            for location, name, existing in (
                ("package", "ASHENCRYPT.MEMORYFORGE",
                 "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"),
                ("driver", "ASHENCRYPT.MEMORYFORGE",
                 "Assets/AshenCrypt/MemoryForge/Core/AshenCrypt.MemoryForge.asmdef"),
                ("driver", "ASHENCRYPT.FORGEVERIFICATION",
                 "Tools/ForgeReleaseVerification/Forge.ReleaseVerification.asmdef"),
            ):
                with self.subTest(location=location, name=name), tempfile.TemporaryDirectory() as target_dir:
                    target = Path(target_dir)
                    package = self.install_package_fixture(target)
                    parent = package if location == "package" else checkout / driver
                    extra = parent / "Extras/Extra.asmdef"
                    extra.parent.mkdir(exist_ok=True)
                    extra.write_text(json.dumps({"name": name}), encoding="utf-8")

                    result = subprocess.run(
                        [sys.executable, str(script), str(target)],
                        capture_output=True, text=True, check=False,
                    )
                    extra.unlink()

                    conflicting = (target if existing.startswith("Assets/") else checkout) / existing
                    self.assertEqual(1, result.returncode, result.stdout)
                    self.assertIn(f"Duplicate assembly name {name}", result.stderr)
                    self.assertIn(str(extra), result.stderr)
                    self.assertIn(str(conflicting), result.stderr)
                    self.assertEqual("", result.stdout)
                    self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_conflicting_assembly_files_in_one_driver_folder(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for filename, definition in (
            ("Extra.asmdef", {"name": "Fixture.Extra"}),
            ("Extra.asmref", {"reference": "AshenCrypt.ForgeVerification"}),
        ):
            with self.subTest(filename=filename), tempfile.TemporaryDirectory() as directory:
                checkout = Path(directory) / "checkout"
                target = Path(directory) / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                self.install_package_fixture(target)
                editor = checkout / driver / "Editor"
                extra = editor / filename
                extra.write_text(json.dumps(definition), encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertIn("Multiple assembly files in one verification driver folder", result.stderr)
                self.assertIn(str(editor / "Forge.ReleaseVerification.Editor.asmdef"), result.stderr)
                self.assertIn(str(extra), result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

                separate = editor / "Extras"
                separate.mkdir()
                extra.rename(separate / filename)
                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertTrue((target / "Assets/ForgeReleaseVerification/Editor/Extras" / filename).is_file())

    def test_cli_checks_assembly_reference_format_in_import_and_driver(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            shutil.copytree(original / driver, checkout / driver)
            command = [sys.executable, str(script), str(self.project)]
            for root in (
                self.project / "Assets/AshenCrypt/MemoryForge",
                checkout / driver,
            ):
                reference = root / "Extras/Extra.asmref"
                reference.parent.mkdir()
                for contents in (
                    b"{", b"[]", b"{}", b'{"reference":42}', b'{"reference":" "}',
                    b'{"reference":"Other.Assembly","reference":"AshenCrypt.MemoryForge"}',
                ):
                    with self.subTest(root=root, contents=contents):
                        reference.write_bytes(contents)
                        result = subprocess.run(command, capture_output=True, text=True, check=False)
                        self.assertEqual(1, result.returncode, result.stdout)
                        self.assertEqual("", result.stdout)
                        self.assertIn(str(reference), result.stderr)
                        self.assertFalse(self.destination.exists())
                        # Keep the next case independent even when testing the unfixed CLI.
                    if self.destination.exists():
                        shutil.rmtree(self.destination)
                reference.unlink()

            driver_reference = checkout / driver / "Extras/Extra.asmref"
            driver_reference.write_text('{"reference":"AshenCrypt.ForgeVerification"}', encoding="utf-8-sig")
            imported_reference = self.project / "Assets/AshenCrypt/MemoryForge/Extras/Extra.asmref"
            imported_reference.write_text('{"reference":"GUID:f4de40948f4904ecb94b59dd38aab8a1"}', encoding="utf-8")
            result = subprocess.run(command, capture_output=True, text=True, check=False)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual(driver_reference.read_bytes(), (self.destination / "Extras/Extra.asmref").read_bytes())

    def test_cli_rejects_invalid_driver_assembly_definitions(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        source_path = Path("Tools/ForgeReleaseVerification")
        for relative, contents in (
            ("Forge.ReleaseVerification.asmdef", "{"),
            ("Editor/Forge.ReleaseVerification.Editor.asmdef", "[]"),
            ("Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef", '{"name":"Other.Tests"}'),
        ):
            with self.subTest(relative=relative), tempfile.TemporaryDirectory() as checkout_dir:
                checkout = Path(checkout_dir)
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / source_path, checkout / source_path)
                assembly = checkout / source_path / relative
                assembly.write_text(contents, encoding="utf-8")
                with tempfile.TemporaryDirectory() as directory:
                    target = Path(directory)
                    self.install_package_fixture(target)
                    result = subprocess.run(
                        [sys.executable, str(script), str(target)],
                        capture_output=True, text=True, check=False,
                    )
                    self.assertEqual(1, result.returncode)
                    self.assertEqual("", result.stdout)
                    self.assertIn(str(assembly), result.stderr)
                    self.assertNotIn("Traceback", result.stderr)
                    self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_unconfigured_release_playmode_assembly(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        test_assembly = driver / "Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef"
        for field in ("optionalUnityReferences", "defineConstraints"):
            with self.subTest(field=field), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / test_assembly
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                del definition[field]
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(field, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_editor_driver_without_editor_only_platform(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for platforms in (None, [], ["Editor", "Android"]):
            with self.subTest(platforms=platforms), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / "Editor/Forge.ReleaseVerification.Editor.asmdef"
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                if platforms is None:
                    del definition["includePlatforms"]
                else:
                    definition["includePlatforms"] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("includePlatforms", result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_conflicting_or_invalid_editor_platform_exclusions(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for platforms in (["Editor"], ["Android"], "Editor"):
            with self.subTest(platforms=platforms), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / "Editor/Forge.ReleaseVerification.Editor.asmdef"
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["excludePlatforms"] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("excludePlatforms", result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_playmode_platform_filters_that_hide_editor_tests(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            ("includePlatforms", ["Android"]),
            ("excludePlatforms", ["Editor"]),
            ("includePlatforms", "Editor"),
            ("excludePlatforms", [None]),
        )
        for field, platforms in cases:
            with self.subTest(field=field), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / "Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef"
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition[field] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(field, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_runtime_platform_filters_that_break_linux_evidence(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            ("includePlatforms", ["Editor"], "LinuxStandalone64"),
            ("excludePlatforms", ["linuxstandalone64"], "LinuxStandalone64"),
            ("includePlatforms", ["LinuxStandalone64"], "Editor"),
        )
        for field, platforms, missing_platform in cases:
            with self.subTest(field=field, platforms=platforms), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / "Forge.ReleaseVerification.asmdef"
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition[field] = platforms
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(field, result.stderr)
                self.assertIn(missing_platform, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_validates_release_driver_define_constraints(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for relative in ("Forge.ReleaseVerification.asmdef", "Editor/Forge.ReleaseVerification.Editor.asmdef"):
            for constraints in (["UNITY_INCLUDE_TESTS"], None, []):
                with self.subTest(assembly=relative, constraints=constraints), tempfile.TemporaryDirectory() as directory:
                    root = Path(directory)
                    checkout = root / "checkout"
                    target = root / "verification"
                    script = checkout / script_path
                    script.parent.mkdir(parents=True)
                    shutil.copyfile(original / script_path, script)
                    shutil.copytree(original / driver, checkout / driver)
                    assembly = checkout / driver / relative
                    definition = json.loads(assembly.read_text(encoding="utf-8"))
                    definition["defineConstraints"] = constraints
                    assembly.write_text(json.dumps(definition), encoding="utf-8")
                    self.install_package_fixture(target)

                    result = subprocess.run(
                        [sys.executable, str(script), str(target)],
                        capture_output=True, text=True, check=False,
                    )
                    destination = target / "Assets/ForgeReleaseVerification"
                    if constraints == []:
                        self.assertEqual(0, result.returncode, result.stderr)
                        self.assertTrue((destination / relative).is_file())
                    else:
                        self.assertEqual(1, result.returncode, result.stdout)
                        self.assertIn(str(assembly), result.stderr)
                        self.assertIn("defineConstraints", result.stderr)
                        self.assertEqual("", result.stdout)
                        self.assertFalse(destination.exists())

    def test_cli_rejects_test_assembly_flag_on_build_drivers(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for relative in ("Forge.ReleaseVerification.asmdef", "Editor/Forge.ReleaseVerification.Editor.asmdef"):
            with self.subTest(assembly=relative), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["optionalUnityReferences"] = ["TestAssemblies"]
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode, result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("optionalUnityReferences", result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_disabled_engine_references_on_verification_assemblies(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for relative in (
            "Forge.ReleaseVerification.asmdef",
            "Editor/Forge.ReleaseVerification.Editor.asmdef",
            "Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef",
        ):
            with self.subTest(assembly=relative), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["noEngineReferences"] = True
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode, result.stdout)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn("noEngineReferences", result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_missing_release_driver_dependencies(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        cases = (
            ("Forge.ReleaseVerification.asmdef", "AshenCrypt.MemoryForge.Integration"),
            ("Editor/Forge.ReleaseVerification.Editor.asmdef", "Unity.RenderPipelines.Universal.Runtime"),
            ("Tests/Runtime/Forge.ReleaseVerification.Tests.asmdef", "AshenCrypt.ForgeVerification"),
        )
        for relative, dependency in cases:
            with self.subTest(assembly=relative), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                checkout = root / "checkout"
                target = root / "verification"
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                assembly = checkout / driver / relative
                definition = json.loads(assembly.read_text(encoding="utf-8"))
                definition["references"].remove(dependency)
                assembly.write_text(json.dumps(definition), encoding="utf-8")
                self.install_package_fixture(target)

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )
                self.assertEqual(1, result.returncode)
                self.assertIn(str(assembly), result.stderr)
                self.assertIn(dependency, result.stderr)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists())

    def test_missing_compile_input_with_other_sources_fails_without_a_receipt(self):
        with tempfile.TemporaryDirectory() as checkout:
            checkout = Path(checkout)
            script_path = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(Path(__file__).resolve().parents[2] / script_path, script)
            source = checkout / "Tools/ForgeReleaseVerification"
            source.mkdir(parents=True)
            (source / "Valid.cs").write_text("class Valid {}", encoding="utf-8")
            unavailable = source / "Missing.asmref"
            unavailable.symlink_to("does-not-exist")

            result = subprocess.run(
                [sys.executable, str(script), str(self.project)],
                capture_output=True, text=True, check=False,
            )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn(str(unavailable), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_non_compile_alias_of_checkout_compile_folder(self):
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            original = Path(__file__).resolve().parents[2]
            script_path = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            driver_path = Path("Tools/ForgeReleaseVerification")
            source = checkout / driver_path
            shutil.copytree(original / driver_path, source)
            alias = source / "editor"
            alias.mkdir()
            (alias / "README.txt").write_text("no compile inputs", encoding="utf-8")

            result = subprocess.run(
                [sys.executable, str(script), str(self.project)],
                capture_output=True, text=True, check=False, timeout=10,
            )

            self.assertEqual(1, result.returncode, result.stdout)
            self.assertEqual("", result.stdout)
            self.assertIn("Conflicting verification source paths", result.stderr)
            self.assertIn(str(source / "Editor"), result.stderr)
            self.assertIn(str(alias), result.stderr)
            self.assertFalse(self.destination.exists())

    def test_cli_rejects_case_aliases_of_checkout_source_roots(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver_path = Path("Tools/ForgeReleaseVerification")
        for relative in (driver_path.parent, driver_path):
            with self.subTest(relative=relative), tempfile.TemporaryDirectory() as directory:
                checkout = Path(directory).resolve()
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver_path, checkout / driver_path)
                expected = checkout / relative
                alias = expected.with_name(expected.name.lower())
                if alias.exists():
                    intermediate = expected.with_name("RenameSourceRoot")
                    expected.rename(intermediate)
                    intermediate.rename(alias)
                else:
                    alias.mkdir()
                (alias / "Retired.cs").write_text("class Retired {}", encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(self.project)],
                    capture_output=True, text=True, check=False, timeout=10,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn("Conflicting verification source paths", result.stderr)
                self.assertIn(str(expected), result.stderr)
                self.assertIn(str(alias), result.stderr)
                self.assertFalse(self.destination.exists())

    def test_unreadable_compile_file_stops_preparation_before_copying(self):
        with tempfile.TemporaryDirectory() as directory:
            checkout = Path(directory)
            script_relative = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_relative
            script.parent.mkdir(parents=True)
            shutil.copyfile(Path(__file__).resolve().parents[2] / script_relative, script)
            source = checkout / "Tools/ForgeReleaseVerification"
            shutil.copytree(Path(__file__).resolve().parents[2] / "Tools/ForgeReleaseVerification", source)
            (source / "A.cs").write_text("class A {}", encoding="utf-8")
            unreadable = source / "Z.cs"
            unreadable.write_text("class Z {}", encoding="utf-8")

            # Inject an open failure regardless of the test runner's permissions.
            bootstrap = """
import runpy
import sys

unreadable = sys.argv[1]

def deny_open(event, args):
    if event in {"open", "shutil.copyfile"} and str(args[0]) == unreadable:
        raise PermissionError("Cannot read " + unreadable)

sys.addaudithook(deny_open)
sys.argv = sys.argv[2:]
runpy.run_path(sys.argv[0], run_name="__main__")
"""
            result = subprocess.run(
                [sys.executable, "-c", bootstrap, str(unreadable), str(script), str(self.project)],
                capture_output=True, text=True, check=False,
            )

            self.assertEqual(1, result.returncode)
            self.assertEqual("", result.stdout)
            self.assertIn(str(unreadable), result.stderr)
            self.assertFalse(self.destination.exists())

    def test_linked_checkout_compile_input_is_not_staged(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            checkout = root / "checkout"
            script_path = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(Path(__file__).resolve().parents[2] / script_path, script)
            source = checkout / "Tools/ForgeReleaseVerification"
            source.mkdir(parents=True)
            (source / "Valid.cs").write_text("class Valid {}", encoding="utf-8")
            external = root / "External.cs"
            external.write_text("class External {}", encoding="utf-8")
            linked = source / "Linked.cs"
            linked.symlink_to(external)

            result = subprocess.run(
                [sys.executable, str(script), str(self.project)],
                capture_output=True, text=True, check=False,
            )

            self.assertEqual(1, result.returncode)
            self.assertEqual("", result.stdout)
            self.assertIn("Symbolic links", result.stderr)
            self.assertIn(str(linked), result.stderr)
            self.assertFalse(self.destination.exists())

    def test_cli_rejects_linked_checkout_tools_directory_before_staging(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            checkout = root / "checkout"
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(original / script_path, script)
            external = root / "external-tools"
            shutil.copytree(original / "Tools/ForgeReleaseVerification", external / "ForgeReleaseVerification")
            linked = checkout / "Tools"
            linked.symlink_to(external, target_is_directory=True)

            result = subprocess.run(
                [sys.executable, str(script), str(self.project)],
                capture_output=True, text=True, check=False,
            )

            self.assertEqual(1, result.returncode, result.stdout)
            self.assertEqual("", result.stdout)
            self.assertIn("Symbolic links", result.stderr)
            self.assertIn(str(linked), result.stderr)
            self.assertFalse(self.destination.exists())

    def test_checkout_compile_directories_stop_preparation_before_copying(self):
        original = Path(__file__).resolve().parents[2]
        script_path = Path("scripts/forge/prepare_release_verification.py")
        driver = Path("Tools/ForgeReleaseVerification")
        for filename in ("Extra.asmdef", "Extra.ASMREF", "Extra.CS"):
            with self.subTest(filename=filename), tempfile.TemporaryDirectory() as directory:
                checkout = Path(directory) / "checkout"
                target = Path(directory) / "verification"
                self.install_package_fixture(target)
                script = checkout / script_path
                script.parent.mkdir(parents=True)
                shutil.copyfile(original / script_path, script)
                shutil.copytree(original / driver, checkout / driver)
                invalid = checkout / driver / filename
                invalid.mkdir()
                (invalid / "Probe.cs").write_text("class Probe {}", encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(target)],
                    capture_output=True, text=True, check=False,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertFalse((target / "Assets/ForgeReleaseVerification").exists(), result.stderr)
                self.assertIn("Expected a regular verification compile source", result.stderr)
                self.assertIn(str(invalid), result.stderr)

    def test_stale_compile_inputs_stop_preparation_before_copying(self):
        stale_dir = self.destination / "Removed"
        stale_dir.mkdir(parents=True)
        for filename in ("Retired.cs", "Retired.asmdef", "Retired.asmref"):
            with self.subTest(filename=filename):
                stale = stale_dir / filename
                stale.write_text("stale", encoding="utf-8")
                try:
                    with self.assertRaisesRegex(ValueError, re.escape(filename)):
                        prepare(self.project)
                    self.assertEqual("stale", stale.read_text(encoding="utf-8"))
                    self.assertFalse((self.destination / "PlayerEvidence.cs").exists())
                finally:
                    stale.unlink()

    def test_cli_rejects_case_aliases_of_planned_paths_in_destination(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for is_directory in (True, False):
            with self.subTest(is_directory=is_directory), tempfile.TemporaryDirectory() as temporary:
                project = Path(temporary)
                self.install_package_fixture(project)
                destination = project / "Assets/ForgeReleaseVerification"
                alias = destination / "editor"
                alias.parent.mkdir(parents=True)
                if is_directory:
                    alias.mkdir()
                    original = alias / "Retired.cs.meta"
                else:
                    original = alias
                original.write_text("existing asset", encoding="utf-8")
                before = set(destination.rglob("*"))

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False, timeout=10,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(alias), result.stderr)
                self.assertIn(str(destination / "Editor"), result.stderr)
                self.assertEqual(before, set(destination.rglob("*")))
                self.assertEqual("existing asset", original.read_text(encoding="utf-8"))

    def test_cli_rejects_imported_compile_paths_that_collide_ignoring_case(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        cases = (
            ("Probe/Example.cs", "Probe/example.CS", "Probe/Example.cs", "Probe/example.CS"),
            ("Probe/First.cs", "probe/Second.cs", "Probe", "probe"),
        )
        for first, second, first_conflict, second_conflict in cases:
            with self.subTest(first=first, second=second), tempfile.TemporaryDirectory() as temporary:
                project = Path(temporary)
                package = self.install_package_fixture(project)
                for relative in (first, second):
                    source = package / relative
                    source.parent.mkdir(parents=True, exist_ok=True)
                    source.write_text("// compile input", encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False, timeout=10,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn("Conflicting Memory Forge compile paths", result.stderr)
                for conflict in (first_conflict, second_conflict):
                    self.assertIn(str(package / conflict), result.stderr)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_non_compile_alias_of_imported_compile_folder(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        package = self.project / "Assets/AshenCrypt/MemoryForge"
        compile_folder = package / "Probe"
        compile_folder.mkdir()
        (compile_folder / "Example.cs").write_text("// compile input", encoding="utf-8")
        alias = package / "probe"
        alias.mkdir()
        (alias / "README.txt").write_text("no compile inputs", encoding="utf-8")

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False, timeout=10,
        )

        self.assertEqual(1, result.returncode, result.stdout)
        self.assertEqual("", result.stdout)
        self.assertIn("Conflicting Memory Forge compile paths", result.stderr)
        self.assertIn(str(compile_folder), result.stderr)
        self.assertIn(str(alias), result.stderr)
        self.assertFalse(self.destination.exists())

    def test_cli_rejects_case_aliases_of_import_roots(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for relative in ("AshenCrypt", "AshenCrypt/MemoryForge"):
            with self.subTest(relative=relative), tempfile.TemporaryDirectory() as temporary:
                project = Path(temporary)
                self.install_package_fixture(project)
                expected = project / "Assets" / relative
                alias = expected.with_name(expected.name.lower())
                shutil.copytree(expected, alias)

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False, timeout=10,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(alias), result.stderr)
                self.assertIn(str(expected), result.stderr)
                self.assertFalse((project / "Assets/ForgeReleaseVerification").exists())

    def test_cli_rejects_case_alias_of_staging_root(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for is_directory in (True, False):
            with self.subTest(is_directory=is_directory), tempfile.TemporaryDirectory() as temporary:
                project = Path(temporary)
                self.install_package_fixture(project)
                destination = project / "Assets/ForgeReleaseVerification"
                alias = destination.with_name("forgereleaseverification")
                original = alias
                if is_directory:
                    alias.mkdir()
                    original = alias / "Retired.cs"
                original.write_text("existing asset", encoding="utf-8")

                result = subprocess.run(
                    [sys.executable, str(script), str(project)],
                    capture_output=True, text=True, check=False, timeout=10,
                )

                self.assertEqual(1, result.returncode, result.stdout)
                self.assertEqual("", result.stdout)
                self.assertIn(str(alias), result.stderr)
                self.assertIn(str(destination), result.stderr)
                self.assertNotIn(destination.name, {entry.name for entry in destination.parent.iterdir()})
                self.assertEqual("existing asset", original.read_text(encoding="utf-8"))

    def test_staged_compile_directories_stop_preparation_without_a_receipt(self):
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"
        for filename in ("Retired.asmdef", "Retired.ASMREF", "Retired.cs"):
            with self.subTest(filename=filename):
                retired = self.destination / "Editor" / filename
                retired.mkdir(parents=True)
                try:
                    result = subprocess.run(
                        [sys.executable, str(script), str(self.project)],
                        capture_output=True, text=True, check=False, timeout=10,
                    )

                    self.assertEqual(1, result.returncode, result.stdout)
                    self.assertEqual("", result.stdout)
                    self.assertIn(str(retired), result.stderr)
                    self.assertEqual({retired, retired.parent}, set(self.destination.rglob("*")))
                finally:
                    retired.rmdir()

    def test_broken_staged_compile_link_stops_preparation_without_a_receipt(self):
        retired = self.destination / "Removed/Retired.asmref"
        retired.parent.mkdir(parents=True)
        retired.symlink_to("no-longer-present")
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn(str(retired), result.stderr)
        self.assertTrue(retired.is_symlink())
        self.assertEqual({retired, retired.parent}, set(self.destination.rglob("*")))

    def test_linked_checkout_directory_stops_preparation_before_copying(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            checkout = root / "checkout"
            script_path = Path("scripts/forge/prepare_release_verification.py")
            script = checkout / script_path
            script.parent.mkdir(parents=True)
            shutil.copyfile(Path(__file__).resolve().parents[2] / script_path, script)
            source = checkout / "Tools/ForgeReleaseVerification"
            source.mkdir(parents=True)
            (source / "Valid.cs").write_text("class Valid {}", encoding="utf-8")
            external = root / "external"
            external.mkdir()
            (external / "Omitted.cs").write_text("class Omitted {}", encoding="utf-8")
            linked = source / "Linked"
            linked.symlink_to(external, target_is_directory=True)

            result = subprocess.run(
                [sys.executable, str(script), str(self.project)],
                capture_output=True, text=True, check=False,
            )

            self.assertEqual(1, result.returncode)
            self.assertEqual("", result.stdout)
            self.assertIn("Symbolic links", result.stderr)
            self.assertIn(str(linked), result.stderr)
            self.assertFalse(self.destination.exists())

    def test_unreadable_checkout_sources_stop_preparation_before_copying(self):
        checkout = Path(__file__).resolve().parents[2]
        unavailable = checkout / "Tools/ForgeReleaseVerification/Tests"
        scan = os.scandir

        def scandir(path):
            if Path(path) == unavailable:
                raise PermissionError(13, "Permission denied", str(unavailable))
            return scan(path)

        with patch("os.scandir", side_effect=scandir):
            with self.assertRaisesRegex(PermissionError, re.escape(str(unavailable))):
                prepare(self.project)

        self.assertFalse(self.destination.exists())

    def test_linked_staged_directory_stops_preparation_without_a_receipt(self):
        self.destination.mkdir()
        external = self.project / "external"
        external.mkdir()
        stale = external / "Retired.cs"
        stale.write_text("class Retired {}", encoding="utf-8")
        link = self.destination / "Retired"
        link.symlink_to(external, target_is_directory=True)
        script = Path(__file__).resolve().parents[2] / "scripts/forge/prepare_release_verification.py"

        result = subprocess.run(
            [sys.executable, str(script), str(self.project)],
            capture_output=True, text=True, check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertEqual("", result.stdout)
        self.assertIn(str(link), result.stderr)
        self.assertEqual([link], list(self.destination.iterdir()))
        self.assertEqual("class Retired {}", stale.read_text(encoding="utf-8"))

    def test_unreadable_staged_directory_stops_preparation_before_copying(self):
        unavailable = self.destination / "Unverified"
        unavailable.mkdir(parents=True)
        stale = unavailable / "Retired.cs"
        stale.write_text("stale", encoding="utf-8")
        scan = os.scandir

        def scandir(path):
            if Path(path) == unavailable:
                raise PermissionError(13, "Permission denied", str(unavailable))
            return scan(path)

        with patch("os.scandir", side_effect=scandir):
            with self.assertRaisesRegex(PermissionError, "Unverified"):
                prepare(self.project)

        self.assertEqual([unavailable], list(self.destination.iterdir()))
        self.assertEqual("stale", stale.read_text(encoding="utf-8"))

    def test_blocked_compile_paths_stop_preparation_before_copying(self):
        self.destination.mkdir()
        blocked = self.destination / "Tests"
        blocked.write_text("existing file", encoding="utf-8")

        with self.assertRaisesRegex(ValueError, r"Expected a directory.*Tests"):
            prepare(self.project)
        self.assertEqual([blocked], list(self.destination.iterdir()))
        self.assertEqual("existing file", blocked.read_text(encoding="utf-8"))

    def test_directory_at_compile_file_path_stops_preparation_before_copying(self):
        blocked = self.destination / "PlayerEvidence.cs"
        blocked.mkdir(parents=True)
        sentinel = blocked / "keep.txt"
        sentinel.write_text("existing content", encoding="utf-8")

        with self.assertRaisesRegex(ValueError, r"Expected a file.*PlayerEvidence\.cs"):
            prepare(self.project)

        self.assertEqual([blocked], list(self.destination.iterdir()))
        self.assertEqual("existing content", sentinel.read_text(encoding="utf-8"))

    def test_linked_staging_paths_stop_preparation_before_copying(self):
        for relative in ("Assets", "Assets/ForgeReleaseVerification",
                         "Assets/ForgeReleaseVerification/Tests",
                         "Assets/ForgeReleaseVerification/PlayerEvidence.cs"):
            with self.subTest(path=relative), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                project = root / "verification"
                external = root / "external"
                external.mkdir()
                link = project / relative
                link.parent.mkdir(parents=True)
                is_directory = link.suffix != ".cs"
                target = external if is_directory else external / "PlayerEvidence.cs"
                link.symlink_to(target, target_is_directory=is_directory)
                self.install_package_fixture(project)

                with self.assertRaisesRegex(ValueError, r"Symbolic links.*" + re.escape(str(link))):
                    prepare(project)

                self.assertTrue(link.is_symlink())
                self.assertEqual([], [p for p in project.rglob("*.cs") if p.is_file()])
                self.assertEqual([], list(external.rglob("*.cs")))

    def test_rerun_preserves_unity_metadata_and_receipt(self):
        first = prepare(self.project)
        meta = self.destination / "PlayerEvidence.cs.meta"
        meta.write_text("guid: fixture\n", encoding="utf-8")
        self.assertEqual(first, prepare(self.project))
        self.assertEqual("guid: fixture\n", meta.read_text(encoding="utf-8"))
        self.assertEqual(
            {item["path"]: item["sha256"] for item in first["files"]},
            {
                str(path.relative_to(self.project)): hashlib.sha256(path.read_bytes()).hexdigest()
                for path in self.destination.rglob("*")
                if path.suffix in (".cs", ".asmdef")
            },
        )

    def test_rerun_leaves_identical_compile_inputs_untouched(self):
        first = prepare(self.project)
        staged = [self.project / item["path"] for item in first["files"]]
        self.assertTrue(staged)
        for path in staged:
            stamp = path.stat().st_mtime_ns - 10_000_000_000
            os.utime(path, ns=(stamp, stamp))
        timestamps = {path: path.stat().st_mtime_ns for path in staged}

        self.assertEqual(first, prepare(self.project))
        self.assertEqual(timestamps, {path: path.stat().st_mtime_ns for path in staged})
