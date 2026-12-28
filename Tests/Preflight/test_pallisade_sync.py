"""Real Git fixture tests for Pallisade synchronization; no live remote mutations."""
import importlib.util
import json
import os
import select
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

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

    def git_environment(self):
        repository_location = {
            "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR",
            "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES",
            "GIT_CONFIG_COUNT", "GIT_CONFIG_PARAMETERS", "GIT_NAMESPACE",
            "GIT_PREFIX", "GIT_CEILING_DIRECTORIES", "GIT_REPLACE_REF_BASE",
        }
        return {
            key: value for key, value in os.environ.items()
            if key not in repository_location
            and not key.startswith(("GIT_CONFIG_KEY_", "GIT_CONFIG_VALUE_"))
        }

    def g(self,*args):
        return subprocess.check_output(["git","-C",str(self.root),*args],stderr=subprocess.DEVNULL,text=True,env=self.git_environment()).strip()

    def write(self,path,content):
        dest=self.root/path
        dest.parent.mkdir(parents=True,exist_ok=True)
        dest.write_text(content,encoding="utf-8")

    def plan(self,paths=None):
        return sync.incoming(self.root,self.base,self.target,paths)

    def test_incoming_states_and_preview(self):
        rows={r["path"]:r for r in self.plan()["files"]}
        self.assertEqual(rows[self.path]["state"],"READY")
        self.assertIn("+new<LF>", rows[self.path]["diff"]["preview"])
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

    def test_apply_syncs_backups_sources_receipt_and_journal_in_order(self):
        ticket=self.plan([self.path])
        events=[]
        actual_sync=sync.fsync_directory

        def record(path):
            path=Path(path)
            events.append(("sync",path))
            actual_sync(path)

        original_replace=sync.os.replace
        def replace(src,dest):
            events.append(("replace",Path(dest)))
            return original_replace(src,dest)

        original_unlink=Path.unlink
        def unlink(path,*args,**kwargs):
            events.append(("unlink",path))
            return original_unlink(path,*args,**kwargs)

        with mock.patch.object(sync,"fsync_directory",side_effect=record), \
                mock.patch.object(sync.os,"replace",side_effect=replace), \
                mock.patch.object(Path,"unlink",new=unlink):
            receipt=sync.apply(self.root,ticket)
        folder=sync.gitdir(self.root)/"pallisade-sync"
        backup=Path(receipt["backup"])
        source=self.root/self.path
        journal=folder/"pending-recovery.json"
        journal_publish=events.index(("replace",journal))
        for parent in [(backup/self.path).parent,backup/"Assets",backup,backup.parent,folder,folder.parent]:
            self.assertIn(("sync",parent),events[:journal_publish],str(parent))
        self.assertLess(events.index(("replace",source)),events.index(("sync",source.parent)))
        receipt_index=events.index(("replace",backup/"receipt.json"))
        journal_unlink=events.index(("unlink",journal))
        self.assertIn(("sync",backup),events[receipt_index+1:journal_unlink])
        self.assertIn(("sync",folder),events[journal_unlink+1:])

    def test_apply_reports_uncertain_final_directory_sync_without_rollback(self):
        folder=sync.gitdir(self.root)/"pallisade-sync"
        pending=folder/"pending-recovery.json"
        actual_sync=sync.fsync_directory
        journal_seen=False

        def fail_final(path):
            nonlocal journal_seen
            if pending.exists():
                journal_seen=True
            if Path(path)==folder and journal_seen and not pending.exists():
                raise OSError("simulated journal directory sync failure")
            return actual_sync(path)

        with mock.patch.object(sync,"fsync_directory",side_effect=fail_final), \
                self.assertRaisesRegex(sync.SyncError,"durability uncertain"):
            sync.apply(self.root,self.plan([self.path]))
        self.assertEqual((self.root/self.path).read_bytes(),b"new\n")
        receipts=list((folder/"backups").glob("*/receipt.json"))
        self.assertEqual(len(receipts),1)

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
        self.write(self.path,"".join(f"line {i}\n" for i in range(150)))
        row=sync.outgoing(self.root,self.target,[self.path])["files"][0]
        self.assertEqual(row["state"],"READY")
        self.assertFalse(row["diff"]["truncated"])
        self.assertIn("+line 149<LF>",row["diff"]["preview"])

    def test_diff_preview_shows_line_ending_and_eof_changes(self):
        cases=(
            (b"line\n",b"line\r\n",("-line<LF>","+line<CRLF>")),
            (b"line\n",b"line",("-line<LF>","+line<EOF>")),
            (b"line",b"line\n",("-line<EOF>","+line<LF>")),
        )
        for old,new,expected in cases:
            with self.subTest(old=old,new=new):
                preview=sync.diff_preview(old,new,"Example.cs",full=True)["preview"]
                self.assertTrue(all(line in preview for line in expected),preview)

    def test_fetch_and_push_use_validated_remote_name(self):
        with mock.patch.object(sync,"origin_urls") as validate, \
                mock.patch.object(sync,"git") as git_command, \
                mock.patch.object(sync,"main_head",return_value=self.target):
            self.assertEqual(sync.fetch(self.root),self.target)
            git_command.assert_called_once_with(
                self.root,"fetch","--no-tags","--refmap=","origin",
                "refs/heads/main:refs/remotes/origin/main"
            )
            git_command.reset_mock()
            sync.push_branch(self.root,self.target,"pallisade-sync/test")
            git_command.assert_called_once_with(
                self.root,"push","--no-follow-tags","origin",self.target+":refs/heads/pallisade-sync/test"
            )
            self.assertEqual(validate.call_count,2)

    def test_unexpected_push_destination_blocked(self):
        self.g("remote","set-url","--push","origin","https://example.invalid/other.git")
        with self.assertRaises(sync.SyncError):
            sync.checked_repo(self.root)

    def test_inherited_location_cannot_redirect_repository(self):
        with tempfile.TemporaryDirectory() as second:
            subprocess.check_call(["git","-C",second,"init","-q"],env=self.git_environment())
            injected = {
                "GIT_DIR": str(Path(second)/".git"),
                "GIT_WORK_TREE": second,
                "GIT_INDEX_FILE": str(Path(second)/".git/index"),
                "GIT_COMMON_DIR": str(Path(second)/".git"),
                "GIT_OBJECT_DIRECTORY": str(Path(second)/".git/objects"),
                "GIT_ALTERNATE_OBJECT_DIRECTORIES": str(Path(second)/".git/objects"),
                "GIT_CONFIG_COUNT": "1",
                "GIT_CONFIG_KEY_0": "remote.origin.url",
                "GIT_CONFIG_VALUE_0": "https://example.invalid/redirect.git",
                "GIT_NAMESPACE": "foreign",
                "GIT_PREFIX": "foreign/",
            }
            with mock.patch.dict(os.environ, injected):
                self.assertEqual(self.g("rev-parse","--show-toplevel"),str(self.root))
                self.assertEqual(sync.checked_repo(self.root),self.root)
                self.assertEqual(sync.main_head(self.root),self.target)

    def test_explicit_command_environment_cannot_redirect_repository(self):
        with tempfile.TemporaryDirectory() as second:
            subprocess.check_call(["git","-C",second,"init","-q"],env=self.git_environment())
            env=self.git_environment()
            env.update({
                "GIT_DIR": str(Path(second)/".git"),
                "GIT_WORK_TREE": second,
                "GIT_CONFIG_COUNT": "1",
                "GIT_CONFIG_KEY_0": "remote.origin.url",
                "GIT_CONFIG_VALUE_0": "https://example.invalid/redirect.git",
            })
            self.assertEqual(sync.git(self.root,"rev-parse","--show-toplevel",env=env).stdout.decode().strip(),str(self.root))

    def test_unreadable_process_executable_uses_comm_fallback(self):
        with tempfile.TemporaryDirectory() as temp:
            process=Path(temp)
            comm=process/"comm"
            with mock.patch.object(sync.os,"readlink",side_effect=PermissionError):
                for name in ("Unity", "AssetImportWork"):
                    comm.write_text(name+"\n",encoding="utf-8")
                    self.assertTrue(sync.is_editor_process(process),name)
                comm.write_text("python3\n",encoding="utf-8")
                self.assertFalse(sync.is_editor_process(process))
            with mock.patch.object(sync.os,"readlink",side_effect=PermissionError), \
                    mock.patch.object(Path,"read_text",side_effect=FileNotFoundError):
                self.assertFalse(sync.is_editor_process(process))

    def test_apply_rolls_back_when_final_verification_fails(self):
        ticket=self.plan([self.path])
        original=sync.existing
        failed=False

        def fail_after_write(path):
            nonlocal failed
            data=original(path)
            if not failed and path==(self.root/self.path) and data==b"new\n":
                failed=True
                raise OSError("simulated final verification failure")
            return data

        with mock.patch.object(sync,"existing",side_effect=fail_after_write), self.assertRaisesRegex(OSError,"final verification"):
            sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_bytes(),b"old\n")
        backup_root=sync.gitdir(self.root)/"pallisade-sync"/"backups"
        self.assertFalse(list(backup_root.glob("*/receipt.json")))

    def test_apply_rolls_back_when_receipt_creation_fails(self):
        ticket=self.plan([self.path])
        original_dump=sync.json.dump
        writes=[]
        original_atomic=sync.atomic

        def fail_only_applied_receipt(value, stream, *args, **kwargs):
            if isinstance(value, dict) and value.get("status")=="APPLIED":
                raise OSError("simulated receipt failure")
            return original_dump(value, stream, *args, **kwargs)

        def record_atomic(path, data):
            writes.append(data)
            return original_atomic(path, data)

        with mock.patch.object(sync.json,"dump",side_effect=fail_only_applied_receipt), \
                mock.patch.object(sync,"atomic",side_effect=record_atomic), \
                self.assertRaisesRegex(OSError,"receipt failure"):
            sync.apply(self.root,ticket)
        self.assertIn(b"new\n", writes, "the imported bytes must be written before receipt creation")
        self.assertIn(b"old\n", writes, "receipt failure must roll back the imported bytes")
        self.assertEqual((self.root/self.path).read_bytes(),b"old\n")
        backup_root=sync.gitdir(self.root)/"pallisade-sync"/"backups"
        self.assertFalse(list(backup_root.glob("*/receipt.json")))

    def test_interrupted_rollback_keeps_journal_and_recovery_checks_hashes(self):
        ticket=self.plan([self.path])
        calls=0

        def editor_appears_after_write():
            nonlocal calls
            calls+=1
            if calls>=4:
                raise sync.SyncError("Unity editor is active")

        with mock.patch.object(sync,"require_no_editor",side_effect=editor_appears_after_write), self.assertRaisesRegex(sync.SyncError,"recovery journal retained"):
            sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_bytes(),b"new\n")
        pending=sync.gitdir(self.root)/"pallisade-sync"/"pending-recovery.json"
        self.assertTrue(pending.is_file())
        with self.assertRaisesRegex(sync.SyncError,"pending recovery"):
            sync.outgoing(self.root,self.target,[self.path])
        with self.assertRaisesRegex(sync.SyncError,"pending recovery"):
            sync.apply(self.root,ticket)
        self.write(self.path,"user edit\n")
        with self.assertRaisesRegex(sync.SyncError,"differs from both verified hashes"):
            sync.recover(self.root)
        self.assertEqual((self.root/self.path).read_bytes(),b"user edit\n")
        self.assertTrue(pending.is_file())
        self.write(self.path,"new\n")
        result=sync.recover(self.root)
        self.assertEqual(result["status"],"RECOVERED")
        self.assertEqual((self.root/self.path).read_bytes(),b"old\n")
        self.assertFalse(pending.exists())

    def test_receipt_cleanup_failure_does_not_prevent_rollback(self):
        ticket=self.plan([self.path])
        original_existing=sync.existing
        original_unlink=Path.unlink
        failed=False

        def fail_after_write(path):
            nonlocal failed
            data=original_existing(path)
            if not failed and path==(self.root/self.path) and data==b"new\n":
                failed=True
                raise OSError("simulated final verification failure")
            return data

        def fail_receipt_unlink(path,*args,**kwargs):
            if path.name=="receipt.json":
                raise OSError("simulated receipt cleanup failure")
            return original_unlink(path,*args,**kwargs)

        with mock.patch.object(sync,"existing",side_effect=fail_after_write), \
                mock.patch.object(Path,"unlink",new=fail_receipt_unlink), \
                self.assertRaisesRegex(sync.SyncError,"recovery journal retained"):
            sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_bytes(),b"old\n")
        pending=sync.gitdir(self.root)/"pallisade-sync"/"pending-recovery.json"
        self.assertTrue(pending.is_file())
        self.assertEqual(sync.recover(self.root)["status"],"RECOVERED")
        self.assertFalse(pending.exists())

    def test_restored_source_is_blocked_across_multiple_receipts(self):
        sync.apply(self.root,self.plan([self.path]))
        self.write(self.path,"old\n")
        backups=sync.gitdir(self.root)/"pallisade-sync"/"backups"
        older=backups/"00000000000000000000000000000000"
        older.mkdir(parents=True,exist_ok=True)
        receipt={"status":"APPLIED","target":self.base,"verified_files":[{
            "path":self.path,"before":sync.digest(b"new\n"),"target":sync.digest(b"old\n")
        }]}
        (older/"receipt.json").write_text(json.dumps(receipt),encoding="utf-8")
        row=sync.outgoing(self.root,self.target,[self.path])["files"][0]
        self.assertEqual(row["state"],"BLOCKED")

    def test_lock_is_released_when_holder_process_terminates(self):
        script=(
            "import sys,time\n"
            "from pathlib import Path\n"
            "sys.path.insert(0,sys.argv[1])\n"
            "import pallisade_sync\n"
            "with pallisade_sync.lock(Path(sys.argv[2])):\n"
            " print('LOCKED',flush=True)\n"
            " time.sleep(60)\n"
        )
        process=subprocess.Popen(
            [sys.executable,"-c",script,str(Path(sync.__file__).parent),str(self.root)],
            stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,env=self.git_environment()
        )
        try:
            ready,_,_=select.select([process.stdout],[],[],5)
            self.assertTrue(ready,"child process did not acquire the synchronization lock")
            self.assertEqual(process.stdout.readline().strip(),"LOCKED")
            with self.assertRaises(sync.SyncError):
                sync.lock(self.root).__enter__()
            process.terminate()
            process.wait(timeout=5)
            with sync.lock(self.root):
                pass
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait(timeout=5)
            process.stdout.close()
            process.stderr.close()

    def test_restored_pre_import_source_blocked(self):
        sync.apply(self.root,self.plan([self.path]))
        self.write(self.path,"old\n")
        self.assertEqual(sync.outgoing(self.root,self.target,[self.path])["files"][0]["state"],"BLOCKED")

    def test_lock_reacquisition_and_exclusion(self):
        with sync.lock(self.root) as folder, self.assertRaises(sync.SyncError), sync.lock(self.root):
            pass
        (folder/"busy.lock").write_text("99999999",encoding="utf-8") # abandoned legacy PID
        with sync.lock(self.root):
            pass

    def test_scoped_commit_does_not_stage_other_local_changes(self):
        self.g("checkout","-q","--detach",self.target)
        other="Assets/Scripts/Added.cs"
        self.write(self.path,"new plus selected edit\n")
        self.write(other,"unselected local edit\n")
        original_index=self.g("write-tree")
        original_head=self.g("rev-parse","HEAD")
        ticket=sync.outgoing(self.root,self.target,[self.path])
        with sync.lock(self.root) as folder:
            new=sync.build_scoped_commit(self.root,ticket,"Reviewed fixture commit",folder)
        self.assertEqual(self.g("rev-parse",new+"^"),self.target)
        self.assertEqual(self.g("diff","--name-only",self.target,new),self.path)
        self.assertEqual(self.g("show",new+":"+self.path),"new plus selected edit")
        self.assertEqual(self.g("show",new+":"+other),"new")
        self.assertEqual(self.g("rev-parse","HEAD"),original_head)
        self.assertEqual(self.g("write-tree"),original_index)
        self.assertEqual((self.root/other).read_text(),"unselected local edit\n")

    def test_publication_receipt_blocks_repeat_without_remote(self):
        self.g("checkout","-q","--detach",self.target)
        self.write(self.path,"new plus selected edit\n")
        ticket=sync.outgoing(self.root,self.target,[self.path])
        with sync.lock(self.root) as folder:
            receipt=sync.publication_path(folder,ticket)
            sync.durable_publication(receipt,{"status":"PUSH_PENDING","branch":"fixture"},first=True)
        replay=sync.publish(self.root,ticket,"Reviewed fixture commit")
        self.assertEqual(replay["status"],"PLAN_ALREADY_ATTEMPTED")
        self.assertEqual(replay["prior"]["branch"],"fixture")

    def test_unicode_separators_are_visible_in_actual_diff(self):
        diff=sync.diff_preview("a\u2028b".encode(),b"a\nb",self.path,full=True)
        self.assertIn("-a<LS>",diff["preview"])
        self.assertIn("+a<LF>",diff["preview"])

    def test_superseded_verified_import_cannot_override_upstream_revert(self):
        sync.apply(self.root,self.plan([self.path]))
        # Real upstream revert: the new commit has B as parent, A's exact tree.
        reverted=self.g("commit-tree",self.g("rev-parse",self.base+"^{tree}"),"-p",self.target,"-m","upstream revert")
        self.g("update-ref","refs/remotes/origin/main",reverted)
        self.assertEqual(self.g("rev-parse","HEAD"),self.base)
        self.assertEqual(sync.outgoing(self.root,reverted,[self.path])["files"][0]["state"],"BLOCKED")
        self.write(self.path,"old plus genuine new edit\n")
        self.assertEqual(sync.outgoing(self.root,reverted,[self.path])["files"][0]["state"],"READY")

    def test_result_handoff_is_complete_and_exclusive(self):
        result=self.root/"result.json"
        def partial_write(value,stream,*args,**kwargs):
            stream.write('{"status":')
            raise OSError("simulated partial write")
        with mock.patch.object(sync.json,"dump",side_effect=partial_write), \
                self.assertRaisesRegex(OSError,"partial write"):
            sync.write_result(result,{"status":"APPLIED"})
        self.assertFalse(result.exists())
        self.assertFalse(list(self.root.glob(".result-*")))
        sync.write_result(result,{"status":"APPLIED"})
        self.assertEqual(json.loads(result.read_text()),{"status":"APPLIED"})
        with self.assertRaises(FileExistsError):
            sync.write_result(result,{"status":"BLOCKED"})
        self.assertEqual(json.loads(result.read_text()),{"status":"APPLIED"})

    def test_existing_result_path_is_rejected_before_publication(self):
        result=self.root/"existing-result.json"
        result.write_text("existing",encoding="utf-8")
        plan=self.root/"plan.json"
        plan.write_text(json.dumps({"repo":str(self.root),"operation":"outgoing"}),encoding="utf-8")
        run=subprocess.run([sys.executable,str(Path(sync.__file__)),"--repo",str(self.root),
                            "--result",str(result),"publish-pr","--plan",str(plan),
                            "--title","Reviewed fixture commit"],env=self.git_environment(),capture_output=True,text=True)
        self.assertEqual(run.returncode,2)
        self.assertIn("result path already exists",run.stderr)
        self.assertEqual(result.read_text(),"existing")

    def test_alias_or_rewritten_remote_rejected(self):
        self.g("remote","set-url","origin","fixture-alias")
        self.g("config","url.https://github.com/"+sync.ORIGIN+".insteadOf","fixture-alias")
        with self.assertRaises(sync.SyncError):sync.checked_repo(self.root)
        self.g("remote","set-url","origin","https://github.com/"+sync.ORIGIN)
        self.g("config","url.file:///tmp/unapproved-git-fixture.insteadOf","https://github.com/"+sync.ORIGIN)
        with self.assertRaises(sync.SyncError):sync.checked_repo(self.root)

    def test_symlink_refused(self):
        (self.root/self.path).unlink()
        (self.root/self.path).symlink_to(self.root/"Packages/manifest.json")
        self.assertEqual(self.plan([self.path])["files"][0]["state"],"BLOCKED")

    def test_apply_rejects_symlinked_backup_root_before_writing(self):
        ticket=self.plan([self.path])
        sync_folder=sync.gitdir(self.root)/"pallisade-sync"
        sync_folder.mkdir(parents=True,exist_ok=True)
        backup_target=Path(tempfile.mkdtemp())
        self.addCleanup(lambda: backup_target.rmdir())
        (sync_folder/"backups").symlink_to(backup_target,target_is_directory=True)
        with self.assertRaisesRegex(sync.SyncError,"unsafe synchronization lock path"):
            sync.apply(self.root,ticket)
        self.assertEqual((self.root/self.path).read_bytes(),b"old\n")

    def test_unmerged_target_refused(self):
        self.g("update-ref","refs/remotes/origin/main",self.base)
        with self.assertRaises(sync.SyncError):self.plan([self.path])

if __name__=="__main__":
    unittest.main()
