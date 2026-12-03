"""Verify the provisioned private Mansion entrance against its revision-bound Unity material outputs."""
import hashlib
from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[2]
REGION = Path("Assets/PrivateArt/Ressourcenland")
ENTRANCE_GUID = b"f9e7c04a8225d10cd82f63158914385c"
OUTPUTS = {
    "Materialien/MI_Bricks_External_Wall.mat": "5e9ef27f2c3a2d7508a9d5d1aee6c8134bf39ae638098277a697ed3815a17a16",
    "Materialien/MI_Bricks_External_BaseWall.mat": "4c767ecb32e3a2464d3af8e2edb8228f35f52157320edc768b8729562b2b44e1",
    "Texturen/T_Bricks01_N.png": "05a4b3a826912ab6945c384cc8b43cddf480caa8a06920f5828c2b25324e22f1",
    "Texturen/T_Bricks01_N.png.meta": "e0a245e96a4f21a7e976a53dae7e6315bda82283a6429d2891faad007a0aca51",
}


def provisioned(region):
    scene = region / "Ressourcenland_Wildwood.unity"
    return ((region / "Mansion").exists() or (region / "Mansion.meta").exists() or
            (scene.is_file() and ENTRANCE_GUID in scene.read_bytes()))


def verify_outputs(mansion):
    verified = {}
    for relative, expected in OUTPUTS.items():
        path = mansion / relative
        if not path.is_file():
            raise AssertionError(f"Missing licensed Mansion entrance file: {relative}")
        digest = hashlib.sha256()
        with path.open("rb") as stream:
            for chunk in iter(lambda: stream.read(1024 * 1024), b""):
                digest.update(chunk)
        actual = digest.hexdigest()
        if actual != expected:
            raise AssertionError(f"Mansion entrance {relative}: expected {expected}, found {actual}")
        verified[relative] = actual
    return verified


class TestMansionBrickSources(unittest.TestCase):
    def test_provisioned_entrance_has_verified_brick_materials_and_normal_import(self):
        region = ROOT / REGION
        if not provisioned(region):
            self.skipTest("The licensed Mansion entrance is not provisioned in this checkout.")
        for path, digest in verify_outputs(region / "Mansion").items():
            print(f"Mansion private output {REGION}/Mansion/{path} SHA-256 {digest}")


if __name__ == "__main__":
    unittest.main()
