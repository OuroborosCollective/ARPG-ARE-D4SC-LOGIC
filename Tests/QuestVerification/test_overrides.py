"""Check both ways of resolving QuestGuide in a partial HUD replacement."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from xml.etree import ElementTree as ET


class QuestOverrides(unittest.TestCase):
    def test_partial_and_explicit_guide(self):
        here = Path(__file__).resolve().parent
        root = here.parents[1]
        runtime = root / "Assets/Scripts/Runtime"
        with tempfile.TemporaryDirectory() as tmp:
            candidate = Path(tmp)
            shutil.copy(runtime / "HudPresentation.cs", candidate)
            for source in (runtime, candidate):
                with self.subTest(source=source):
                    if source == candidate:
                        shutil.copy(runtime / "QuestGuide.cs", candidate)
                    subprocess.run([sys.executable, "-B", str(here / "extract.py")], cwd=root,
                                   env=dict(os.environ, SOURCE_DIR=tmp, out=tmp), check=True)
                    project = ET.parse(candidate / "Quest.targets")
                    guides = [Path(item.get("Include")) for item in project.findall(".//Compile[@Include]")
                              if Path(item.get("Include")).name == "QuestGuide.cs"]
                    self.assertEqual(guides, [source / "QuestGuide.cs"])


if __name__ == "__main__":
    unittest.main()
