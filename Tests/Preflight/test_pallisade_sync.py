"""Real Git fixture tests for Pallisade synchronization; no live remote mutations."""
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest

SPEC = importlib.util.spec_from_file_location("pallisade_sync", Path(__file__).resolve().parents[2] / "Tools/Director/pallisade_sync.py")
sync = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(sync)

class GitSyncTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.g("init", "-q")
        self.g("config", "user.email", "fixture@example.invalid")
        self.g("config", "user.name", "Fixture")
        self.g("remote", "add", "origin", "https://github.com/" + sync.ORIGIN)
        self.path = "Assets/Scripts/Test.cs"
        self.meta = self.path + ".meta"
        self.write(self.path, "old\n")
        self.write(self.meta, "fileFormatVersion: 2\nguid: " + "1"*32 + "\n")
        self.write("Packages/manifest.json", "{}\n")
        self.write("Assets/Scripts/Removed.cs", "old\n")
        self.g("add", ".")
        self.g("commit", "-qm", "base")
        self.base = self.g("rev-parse","HEAD")
        self.write(self.path, "new\n")
        self.write(self.meta, "fileFormatVersion: 2\nguid: " + "2"*32 + "\n")
        self.write("Packages/manifest.json", '{"changed":true}\n')
        self.write("Assets/Scripts/Added.cs", "new\n")
        (self.root/"Assets/Scripts/Removed.cs").unlink()
        self.g("add", "-A")
        self.g("commit", "-qm", "target")
        self.target = self.g("rev-parse","HEAD")
        self.g("update-ref","refs/remotes/origin/main",self.target)
        self.g("checkout","-q","--detach",self.base)
        self.assertEqual(sync.checked_repo(self.root), self.root)

    def g(self,*args):
        env={k:v for k,v in os.environ.items() if k not in
             {"GIT_DIR","GIT_WORK_TREE","GIT_INDEX_FILE","GIT_COMMON_DIR",
              "GIT_OBJECT_DIRECTORY","GIT_ALTERNATE_OBJECT_DIRECTORIES","GIT_CONFIG_COUNT",
              "GIT_CONFIG_PARAMETERS","GIT_NAMESPACE","GIT_PREFIX"}
             and not k.startswith(("GIT_CONFIG_KEY_","GIT_CONFIG_VALUE_"))}
        return subprocess.check_output(["git","-C",str(self.root),*args],stderr=subprocess.DEVNULL,text=True,env=env).strip()

    def write(self,path,content):
        dest=self.root/path
        dest.parent.mkdir(parents=True,exist_ok=True)
        dest.write_text(content,encoding="utf-8")

    def plan(self,paths=None):
        return sync.incoming(self.root,self.base,self.target,paths)

    def test_incoming_states_and_preview(self):
        rows={r["path"]:r for r in self.plan()["files"]}
        self.assertEqual(rows[self.path]["state"],"READY")
        self.assertIn("+new", rows[self.path]["diff"]["preview"])
        for path in [self.meta,"Packages/manifest.json","Assets/Scripts/Added.cs","Assets/Scripts/Removed.cs"]:
            self.assertEqual(rows[path]["state"],"BLOCKED",path)
        self.write(self.path,"new\n")
        self.assertEqual(self.plan([self.path])["files"][0]["state"],"CURRENT")
        self.write(self.path,"local\n")
        self.assertEqual(self.plan([self.path])["files"][0]["state"],"CONFLICT")

    def test_apply_and_verified_backup(self):
        ticket=self.plan([self.path])
        original_head=self.g("rev-parse","HEAD")
        original_index=self.g("write-tree")
        receipt=sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_text(),"new\n")
        self.assertEqual((Path(receipt["backup"])/self.path).read_text(),"old\n")
        self.assertEqual(self.g("rev-parse","HEAD"),original_head)
        self.assertEqual(self.g("write-tree"),original_index)

    def test_apply_stale_and_protected_fail_closed(self):
        ticket=self.plan([self.path])
        self.write(self.path,"local\n")
        with self.assertRaises(sync.SyncError):sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_text(),"local\n")
        with self.assertRaises(sync.SyncError):sync.apply(self.root,self.plan())

    def test_outgoing_explicit_and_credentials(self):
        ticket=sync.outgoing(self.root,self.target,[self.path])
        self.assertEqual(ticket["files"][0]["state"],"BLOCKED")
        self.write(self.path,"new\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"CURRENT")
        self.write(self.path,"old\n")
        self.g("checkout","-q","--detach",self.target)
        self.write(self.path,"new plus local edit\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"READY")
        self.write(self.path,"-----BEGIN PRIVATE KEY-----\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"BLOCKED")
        with self.assertRaises(sync.SyncError):sync.outgoing(self.root,self.target,[])
        with self.assertRaises(sync.SyncError):sync.outgoing(self.root,self.base,[self.path])

    def test_stale_local_edit_does_not_remove_upstream_fix(self):
        self.write(self.path,"old plus local edit\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"BLOCKED")

    def test_verified_sync_base_allows_new_local_edit(self):
        sync.apply(self.root,self.plan([self.path]))
        self.write(self.path,"new plus local edit\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"READY")

    def test_outgoing_diff_is_full(self):
        self.g("checkout","-q","--detach",self.target)
        self.write(self.path,"".join("line %d\n" % i for i in range(150)))
        row=sync.outgoing(self.root,self.target,[self.path])["files"][0]
        self.assertEqual(row["state"],"READY")
        self.assertFalse(row["diff"]["truncated"])
        self.assertIn("+line 149",row["diff"]["preview"])

    def test_unexpected_push_destination_blocked(self):
        self.g("remote","set-url","--push","origin","https://example.invalid/other.git")
        with self.assertRaises(sync.SyncError):
            sync.checked_repo(self.root)

    def test_inherited_location_cannot_redirect_repository(self):
        with tempfile.TemporaryDirectory() as second:
            subprocess.check_call(["git","-C",second,"init","-q"])
            original=os.environ.get("GIT_DIR")
            try:
                os.environ["GIT_DIR"]=str(Path(second)/".git")
                self.assertEqual(sync.checked_repo(self.root),self.root)
                self.assertEqual(sync.main_head(self.root),self.target)
            finally:
                if original is None: os.environ.pop("GIT_DIR",None)
                else: os.environ["GIT_DIR"]=original

    def test_restored_pre_import_source_blocked(self):
        sync.apply(self.root,self.plan([self.path]))
        self.write(self.path,"old\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"BLOCKED")

    def test_lock_reacquisition_and_exclusion(self):
        with sync.lock(self.root) as folder:
            with self.assertRaises(sync.SyncError):
                with sync.lock(self.root):
                    pass
        (folder/"busy.lock").write_text("99999999",encoding="utf-8") # abandoned legacy PID
        with sync.lock(self.root):
            pass

    def test_symlink_refused(self):
        (self.root/self.path).unlink()
        (self.root/self.path).symlink_to(self.root/"Packages/manifest.json")
        self.assertEqual(self.plan([self.path])["files"][0]["state"],"BLOCKED")

    def test_unmerged_target_refused(self):
        self.g("update-ref","refs/remotes/origin/main",self.base)
        with self.assertRaises(sync.SyncError):self.plan([self.path])

if __name__=="__main__":
    unittest.main()
