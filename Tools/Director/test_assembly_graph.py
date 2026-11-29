import contextlib
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

from assembly_graph import build, canonical, cyclic_components


class AssemblyGraphTests(unittest.TestCase):
    def test_cycles_exclude_acyclic_dependents(self):
        self.assertEqual(cyclic_components({"A": ["B"], "B": ["A"], "C": ["A"], "D": ["D"]}),
                         [["A", "B"], ["D"]])

    def test_git_objects_name_and_guid_resolve_without_reading_dirty_worktree(self):
        with tempfile.TemporaryDirectory() as folder, contextlib.chdir(folder):
            self.git("init", "-q")
            Path("Assets").mkdir()
            for name, guid, refs in [("Core", "a" * 32, []), ("Client", "b" * 32,
                                    ["GUID:" + "a" * 32, "Core", "UntrackedPackage"])]:
                self.write_assembly(name, guid, refs)
            self.git("add", "Assets")
            self.git("-c", "user.name=Assembly graph test", "-c", "user.email=test@example.invalid",
                     "commit", "-qm", "Assembly definition fixture")
            revision = self.git("rev-parse", "HEAD").strip()
            first = build(revision)
            Path("Assets/Core.asmdef").write_text("broken dirty edit")
            self.assertEqual(canonical(first), canonical(build(revision)))
            self.assertEqual(first["dependencies"], {"Core": [], "Client": ["Core"]})
            self.assertEqual(first["unresolved"], [{"assembly": "Client", "reference": "UntrackedPackage"}])
            self.assertEqual(first["proof"], "STATIC")
            digest = first.pop("digest")
            self.assertEqual(digest, hashlib.sha256(canonical(first)).hexdigest())
            with self.assertRaises(ValueError):
                build("HEAD")

    @staticmethod
    def write_assembly(name, guid, references):
        Path(f"Assets/{name}.asmdef").write_text(json.dumps({"name": name, "references": references}))
        Path(f"Assets/{name}.asmdef.meta").write_text(f"fileFormatVersion: 2\nguid: {guid}\n")

    @staticmethod
    def git(*args):
        return subprocess.check_output(["git", *args], text=True)
