"""Verify the provisioned private Mansion entrance against its revision-bound Unity material outputs."""
import hashlib
from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[2]
REGION = Path("Assets/PrivateArt/Ressourcenland")
ENTRANCE_GUID = b"f9e7c04a8225d10cd82f63158914385c"
# Version 10 was recorded before the Unity 6000.7.1f1 / URP 17.7 migration.
# Each provisioned material must match the new file AND recover the original
# fingerprint by reverting only its one URP AssetVersion field in memory.
PRE_UPGRADE_MATERIALS = {
    "Materialien/MI_Bricks_External_Wall.mat": "5e9ef27f2c3a2d7508a9d5d1aee6c8134bf39ae638098277a697ed3815a17a16",
    "Materialien/MI_Bricks_External_BaseWall.mat": "4c767ecb32e3a2464d3af8e2edb8228f35f52157320edc768b8729562b2b44e1",
}
OUTPUTS = {
    "Materialien/MI_Bricks_External_Wall.mat": "96eff0d6a1ef0f37f03d5db055f5f468072d45273bcacf9dfc6604c37a98161f",
    "Materialien/MI_Bricks_External_BaseWall.mat": "d4973d3c316734d3251f1d060f13ad4be58a3834e7f5e4f73d35fdfb8f44335f",
    "Texturen/T_Bricks01_N.png": "05a4b3a826912ab6945c384cc8b43cddf480caa8a06920f5828c2b25324e22f1",
    "Texturen/T_Bricks01_N.png.meta": "e0a245e96a4f21a7e976a53dae7e6315bda82283a6429d2891faad007a0aca51",
}


def provisioned(region):
    scene = region / "Ressourcenland_Wildwood.unity"
    return ((region / "Mansion").exists() or (region / "Mansion.meta").exists() or
            (scene.is_file() and ENTRANCE_GUID in scene.read_bytes()))


def verify_material_upgrade(relative, data):
    marker = (b"  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::"
              b"UnityEditor.Rendering.Universal.AssetVersion\n  version: ")
    current = marker + b"11\n"
    if data.count(current) != 1:
        raise AssertionError(f"Missing unique URP AssetVersion 11 in {relative}")
    original = data.replace(current, marker + b"10\n", 1)
    if hashlib.sha256(original).hexdigest() != PRE_UPGRADE_MATERIALS[relative]:
        raise AssertionError(f"Material changed beyond its URP version: {relative}")


def verify_outputs(mansion):
    verified = {}
    for relative, expected in OUTPUTS.items():
        path = mansion / relative
        if not path.is_file():
            raise AssertionError(f"Missing licensed Mansion entrance file: {relative}")
        digest = hashlib.sha256()
        material = bytearray() if relative in PRE_UPGRADE_MATERIALS else None
        with path.open("rb") as stream:
            for chunk in iter(lambda: stream.read(1024 * 1024), b""):
                digest.update(chunk)
                if material is not None:
                    material.extend(chunk)
        actual = digest.hexdigest()
        if actual != expected:
            raise AssertionError(f"Mansion entrance {relative}: expected {expected}, found {actual}")
        if material is not None:
            verify_material_upgrade(relative, material)
        verified[relative] = actual
    return verified


class TestMansionBrickSources(unittest.TestCase):
    def test_every_upgraded_brick_material_keeps_its_previous_fingerprint(self):
        self.assertEqual(set(PRE_UPGRADE_MATERIALS), {p for p in OUTPUTS if p.endswith(".mat")})
        self.assertEqual(len(PRE_UPGRADE_MATERIALS), 2)
        for name, old in PRE_UPGRADE_MATERIALS.items():
            self.assertNotEqual(OUTPUTS[name], old)

    def test_provisioned_entrance_has_verified_brick_materials_and_normal_import(self):
        region = ROOT / REGION
        if not provisioned(region):
            self.skipTest("The licensed Mansion entrance is not provisioned in this checkout.")
        for path, digest in verify_outputs(region / "Mansion").items():
            print(f"Mansion private output {REGION}/Mansion/{path} SHA-256 {digest}")


if __name__ == "__main__":
    unittest.main()
