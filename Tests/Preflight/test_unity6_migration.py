"""Unity 6 upgrade contract (static gate; not a substitute for Editor execution)."""
import json
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
TARGET = '6000.6.8f1'


class Unity6MigrationContract(unittest.TestCase):
    """Keep the project version, CI and official MCP package in sync."""

    def test_pinned_editor_matches_unity_six(self):
        version = (ROOT / 'ProjectSettings/ProjectVersion.txt').read_text()
        self.assertIn('m_EditorVersion: ' + TARGET + '\n', version)

    def test_ci_jobs_use_same_unity_six_editor(self):
        for name in ('unity-playmode-smoke.yml', 'unity-android-build.yml'):
            with self.subTest(workflow=name):
                workflow = (ROOT / '.github/workflows' / name).read_text()
                self.assertIn("unityVersion: '" + TARGET + "'", workflow)

    def test_preflight_contract_uses_unity_six(self):
        from scripts.ci import unity_contract
        self.assertEqual(TARGET, unity_contract.VERSION)

    def test_manifest_and_lock_pin_same_direct_package_versions(self):
        manifest = json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies']
        locked = json.loads((ROOT / 'Packages/packages-lock.json').read_text())['dependencies']
        for name, version in manifest.items():
            with self.subTest(package=name):
                self.assertEqual(version, locked[name]['version'])

    def test_official_pipeline_package_declared(self):
        data = json.loads((ROOT / 'Packages/manifest.json').read_text())
        version = data['dependencies'].get('com.unity.pipeline')
        self.assertIsNotNone(version, 'Unity CLI Pipeline package required for MCP')
        # Owner 2026-12-16: update every package that can be updated; 1.1.0 is the current stable release.
        self.assertEqual('1.1.0', version, 'Unity Pipeline must be pinned to the stable release')

    def test_logcat_installer_and_route_follow_the_manifest(self):
        # Review #421: the editor menu must not install, or demand, a Logcat older than the manifest pin.
        logcat = 'com.unity.mobile.android-logcat'
        version = json.loads((ROOT / 'Packages/manifest.json').read_text())['dependencies'][logcat]
        installer = (ROOT / 'Assets/Editor/OfficialUnityPackageTools.cs').read_text()
        self.assertIn('Client.Add(Logcat + "@' + version + '")', installer)
        self.assertIn('package.version != "' + version + '"', installer)
        route = (ROOT / 'Tools/Director/official_unity.py').read_text()
        self.assertIn('id="' + logcat + '", version="' + version + '"', route)


if __name__ == '__main__':
    unittest.main()
