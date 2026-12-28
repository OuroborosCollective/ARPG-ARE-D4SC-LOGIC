"""Unit tests for static Unity/Android CI contracts, NOT Unity runtime tests."""
import hashlib
import io
import json
import os
from pathlib import Path
import random
import shutil
import subprocess
import sys
import tempfile
import tracemalloc
import unittest
from unittest.mock import patch
import zipfile
import zlib

from scripts.ci.unity_contract import inspect_project, inspect_apk, create_apk_receipt

ROOT = Path(__file__).resolve().parents[2]


class UnityContractTests(unittest.TestCase):
    def test_pinned_unity_editor_has_no_nonexistent_input_package(self):
        # Verified against installed Unity 2022.3.62f1 BuiltInPackages and real UPM failure.
        # UnityEngine.Input exists in InputLegacyModule.dll; there is no com.unity.modules.input.
        dependencies = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))["dependencies"]
        self.assertNotIn("com.unity.modules.input", dependencies,
                         "Unity 2022.3.62f1 package manager cannot resolve com.unity.modules.input@1.0.0")

    def test_repository_ready_for_licensed_unity_runner(self):
        self.assertEqual([], inspect_project(ROOT))

    def test_preflight_rejects_malformed_manifest_structure(self):
        malformed = (
            None,
            [],
            {'dependencies': None},
            {'dependencies': ['com.unity.test-framework']},
            {'dependencies': 'com.unity.test-framework'},
        )
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for data in malformed:
                with self.subTest(manifest=data):
                    manifest.write_text(json.dumps(data), encoding='utf-8')
                    result = subprocess.run(
                        [sys.executable, 'scripts/ci/unity_contract.py', 'preflight',
                         '--project', str(target)],
                        cwd=ROOT, capture_output=True, text=True, timeout=10,
                    )
                    self.assertEqual(result.returncode, 1)
                    self.assertEqual(result.stdout,
                                     'PREFLIGHT ERROR: Invalid Unity packages manifest\n')
                    self.assertEqual(result.stderr, '')

    def test_preflight_reports_manifest_that_exceeds_decoder_recursion_limit(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            depth = 200_000
            (target / 'Packages/manifest.json').write_text(
                '{"dependencies": {"com.unity.test-framework": "1.8.0"}, '
                '"metadata": ' + '[' * depth + '0' + ']' * depth + '}',
                encoding='utf-8',
            )
            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'preflight',
                 '--project', str(target)],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )
            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, 'PREFLIGHT ERROR: Invalid Unity packages manifest\n')
            self.assertEqual(result.stderr, '')

    def test_preflight_rejects_duplicate_manifest_keys(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for data in (
                '{"dependencies": {}, "dependencies": {"com.unity.test-framework": "1.8.0"}}',
                '{"dependencies": {"com.unity.test-framework": null, '
                '"com.unity.test-framework": "1.8.0"}}',
            ):
                with self.subTest(manifest=data):
                    manifest.write_text(data, encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     ['Invalid Unity packages manifest'])

    def test_preflight_rejects_non_json_numbers_in_manifest_metadata(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for value in ('NaN', 'Infinity', '-Infinity', '0'):
                with self.subTest(value=value):
                    manifest.write_text(
                        '{"dependencies": {"com.unity.test-framework": "1.8.0"}, '
                        '"metadata": {"value": ' + value + '}}',
                        encoding='utf-8',
                    )
                    expected = [] if value == '0' else ['Invalid Unity packages manifest']
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_rejects_unpaired_manifest_surrogates(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for metadata, expected in (
                (r'{"\ud800": "value"}', ['Invalid Unity packages manifest']),
                (r'["\udfff"]', ['Invalid Unity packages manifest']),
                (r'{"\ud83d\ude00": ["\ud83d\ude00", "\\ud800"]}', []),
            ):
                with self.subTest(metadata=metadata):
                    manifest.write_text(
                        '{"dependencies": {"com.unity.test-framework": "1.8.0"}, '
                        '"metadata": ' + metadata + '}',
                        encoding='utf-8',
                    )
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_validates_optional_testables_package_list(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for fields, expected in (
                ({}, []),
                ({'testables': []}, []),
                ({'testables': ['com.ouroboros.fadenwerk', 'com.example.some_package-2']}, []),
                ({'testables': None}, ['Unity manifest testables must be an array']),
                ({'testables': 'com.ouroboros.fadenwerk'}, ['Unity manifest testables must be an array']),
                ({'testables': {}}, ['Unity manifest testables must be an array']),
                ({'testables': ['com.ouroboros.fadenwerk', 3, 'com.example/typo', '']}, [
                    'Invalid Unity testables package name at index 1: 3',
                    "Invalid Unity testables package name at index 2: 'com.example/typo'",
                    "Invalid Unity testables package name at index 3: ''",
                ]),
            ):
                with self.subTest(fields=fields):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        **fields,
                    }), encoding='utf-8')
                    self.assertEqual(expected, inspect_project(target))

    def test_preflight_requires_an_absolute_http_scoped_registry_url(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for url, valid in (
                ('https://registry.example.invalid:8443/npm/', True),
                ('http://[::1]:4873/', True),
                ('https://registry.example.invalid/npm/%7Btools%7D?q=%22tag%22', True),
                ('https://reg|istry.example.invalid/npm/', False),
                ('https://registry.example.invalid/npm/{tools}', False),
                ('https://registry.example.invalid/npm/?q="tag"', False),
                ('https://registry.example.invalid/npm%2Ftest/?name=%40example%2ftool', True),
                ('https://registry.example.invalid/npm/%', False),
                ('https://registry.example.invalid/npm/%2', False),
                ('https://registry.example.invalid/npm/?name=%GG', False),
                ('not-a-url', False),
                ('//registry.example.invalid/npm/', False),
                ('https:///npm/', False),
                ('file:///tmp/registry', False),
                ('https://registry.example.invalid:bad/', False),
                ('https://[::1/npm/', False),
                ('https://registry.example.invalid/\nregistry', False),
                ('https://registry.example.invalid/\x00', False),
            ):
                with self.subTest(url=url):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        'scopedRegistries': [{
                            'name': 'Example Tools', 'url': url, 'scopes': ['com.example'],
                        }],
                    }), encoding='utf-8')
                    expected = [] if valid else ['Invalid Unity scoped registry url at index 0']
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_rejects_multiple_raw_registry_userinfo_delimiters(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for authority, expected in (
                ('team@example@registry.example.invalid', ['Invalid Unity scoped registry url at index 0']),
                ('team%40example@registry.example.invalid', []),
                ('team@[::1]:4873', []),
                ('registry.example.invalid', []),
            ):
                with self.subTest(authority=authority):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        'scopedRegistries': [{
                            'name': 'Example Tools', 'url': f'https://{authority}/npm/',
                            'scopes': ['com.example'],
                        }],
                    }), encoding='utf-8')
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_reserves_authority_brackets_for_registry_ip_literals(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for authority, valid in (
                ('team[tools]@[::1]', False),
                ('team:pass]@[::1]', False),
                ('[::1]extra:4873', False),
                ('prefix[::1]', False),
                ('team%5Btools%5D@[::1]:4873', True),
                ('[::1]', True),
            ):
                with self.subTest(authority=authority):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        'scopedRegistries': [{
                            'name': 'Example Tools', 'url': f'https://{authority}/npm/',
                            'scopes': ['com.example'],
                        }],
                    }), encoding='utf-8')
                    expected = [] if valid else ['Invalid Unity scoped registry url at index 0']
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_rejects_raw_brackets_outside_registry_url_authority(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for suffix, valid in (
                ('/npm/[tools]', False),
                ('/npm/?scope=[tools]', False),
                ('/npm/#section]', False),
                ('/npm/%5Btools%5D?scope=%5btools%5d#section%5D', True),
            ):
                with self.subTest(suffix=suffix):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        'scopedRegistries': [{
                            'name': 'Example Tools',
                            'url': 'https://[::1]:4873' + suffix,
                            'scopes': ['com.example'],
                        }],
                    }), encoding='utf-8')
                    expected = [] if valid else ['Invalid Unity scoped registry url at index 0']
                    self.assertEqual(inspect_project(target), expected)

    def test_preflight_validates_optional_scoped_registry_structure(self):
        valid = {
            'name': 'Example Tools',
            'url': 'https://example.invalid/tools',
            'scopes': ['com.example', 'com.example.tools.build'],
        }
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for fields, expected in (
                ({}, []),
                ({'scopedRegistries': []}, []),
                ({'scopedRegistries': [valid]}, []),
                ({'scopedRegistries': None}, ['Unity manifest scopedRegistries must be an array']),
                ({'scopedRegistries': valid}, ['Unity manifest scopedRegistries must be an array']),
                ({'scopedRegistries': [valid, None]}, ['Unity scoped registry at index 1 must be an object']),
                ({'scopedRegistries': [{**valid, 'name': ' '}]}, ['Invalid Unity scoped registry name at index 0']),
                ({'scopedRegistries': [{**valid, 'url': 123}]}, ['Invalid Unity scoped registry url at index 0']),
                ({'scopedRegistries': [{**valid, 'scopes': 'com.example'}]},
                 ['Invalid Unity scoped registry scopes at index 0']),
                ({'scopedRegistries': [{**valid, 'scopes': ['com.example', False]}]},
                 ['Invalid Unity scoped registry scopes at index 0']),
            ):
                with self.subTest(fields=fields):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0'},
                        **fields,
                    }), encoding='utf-8')
                    self.assertEqual(expected, inspect_project(target))

    def test_preflight_rejects_blank_dependency_names(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for package in ('', ' \t'):
                with self.subTest(package=package):
                    manifest.write_text(json.dumps({
                        'dependencies': {
                            'com.unity.test-framework': '1.8.0',
                            package: 'file:../example',
                        },
                    }), encoding='utf-8')
                    self.assertEqual(
                        [f'Invalid Unity package name: {package!r}'],
                        inspect_project(target),
                    )

    def test_preflight_validates_package_name_characters_without_restricting_references(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for package, reference, valid in (
                (' com.example.local', 'file:../example', False),
                ('com.example.local ', 'file:../example', False),
                ('com.example.local\ttool', 'file:../example', False),
                ('com.example.Local', 'file:../example', False),
                ('com.example.café', 'file:../example', False),
                ('com.example/local', 'file:../example', False),
                ('com.example.local_tool-2', 'file:../example', True),
                ('com.example.git-tool', 'https://example.org/repo.git#v1.0.0', True),
            ):
                with self.subTest(package=package):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0', package: reference},
                    }), encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     [] if valid else [f'Invalid Unity package name: {package!r}'])

    def test_preflight_rejects_invalid_package_references(self):
        framework = 'com.unity.test-framework'
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            for package, reference in (
                (framework, None),
                (framework, 1),
                (framework, ''),
                (framework, '  '),
                ('com.example.local', {'path': 'file:../example'}),
                ('com.example.local', 'file:../example'),
            ):
                with self.subTest(package=package, reference=reference):
                    dependencies = {framework: '1.8.0', package: reference}
                    manifest.write_text(json.dumps({'dependencies': dependencies}), encoding='utf-8')
                    self.assertEqual(
                        inspect_project(target),
                        [] if reference == 'file:../example'
                        else [f'Invalid Unity package reference: {package!r}'],
                    )

    def test_preflight_rejects_nul_in_package_references(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            manifest = target / 'Packages/manifest.json'
            package = 'com.example.tool'
            for reference, valid in (
                ('file:../Shared Packages/tool\x00suffix', False),
                ('https://example.org/tool.git#v1.0.0\x00', False),
                ('file:../Shared Packages/tool', True),
                ('https://example.org/tool.git#v1.0.0', True),
            ):
                with self.subTest(reference=reference):
                    manifest.write_text(json.dumps({
                        'dependencies': {'com.unity.test-framework': '1.8.0', package: reference},
                    }), encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     [] if valid else [f'Invalid Unity package reference: {package!r}'])

    def test_preflight_reports_required_files_with_invalid_utf8(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            invalid_files = ('Packages/manifest.json', 'Assets/Editor/ArpgBuildTools.cs')
            for relative in invalid_files:
                path = target / relative
                path.write_bytes(path.read_bytes() + b'\xff')

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'preflight',
                 '--project', str(target)],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )
            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stderr, '')
            self.assertEqual(result.stdout.splitlines(), [
                f'PREFLIGHT ERROR: Source file is not valid UTF-8: {relative}'
                for relative in invalid_files
            ])

    def test_preflight_rejects_nul_bytes_in_required_sources(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            for relative in ('Assets/Scripts/Core/ArpgSimulation.cs',
                             'Assets/Tests/PlayMode/ArenaBootSmokeTests.cs'):
                path = target / relative
                original = path.read_bytes()
                for contents in (b'\x00', original + b'\x00'):
                    with self.subTest(relative=relative, size=len(contents)):
                        path.write_bytes(contents)
                        self.assertEqual(inspect_project(target),
                                         [f'Source file contains a NUL byte: {relative}'])
                path.write_bytes(original)
            self.assertEqual(inspect_project(target), [])

    def test_preflight_rejects_blank_required_sources(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            blank_files = {
                'Assets/Scripts/Core/ArpgSimulation.cs': '',
                'Assets/Scripts/Runtime/ArenaRuntime.cs': ' \t\n',
                'Assets/Tests/PlayMode/ArenaBootSmokeTests.cs': '\ufeff\n',
            }
            for relative, content in blank_files.items():
                (target / relative).write_text(content, encoding='utf-8')

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'preflight',
                 '--project', str(target)],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )
            self.assertEqual(result.returncode, 1)
            self.assertCountEqual(result.stdout.splitlines(), [
                f'PREFLIGHT ERROR: Source file is blank: {relative}'
                for relative in blank_files
            ])
            self.assertEqual(result.stderr, '')

    def test_preflight_reports_required_file_io_errors(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            relative = 'Packages/manifest.json'
            for operation in ('stat', 'read_text'):
                original = getattr(Path, operation)

                def fail_for_manifest(path, *args, **kwargs):
                    if path == target / relative:
                        raise PermissionError('permission denied')
                    return original(path, *args, **kwargs)

                with self.subTest(operation=operation), patch.object(Path, operation, fail_for_manifest):
                    self.assertEqual(['Cannot read source file: ' + relative], inspect_project(target))

    def test_rejects_unpinned_unity_version(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            version = target / 'ProjectSettings/ProjectVersion.txt'
            version.write_text('m_EditorVersion: 2099.0.1f1\n', encoding='utf-8')
            self.assertTrue(any('unity version' in error.lower() for error in inspect_project(target)))

    def test_preflight_requires_one_exact_editor_version_field(self):
        for version_text in (
            'm_EditorVersion: 6000.7.1f10\n',
            '# m_EditorVersion: 6000.7.1f1\nm_EditorVersion: 2099.0.1f1\n',
            'm_EditorVersion: 6000.7.1f1\nm_EditorVersion: 2099.0.1f1\n',
        ):
            with self.subTest(version_text=version_text), tempfile.TemporaryDirectory() as folder:
                target = Path(folder)
                self._copy_contract_files(target)
                (target / 'ProjectSettings/ProjectVersion.txt').write_text(
                    version_text, encoding='utf-8',
                )
                self.assertEqual(inspect_project(target),
                                 ['Pinned Unity version does not match 6000.7.1f1'])

    def test_preflight_requires_one_exact_editor_revision_field(self):
        for revision_fields in (
            '',
            'm_EditorVersionWithRevision: 6000.7.1f1 (000000000000)\n',
            'm_EditorVersionWithRevision: 6000.7.1f10 (d6f3d73be958)\n',
            '# m_EditorVersionWithRevision: 6000.7.1f1 (d6f3d73be958)\n',
            'm_EditorVersionWithRevision: 6000.7.1f1 (d6f3d73be958)\n' * 2,
        ):
            with self.subTest(revision_fields=revision_fields), tempfile.TemporaryDirectory() as folder:
                target = Path(folder)
                self._copy_contract_files(target)
                (target / 'ProjectSettings/ProjectVersion.txt').write_text(
                    'm_EditorVersion: 6000.7.1f1\n' + revision_fields, encoding='utf-8',
                )
                result = subprocess.run(
                    [sys.executable, 'scripts/ci/unity_contract.py', 'preflight',
                     '--project', str(target)],
                    cwd=ROOT, capture_output=True, text=True, timeout=10,
                )
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertEqual(result.stdout.strip(),
                                 'PREFLIGHT ERROR: Pinned Unity revision does not match '
                                 '6000.7.1f1 (d6f3d73be958)')
                self.assertEqual(result.stderr, '')

    def test_preflight_accepts_the_pinned_editor_version_with_a_utf8_bom(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            version = target / 'ProjectSettings/ProjectVersion.txt'
            version.write_text(version.read_text(encoding='utf-8'), encoding='utf-8-sig')
            self.assertEqual([], inspect_project(target))

    def test_rejects_mixed_playmode_editor_pins(self):
        from scripts.ci.unity_contract import VERSION
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            text = wf.read_text(encoding='utf-8')
            self.assertEqual(2, text.count("unityVersion: '" + VERSION + "'"))
            wf.write_text(text.replace("unityVersion: '" + VERSION + "'",
                                       "unityVersion: '2099.0.1f1'", 1), encoding='utf-8')
            self.assertIn('Unity workflow editor pin mismatch in .github/workflows/unity-playmode-smoke.yml',
                          inspect_project(target))

    def test_rejects_mismatched_android_receipt_pin(self):
        from scripts.ci.unity_contract import VERSION
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-android-build.yml'
            text = wf.read_text(encoding='utf-8')
            self.assertEqual(1, text.count('--unity-version ' + VERSION))
            wf.write_text(text.replace('--unity-version ' + VERSION,
                                       '--unity-version 2099.0.1f1'), encoding='utf-8')
            self.assertIn('Android receipt editor pin mismatch', inspect_project(target))

    def test_rejects_unreachable_pr_test_workflow(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            wf.write_text(wf.read_text(encoding='utf-8').replace('  pull_request:', '  never_pr:'), encoding='utf-8')
            self.assertTrue(any('pull_request' in error for error in inspect_project(target)))

    def test_preflight_requires_pull_request_as_a_direct_workflow_event(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            without_trigger = original.replace('  pull_request:\n', '', 1)
            examples = (
                without_trigger.replace('        run: |\n',
                                        "        run: |\n          : <<'YAML'\n"
                                        '          pull_request:\n          YAML\n', 1),
                without_trigger.replace('  workflow_dispatch:\n',
                                        '  workflow_dispatch:\n    inputs:\n      pull_request:\n'
                                        '        type: string\n', 1),
            )
            for text in examples:
                with self.subTest(workflow=text[:600]):
                    workflow.write_text(text, encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     ['Unity playmode smoke must have pull_request trigger'])

    def test_preflight_rejects_duplicate_workflow_trigger_keys(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            examples = (
                original + "\n'on': workflow_dispatch\n",
                original.replace('on:\n', '"on": [workflow_dispatch]\non:\n', 1),
                original.replace('  pull_request:\n',
                                 '  pull_request:\n  "pull_request":\n', 1),
            )
            for index, workflow_text in enumerate(examples):
                with self.subTest(example=index):
                    workflow.write_text(workflow_text, encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     ['Unity playmode smoke must have pull_request trigger'])

    def test_preflight_requires_a_single_workflow_document(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            cases = {
                'explicit single document': ('# workflow\n--- # start\n' + original
                                             + '\n... # end\n# trailing comment\n', []),
                'trigger in second document': ('name: separate\n--- # next\n' + original,
                                                ['Unity playmode smoke must have pull_request trigger']),
                'trigger in first document': (original + '\n---\njobs: {}\n',
                                               ['Unity playmode smoke must have pull_request trigger']),
                'content after document end': (original.replace('permissions:', '...\npermissions:', 1),
                                               ['Unity playmode smoke must have pull_request trigger']),
            }
            for name, (workflow_text, errors) in cases.items():
                with self.subTest(case=name):
                    workflow.write_text(workflow_text, encoding='utf-8')
                    self.assertEqual(inspect_project(target), errors)

    def test_preflight_rejects_duplicate_non_pr_workflow_events(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for event in ('workflow_dispatch', '"workflow_dispatch"', "'workflow_dispatch'"):
                with self.subTest(event=event):
                    workflow.write_text(original.replace(
                        '  pull_request:\n', f'  pull_request:\n  {event}: {{}}\n', 1,
                    ), encoding='utf-8')
                    self.assertEqual(inspect_project(target),
                                     ['Unity playmode smoke must have pull_request trigger'])

    def test_preflight_rejects_filters_on_the_playmode_pull_request_event(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for options in ('\n    types: [closed]', ' {paths-ignore: ["**"]}',
                            '\n    branches: [release]'):
                with self.subTest(options=options):
                    workflow.write_text(
                        original.replace('  pull_request:\n', f'  pull_request:{options}\n', 1),
                        encoding='utf-8',
                    )
                    self.assertEqual(inspect_project(target), [
                        'Unity playmode smoke must have pull_request trigger',
                    ])

    def test_preflight_rejects_a_trigger_mapping_without_yaml_separator(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for event_key in ('on', "'on'", '"on"'):
                with self.subTest(event_key=event_key, separated=True):
                    workflow.write_text(
                        original.replace('on:\n', f'{event_key}: # trigger mapping\n', 1),
                        encoding='utf-8',
                    )
                    self.assertEqual(inspect_project(target), [])
                with self.subTest(event_key=event_key):
                    workflow.write_text(
                        original.replace('on:\n', f'{event_key}:# missing separation\n', 1),
                        encoding='utf-8',
                    )
                    self.assertEqual(inspect_project(target), [
                        'Unity playmode smoke must have pull_request trigger',
                    ])

    def test_preflight_rejects_inconsistent_workflow_event_indentation(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for events in (
                '    pull_request:\n  workflow_dispatch:\n',
                '  workflow_dispatch:\n  pull_request:\n push:\n',
            ):
                with self.subTest(events=events):
                    workflow.write_text(original.replace(
                        '  workflow_dispatch:\n  pull_request:\n', events, 1,
                    ), encoding='utf-8')
                    self.assertEqual(inspect_project(target), [
                        'Unity playmode smoke must have pull_request trigger',
                    ])

    def test_preflight_rejects_tabs_in_workflow_event_indentation(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for event in ('\tpush:\n', '  \tpush:\n'):
                with self.subTest(event=event):
                    workflow.write_text(original.replace(
                        '  pull_request:\n', '  pull_request:\n' + event, 1,
                    ), encoding='utf-8')
                    self.assertEqual(inspect_project(target), [
                        'Unity playmode smoke must have pull_request trigger',
                    ])

    def test_preflight_rejects_non_mapping_workflow_event_entries(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for entry in ('  - push\n', '  workflow_dispatch\n'):
                with self.subTest(entry=entry):
                    workflow.write_text(original.replace('  workflow_dispatch:\n', entry, 1),
                                        encoding='utf-8')
                    self.assertIn('Unity playmode smoke must have pull_request trigger',
                                  inspect_project(target))

    def test_preflight_accepts_unfiltered_playmode_pull_request_event(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            workflow = target / '.github/workflows/unity-playmode-smoke.yml'
            original = workflow.read_text(encoding='utf-8')
            for event in (
                '  pull_request: # Checked by the base classifier\n    # Details\n',
                '  "pull_request": {} # Empty event options\n',
            ):
                with self.subTest(event=event):
                    text = original.replace('  workflow_dispatch:\n  pull_request:\n',
                                            event + '  workflow_dispatch:\n'
                                            '    inputs:\n      example:\n        type: string\n', 1)
                    workflow.write_text(text, encoding='utf-8')
                    self.assertEqual(inspect_project(target), [])

    def test_rejects_a_skip_decided_by_the_pull_requests_own_classifier(self):
        # Owner decision 2026-12-17 (option A): a pull request must not be able to rewrite the rule that skips its Unity run.
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            wf.write_text(wf.read_text(encoding='utf-8').replace('git show "$BASE_SHA:scripts/ci/unity_relevant.py"',
                                                                 'cat scripts/ci/unity_relevant.py'), encoding='utf-8')
            self.assertTrue(any('base branch classifier' in error for error in inspect_project(target)))

    def test_rejects_a_failed_classification_that_would_skip_the_unity_run(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            wf.write_text(wf.read_text(encoding='utf-8').replace("needs.changes.result != 'success' || ", ''), encoding='utf-8')
            self.assertTrue(any('fail closed' in error for error in inspect_project(target)))

    def test_rejects_a_superseded_run_that_cancels_after_the_licence_is_active(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            text = wf.read_text(encoding='utf-8')
            start = text.index('      - name: Stop a run that a newer push replaced')
            end = text.index('      - uses: actions/checkout@v4', start)
            block = text[start:end]
            moved = text[:start] + text[end:]
            at = moved.index('      - name: Validate PlayMode attempt 1')
            wf.write_text(moved[:at] + block + moved[at:], encoding='utf-8')
            self.assertTrue(any('before the licence' in error for error in inspect_project(target)))

    def test_rejects_a_superseded_check_that_trusts_one_unvalidated_answer(self):
        # Review of #478: the head lookup retries a bounded number of times and accepts only a full commit SHA.
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            wf = target / '.github/workflows/unity-playmode-smoke.yml'
            wf.write_text(wf.read_text(encoding='utf-8').replace('^[0-9a-f]{40}$', '.+'), encoding='utf-8')
            self.assertTrue(any('validated head' in error for error in inspect_project(target)))

    def test_rejects_release_pipeline_missing_guard(self):
        with tempfile.TemporaryDirectory() as folder:
            target = Path(folder)
            self._copy_contract_files(target)
            path = target / '.github/workflows/unity-android-build.yml'
            content = path.read_text(encoding='utf-8')
            path.write_text(content.replace('Fail closed if Unity credentials are missing', 'No validation'), encoding='utf-8')
            self.assertTrue(any('credential guard' in error for error in inspect_project(target)))

    @staticmethod
    def _copy_contract_files(target):
        from scripts.ci.unity_contract import REQUIRED_FILES
        for relative in REQUIRED_FILES:
            dst = target / relative
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(ROOT / relative, dst)


class ApkReceiptUnitTests(unittest.TestCase):
    def test_cli_reports_invalid_apk_without_emitting_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'invalid.apk'
            apk.write_bytes(b'not a ZIP' * 128)
            receipt = root / 'receipt.json'

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertEqual(result.stderr,
                             'APK RECEIPT ERROR: APK does not have a valid ZIP container\n')
            self.assertFalse(receipt.exists())

    def test_cli_reports_invalid_deflate_stream_without_emitting_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'invalid.apk'
            receipt = root / 'receipt.json'
            entry = 'classes.dex'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr(entry, b'fixture', compress_type=zipfile.ZIP_DEFLATED)
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                # The local header is 30 bytes, followed by the name and no extra fields.
                payload_offset = archive.getinfo(entry).header_offset + 30 + len(entry)

            with apk.open('r+b') as stream:
                stream.seek(payload_offset)
                stream.write(b'\x07')  # Final DEFLATE block with reserved block type.

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertEqual(result.stderr,
                             'APK RECEIPT ERROR: APK contains invalid DEFLATE data\n')
            self.assertFalse(receipt.exists())

    def test_apk_receipt_requires_android_supported_zip_compression(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'build.apk'
            receipt = root / 'receipt.json'
            required = ('AndroidManifest.xml', 'classes.dex',
                        'lib/arm64-v8a/libil2cpp.so', 'lib/arm64-v8a/libunity.so')
            for method in (zipfile.ZIP_BZIP2, zipfile.ZIP_LZMA,
                           zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED):
                with self.subTest(method=method):
                    receipt.unlink(missing_ok=True)
                    with zipfile.ZipFile(apk, 'w') as archive:
                        for entry in required:
                            archive.writestr(entry, b'fixture')
                        archive.writestr('padding.bin', bytes(1024))
                        archive.writestr('assets/content.bin', b'payload', compress_type=method)
                    args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123')
                    if method in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED):
                        create_apk_receipt(*args)
                        self.assertTrue(receipt.is_file())
                    else:
                        with self.assertRaisesRegex(ValueError, 'APK ZIP compression method .*assets/content'):
                            create_apk_receipt(*args)
                        self.assertFalse(receipt.exists())

    def test_cli_reports_invalid_lzma_stream_without_emitting_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'invalid.apk'
            receipt = root / 'receipt.json'
            entry = 'classes.dex'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr(entry, b'fixture', compress_type=zipfile.ZIP_LZMA)
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                payload_offset = archive.getinfo(entry).header_offset + 30 + len(entry)

            with apk.open('r+b') as stream:
                # Four ZIP LZMA header bytes precede the LZMA properties.
                stream.seek(payload_offset + 4)
                stream.write(b'\xff')  # Invalid encoded LZMA properties.

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertEqual(result.stderr,
                             'APK RECEIPT ERROR: APK contains invalid LZMA data\n')
            self.assertFalse(receipt.exists())

    def test_cli_identifies_the_entry_when_apk_payload_cannot_be_read(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'invalid.apk'
            receipt = root / 'receipt.json'
            entry = 'assets/content.bin'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                archive.writestr(entry, b'fixture', compress_type=zipfile.ZIP_BZIP2)
                payload_offset = archive.getinfo(entry).header_offset + 30 + len(entry)

            with apk.open('r+b') as stream:
                stream.seek(payload_offset)
                stream.write(b'\0')  # Damage the BZIP2 stream signature.

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertIn(f'APK RECEIPT ERROR: Cannot read APK ZIP entry: {entry}', result.stderr)
            self.assertNotIn('Traceback', result.stderr)
            self.assertFalse(receipt.exists())

    def test_cli_reports_unsupported_zip_compression_without_emitting_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'unsupported.apk'
            receipt = root / 'receipt.json'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))

            # Set the compression method of the first entry in both ZIP headers
            # to 97 (WavPack), which Python's zipfile reader does not support.
            data = bytearray(apk.read_bytes())
            for offset in (8, data.index(b'PK\x01\x02') + 10):
                data[offset:offset + 2] = (97).to_bytes(2, 'little')
            apk.write_bytes(data)

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertEqual(result.stderr,
                             'APK RECEIPT ERROR: APK contains an unsupported ZIP compression method\n')
            self.assertFalse(receipt.exists())

    def test_cli_reports_encrypted_zip_entry_without_emitting_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'encrypted.apk'
            receipt = root / 'receipt.json'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                local_offset = archive.getinfo('padding.bin').header_offset
                central_offset = archive.start_dir

            # Flag the final entry as encrypted in both ZIP headers.
            data = bytearray(apk.read_bytes())
            data[local_offset + 6] |= 1
            entry_header = data.rindex(b'PK\x01\x02', central_offset)
            data[entry_header + 8] |= 1
            apk.write_bytes(data)

            result = subprocess.run(
                [sys.executable, 'scripts/ci/unity_contract.py', 'apk-receipt',
                 '--apk', str(apk), '--receipt', str(receipt),
                 '--source-sha', 'a' * 40, '--run-id', '123'],
                cwd=ROOT, capture_output=True, text=True, timeout=10,
            )

            self.assertEqual(result.returncode, 1)
            self.assertEqual(result.stdout, '')
            self.assertEqual(result.stderr,
                             'APK RECEIPT ERROR: APK contains an encrypted ZIP entry\n')
            self.assertFalse(receipt.exists())

    def test_rejects_zip_entry_marked_encrypted_only_in_local_header(self):
        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                offset = archive.getinfo('classes.dex').header_offset

            args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123456')
            create_apk_receipt(*args)
            self.assertTrue(receipt.is_file())
            receipt.unlink()
            with apk.open('r+b') as stream:
                stream.seek(offset + 6)
                flag = stream.read(1)[0]
                stream.seek(offset + 6)
                stream.write(bytes([flag | 1]))

            with self.assertRaisesRegex(ValueError, 'APK contains an encrypted ZIP entry'):
                create_apk_receipt(*args)
            self.assertFalse(receipt.exists())

    def test_rejects_zip_entry_marked_as_compressed_patch_data(self):
        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                local_flags = archive.getinfo('AndroidManifest.xml').header_offset + 6
                central_flags = archive.start_dir + 8

            args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123456')
            create_apk_receipt(*args)
            receipt.unlink()
            original = apk.read_bytes()
            for offsets in ((local_flags,), (central_flags,), (local_flags, central_flags)):
                with self.subTest(offsets=offsets):
                    data = bytearray(original)
                    for offset in offsets:
                        data[offset] |= 1 << 5  # Compressed patch data.
                    apk.write_bytes(data)

                    with self.assertRaisesRegex(ValueError, 'compressed patch data: AndroidManifest.xml'):
                        create_apk_receipt(*args)
                    self.assertFalse(receipt.exists())
                    receipt.unlink(missing_ok=True)

    def test_receipt_checks_local_zip_crc_and_preserves_streamed_entries(self):
        class NonSeekableBuffer(io.BytesIO):
            def seek(self, *args):
                raise io.UnsupportedOperation('stream is not seekable')

        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            for streamed in (False, True):
                buffer = NonSeekableBuffer() if streamed else io.BytesIO()
                with zipfile.ZipFile(buffer, 'w') as archive:
                    archive.writestr('AndroidManifest.xml', b'fixture')
                    archive.writestr('classes.dex', b'fixture')
                    archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                    archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                    archive.writestr('padding.bin', bytes(1024))
                    offset = archive.getinfo('classes.dex').header_offset
                original = buffer.getvalue()
                args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123456')

                with self.subTest(streamed=streamed, mutation='none'):
                    apk.write_bytes(original)
                    create_apk_receipt(*args)
                    self.assertTrue(receipt.is_file())
                    receipt.unlink()

                with self.subTest(streamed=streamed, mutation='descriptor flag'):
                    altered = bytearray(original)
                    altered[offset + 6] ^= 0x08
                    apk.write_bytes(altered)
                    with self.assertRaisesRegex(ValueError, 'descriptor flag mismatch: classes.dex'):
                        create_apk_receipt(*args)
                    self.assertFalse(receipt.exists())

                if not streamed:
                    # Change only the local CRC; the central CRC still matches the payload.
                    with self.subTest(streamed=streamed, mutation='local CRC'):
                        altered = bytearray(original)
                        altered[offset + 14] ^= 0x01
                        apk.write_bytes(altered)
                        with self.assertRaisesRegex(ValueError, 'CRC mismatch: classes.dex'):
                            create_apk_receipt(*args)
                        self.assertFalse(receipt.exists())

    def test_receipt_validates_streamed_zip_data_descriptors(self):
        class NonSeekableBuffer(io.BytesIO):
            def seek(self, *args):
                raise io.UnsupportedOperation('stream is not seekable')

        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123456')
            name = 'classes.dex'
            for zip64 in (False, True):
                buffer = NonSeekableBuffer()
                with zipfile.ZipFile(buffer, 'w', zipfile.ZIP_DEFLATED) as archive:
                    archive.writestr('AndroidManifest.xml', b'fixture')
                    archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                    archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                    archive.writestr('padding.bin', bytes(range(256)) * 8, zipfile.ZIP_STORED)
                    with archive.open(name, 'w', force_zip64=zip64) as payload:
                        payload.write(b'dex fixture data')
                    entry = archive.getinfo(name)
                original = buffer.getvalue()
                with zipfile.ZipFile(io.BytesIO(original)) as archive:
                    directory = archive.start_dir
                size_width = 8 if zip64 else 4
                descriptor = directory - (8 + 2 * size_width)
                self.assertEqual(original[descriptor:descriptor + 4], b'PK\x07\x08')
                self.assertGreater(descriptor, entry.header_offset)

                # This is the final entry: omitting the signature only moves the
                # central directory, whose offset is stored in the end record.
                unsigned = bytearray(original[:descriptor] + original[descriptor + 4:])
                unsigned[-6:-2] = (directory - 4).to_bytes(4, 'little')
                for signed, valid in ((True, original), (False, unsigned)):
                    with self.subTest(zip64=zip64, signed=signed, field='valid'):
                        apk.write_bytes(valid)
                        create_apk_receipt(*args)
                        self.assertTrue(receipt.is_file())
                        receipt.unlink()

                    crc = descriptor + (4 if signed else 0)
                    for field in (crc, crc + 4, crc + 4 + size_width):
                        with self.subTest(zip64=zip64, signed=signed, field=field):
                            altered = bytearray(valid)
                            altered[field] ^= 1
                            apk.write_bytes(altered)
                            with self.assertRaisesRegex(ValueError, 'data descriptor mismatch: classes.dex'):
                                create_apk_receipt(*args)
                            self.assertFalse(receipt.exists())

                with self.subTest(zip64=zip64, field='missing descriptor'):
                    missing = bytearray(original[:descriptor] + original[directory:])
                    missing[-6:-2] = descriptor.to_bytes(4, 'little')
                    apk.write_bytes(missing)
                    with self.assertRaisesRegex(ValueError, 'data descriptor mismatch: classes.dex'):
                        create_apk_receipt(*args)
                    self.assertFalse(receipt.exists())

    def test_receipt_rejects_local_zip_sizes_that_disagree_with_directory(self):
        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            with zipfile.ZipFile(apk, 'w', zipfile.ZIP_DEFLATED) as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('classes.dex', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(range(256)) * 8, zipfile.ZIP_STORED)
                with archive.open('zip64.bin', 'w', force_zip64=True) as payload:
                    payload.write(b'ZIP64 extra field holds the real sizes')
                offset = archive.getinfo('classes.dex').header_offset
                zip64_offset = archive.getinfo('zip64.bin').header_offset
                zip64_extra = zip64_offset + 30 + len('zip64.bin')

            args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123456')
            original = apk.read_bytes()
            create_apk_receipt(*args)
            self.assertTrue(receipt.is_file())
            receipt.unlink()

            for name, field_offset in (
                ('classes.dex', offset + 18), ('classes.dex', offset + 22),
                ('zip64.bin', zip64_extra + 4), ('zip64.bin', zip64_extra + 12),
            ):
                with self.subTest(name=name, field_offset=field_offset):
                    altered = bytearray(original)
                    altered[field_offset] ^= 0x01
                    apk.write_bytes(altered)
                    with self.assertRaisesRegex(ValueError, f'local size mismatch: {name}'):
                        create_apk_receipt(*args)
                    self.assertFalse(receipt.exists())

    def test_receipt_rejects_different_sizes_for_stored_zip_entry(self):
        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            report = Path(folder) / 'receipt.json'
            with zipfile.ZipFile(apk, 'w', zipfile.ZIP_STORED) as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                archive.writestr('classes.dex', b'fixture' + bytes(1))
                offset = archive.getinfo('classes.dex').header_offset

            args = (apk, report, 'a' * 40, '6000.7.1f1', '123456')
            create_apk_receipt(*args)
            report.unlink()
            data = bytearray(apk.read_bytes())
            with zipfile.ZipFile(apk) as archive:
                central_header = data.rindex(b'PK\x01\x02', archive.start_dir)
            # Both headers describe only the first seven bytes as uncompressed.
            crc = zipfile.crc32(b'fixture').to_bytes(4, 'little')
            size = len(b'fixture').to_bytes(4, 'little')
            data[offset + 14:offset + 18] = crc
            data[offset + 22:offset + 26] = size
            data[central_header + 16:central_header + 20] = crc
            data[central_header + 24:central_header + 28] = size
            apk.write_bytes(data)

            with self.assertRaisesRegex(ValueError, r'APK ZIP stored size mismatch: classes\.dex'):
                create_apk_receipt(*args)
            self.assertFalse(report.exists())

    def test_receipt_requires_a_complete_deflate_stream(self):
        with tempfile.TemporaryDirectory() as folder:
            apk = Path(folder) / 'game.apk'
            receipt = Path(folder) / 'receipt.json'
            name = 'classes.dex'
            # Exercise both multiple compressed reads and bounded inflate output.
            dex = random.Random(0).randbytes(128 * 1024) + b'dex fixture data' * (256 * 1024)
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                archive.writestr(name, dex, compress_type=zipfile.ZIP_DEFLATED)
                local = archive.getinfo(name).header_offset
            original = apk.read_bytes()
            with zipfile.ZipFile(apk) as archive:
                directory = archive.start_dir
            data_start = local + 30 + len(name)

            compressor = zlib.compressobj(wbits=-zlib.MAX_WBITS)
            partial = compressor.compress(dex) + compressor.flush(zlib.Z_SYNC_FLUSH)
            complete = partial + compressor.flush(zlib.Z_FINISH)
            args = (apk, receipt, 'a' * 40, '6000.7.1f1', '123')
            for stream, valid in ((complete, True), (partial, False), (complete + b'extra', False)):
                with self.subTest(compressed_size=len(stream)):
                    data = bytearray(original[:data_start] + stream + original[directory:])
                    new_directory = data_start + len(stream)
                    central = data.rindex(b'PK\x01\x02', new_directory)
                    data[local + 18:local + 22] = len(stream).to_bytes(4, 'little')
                    data[central + 20:central + 24] = len(stream).to_bytes(4, 'little')
                    data[-6:-2] = new_directory.to_bytes(4, 'little')
                    apk.write_bytes(data)

                    if valid:
                        create_apk_receipt(*args)
                        self.assertTrue(receipt.is_file())
                        receipt.unlink()
                    else:
                        with self.assertRaisesRegex(ValueError, 'invalid DEFLATE stream: classes.dex'):
                            create_apk_receipt(*args)
                        self.assertFalse(receipt.exists())

    def test_rejects_zip_entry_shorter_than_its_declared_size(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            apk = root / 'short.apk'
            receipt = root / 'receipt.json'
            entry = 'classes.dex'
            with zipfile.ZipFile(apk, 'w') as archive:
                archive.writestr('AndroidManifest.xml', b'fixture')
                archive.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                archive.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                archive.writestr('padding.bin', bytes(1024))
                archive.writestr(entry, b'fixture', compress_type=zipfile.ZIP_DEFLATED)

            with zipfile.ZipFile(apk) as archive:
                local_header = archive.getinfo(entry).header_offset
                central_start = archive.start_dir
            data = bytearray(apk.read_bytes())
            central_header = data.rindex(b'PK\x01\x02', central_start)
            # Advertise a longer payload in both headers; leave the valid CRC unchanged.
            size = (8).to_bytes(4, 'little')
            data[local_header + 22:local_header + 26] = size
            data[central_header + 24:central_header + 28] = size
            apk.write_bytes(data)

            with self.assertRaisesRegex(ValueError, 'APK ZIP entry size mismatch: classes.dex'):
                create_apk_receipt(apk, receipt, 'a' * 40, '6000.7.1f1', '123')
            self.assertFalse(receipt.exists())

    def test_rejects_non_apk_file(self):
        with tempfile.TemporaryDirectory() as folder:
            fake = Path(folder) / 'ARE-Ashen-Crypt.apk'
            fake.write_bytes(b'not an apk')
            with self.assertRaises(ValueError):
                inspect_apk(fake)

    def test_rejects_zip_missing_arm64_unity_runtime(self):
        with tempfile.TemporaryDirectory() as folder:
            invalid = Path(folder) / 'ARE-Ashen-Crypt.apk'
            with zipfile.ZipFile(invalid, 'w', zipfile.ZIP_STORED) as apk:
                apk.writestr('AndroidManifest.xml', b'fixture')
                apk.writestr('classes.dex', b'fixture')
                apk.writestr('padding.bin', b'0' * 1024 * 1024)
            with self.assertRaisesRegex(ValueError, 'arm64'):
                inspect_apk(invalid)

    def test_missing_manifest_is_rejected_before_reading_zip_payloads(self):
        with tempfile.TemporaryDirectory() as folder:
            invalid = Path(folder) / 'ARE-Ashen-Crypt.apk'
            with zipfile.ZipFile(invalid, 'w', zipfile.ZIP_DEFLATED) as apk:
                apk.writestr('classes.dex', b'fixture')
                apk.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                apk.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                apk.writestr('assets/content.bin', bytes(range(256)) * 4096)

            with patch.object(zipfile.ZipFile, 'open', side_effect=AssertionError('ZIP payload read')):
                with self.assertRaisesRegex(ValueError, 'Android manifest'):
                    inspect_apk(invalid)

    def test_complete_apk_with_corrupt_payload_is_rejected(self):
        with tempfile.TemporaryDirectory() as folder:
            invalid = Path(folder) / 'ARE-Ashen-Crypt.apk'
            with zipfile.ZipFile(invalid, 'w', zipfile.ZIP_STORED) as apk:
                apk.writestr('AndroidManifest.xml', b'fixture')
                apk.writestr('classes.dex', b'fixture')
                apk.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                apk.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                apk.writestr('assets/content.bin', b'original payload' * 128)

            invalid.write_bytes(invalid.read_bytes().replace(b'original payload', b'modified payload', 1))
            with self.assertRaisesRegex(ValueError, 'corrupt ZIP entry: assets/content.bin'):
                inspect_apk(invalid)

    def test_rejects_unbound_source_revision(self):
        with self.assertRaises(ValueError):
            create_apk_receipt(Path('missing.apk'), Path('receipt.json'), 'HEAD', '2022.3.62f1', '123')

    def test_rejects_invalid_github_run_id_before_inspecting_apk(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            report = root / 'receipt.json'
            for run_id in ('', '0', '01', '-1', '123\n', '١', '²'):
                with self.subTest(run_id=run_id):
                    with self.assertRaisesRegex(ValueError, 'GitHub Actions run ID'):
                        create_apk_receipt(root / 'missing.apk', report, 'a' * 40, '6000.7.1f1', run_id)
                    self.assertFalse(report.exists())

    def test_rejects_empty_required_apk_entries_without_writing_receipt(self):
        required_entries = {
            'AndroidManifest.xml': 'manifest',
            'classes.dex': 'DEX',
            'lib/arm64-v8a/libil2cpp.so': 'arm64',
            'lib/arm64-v8a/libunity.so': 'arm64',
        }
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            report = root / 'receipt.json'
            for empty_entry, diagnostic in required_entries.items():
                with self.subTest(empty_entry=empty_entry):
                    with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                        for entry in required_entries:
                            fake.writestr(entry, b'' if entry == empty_entry else b'fixture')
                        fake.writestr('padding.bin', b'0' * 1024)
                    with self.assertRaisesRegex(ValueError, diagnostic):
                        create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
                    self.assertFalse(report.exists())

    def test_multidex_receipt_requires_nonempty_primary_dex(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'game.apk'
            report = root / 'receipt.json'
            for primary in (None, b'', b'primary'):
                with self.subTest(primary=primary):
                    with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as apk:
                        apk.writestr('AndroidManifest.xml', b'fixture')
                        apk.writestr('classes2.dex', b'secondary')
                        if primary is not None:
                            apk.writestr('classes.dex', primary)
                        apk.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                        apk.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                        apk.writestr('padding.bin', b'0' * 1024)
                    args = (fixture, report, 'a' * 40, '6000.7.1f1', '123456')
                    if not primary:
                        report.unlink(missing_ok=True)
                        with self.assertRaisesRegex(ValueError, r'primary DEX.*classes[.]dex'):
                            create_apk_receipt(*args)
                        self.assertFalse(report.exists())
                    else:
                        receipt = create_apk_receipt(*args)
                        self.assertEqual(hashlib.sha256(fixture.read_bytes()).hexdigest(), receipt['apk_sha256'])
                        self.assertEqual(receipt, json.loads(report.read_text(encoding='utf-8')))

    def test_writes_digest_for_explicit_test_fixture_only(self):
        # Synthetic zip fixture exercises validator, NEVER evidence of a real Unity build.
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'test-fixture-not-runtime')
                fake.writestr('classes.dex', b'test-fixture-not-runtime')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'test-fixture-not-runtime')
                fake.writestr('lib/arm64-v8a/libunity.so', b'test-fixture-not-runtime')
                fake.writestr('padding.bin', b'0' * 1024 * 1024)
            report = root / 'receipt.json'
            info = create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
            self.assertEqual(64, len(info['apk_sha256']))
            self.assertEqual('a' * 40, info['source_commit_sha'])
            self.assertEqual('123456', info['github_actions_run_id'])
            self.assertEqual('not-verified', info['signature_status'])
            self.assertTrue(report.is_file())

    def test_rejects_apk_replaced_after_zip_validation(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            replacement = root / 'replacement.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'fixture')
                fake.writestr('classes.dex', b'fixture')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                fake.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                fake.writestr('padding.bin', b'0' * 1024)
            replacement.write_bytes(b'not a ZIP' * 1024)
            exit_archive = zipfile.ZipFile.__exit__

            def replace_after_validation(archive, *exc):
                result = exit_archive(archive, *exc)
                replacement.replace(fixture)
                return result

            with patch.object(zipfile.ZipFile, '__exit__', replace_after_validation):
                with self.assertRaisesRegex(ValueError, 'APK changed during inspection'):
                    create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
            self.assertFalse(report.exists())

    def test_large_apk_receipt_does_not_buffer_the_entire_artifact(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'fixture')
                fake.writestr('classes.dex', b'fixture')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                fake.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                fake.writestr('padding.bin', b'0' * (12 * 1024 * 1024))
            expected_digest = hashlib.sha256(fixture.read_bytes()).hexdigest()
            tracemalloc.start()
            try:
                info = create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
                _, peak = tracemalloc.get_traced_memory()
            finally:
                tracemalloc.stop()
            self.assertEqual(expected_digest, info['apk_sha256'])
            self.assertEqual(fixture.stat().st_size, info['apk_size_bytes'])
            self.assertLess(peak, 6 * 1024 * 1024)

    def test_rejects_receipt_path_that_points_to_input_apk(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'fixture')
                fake.writestr('classes.dex', b'fixture')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                fake.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                fake.writestr('padding.bin', b'0' * 1024)
            original = fixture.read_bytes()
            symlink = root / 'symbolic-receipt.json'
            symlink.symlink_to(fixture)
            hardlink = root / 'hardlink-receipt.json'
            os.link(fixture, hardlink)
            for target in (fixture, symlink, hardlink):
                with self.subTest(target=target.name):
                    fixture.write_bytes(original)
                    try:
                        create_apk_receipt(fixture, target, 'a' * 40, '6000.7.1f1', '123456')
                    except ValueError as error:
                        self.assertIn('receipt path points to the input APK', str(error))
                    else:
                        self.fail(f'receipt was accepted; APK overwritten: {fixture.read_bytes() != original}')
                    self.assertEqual(original, fixture.read_bytes())

    def test_apk_receipt_is_published_without_following_a_late_symlink(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'game.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'fixture')
                fake.writestr('classes.dex', b'fixture')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                fake.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                fake.writestr('padding.bin', b'0' * 1024)
            original = fixture.read_bytes()

            def inspect_then_link(path):
                result = inspect_apk(path)
                report.symlink_to(fixture)
                return result

            with patch('scripts.ci.unity_contract.inspect_apk', side_effect=inspect_then_link):
                receipt = create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')

            self.assertTrue(fixture.read_bytes() == original, 'receipt overwrote the APK')
            self.assertFalse(report.is_symlink())
            self.assertEqual(receipt, json.loads(report.read_text(encoding='utf-8')))
            self.assertEqual(hashlib.sha256(original).hexdigest(), receipt['apk_sha256'])

    def test_rejects_nul_in_zip_entry_name_without_writing_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'invalid.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w') as apk:
                apk.writestr('AndroidManifest.xml', b'fixture')
                apk.writestr('classes.dex-hidden', b'fixture')
                apk.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                apk.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                apk.writestr('padding.bin', b'0' * 1024)
            # Keep ZIP header lengths intact; zipfile's writer normalizes NULs.
            fixture.write_bytes(fixture.read_bytes().replace(b'classes.dex-hidden', b'classes.dex\x00hidden'))

            with self.assertRaisesRegex(ValueError, 'APK ZIP entry name contains a NUL byte'):
                create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
            self.assertFalse(report.exists())

    def test_rejects_apk_with_conflicting_zip_compression_methods(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'game.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_DEFLATED) as apk:
                apk.writestr('AndroidManifest.xml', b'fixture')
                apk.writestr('classes.dex', b'fixture')
                apk.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                apk.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                apk.writestr('padding.bin', b'0' * 1024, compress_type=zipfile.ZIP_STORED)
                offset = apk.getinfo('classes.dex').header_offset

            args = (fixture, report, 'a' * 40, '6000.7.1f1', '123456')
            create_apk_receipt(*args)
            report.unlink()
            # The central directory and deflated payload remain unchanged.
            with fixture.open('r+b') as apk:
                apk.seek(offset + 8)  # Local file header compression method.
                apk.write(zipfile.ZIP_STORED.to_bytes(2, 'little'))

            with self.assertRaisesRegex(ValueError, r'ZIP compression method mismatch: classes\.dex'):
                create_apk_receipt(*args)
            self.assertFalse(report.exists())

    def test_rejects_duplicate_apk_entries_without_writing_receipt(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            fixture = root / 'ARE-Ashen-Crypt.apk'
            report = root / 'receipt.json'
            with zipfile.ZipFile(fixture, 'w', zipfile.ZIP_STORED) as fake:
                fake.writestr('AndroidManifest.xml', b'first')
                with self.assertWarnsRegex(UserWarning, 'Duplicate name'):
                    fake.writestr('AndroidManifest.xml', b'second')
                fake.writestr('classes.dex', b'fixture')
                fake.writestr('lib/arm64-v8a/libil2cpp.so', b'fixture')
                fake.writestr('lib/arm64-v8a/libunity.so', b'fixture')
                fake.writestr('padding.bin', b'0' * 1024)
            with self.assertRaisesRegex(ValueError, 'duplicate ZIP entry: AndroidManifest.xml'):
                create_apk_receipt(fixture, report, 'a' * 40, '6000.7.1f1', '123456')
            self.assertFalse(report.exists())


if __name__ == '__main__':
    unittest.main()
