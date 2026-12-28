#!/usr/bin/env python3
"""Pallisade GitHub synchronization. Review exact Git blobs, never reset the editor tree."""
import argparse
import contextlib
import difflib
import fcntl
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid
from pathlib import Path, PurePosixPath

ORIGIN = "OuroborosCollective/ARPG-ARE-D4SC-LOGIC"
SHA = re.compile(r"^[0-9a-f]{40}$")
GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})$")
SAFE_ROOTS = ("Assets/Scripts/", "Assets/Editor/", "Assets/Tests/",
              "Tests/", "Tools/Director/", "scripts/ci/", "docs/")
SAFE_SUFFIXES = {".cs", ".py", ".mjs", ".js", ".md", ".txt", ".json",
                 ".shader", ".hlsl", ".asmdef", ".meta"}
MAX_SIZE = 512 * 1024
MAX_PUBLISH = 30

class SyncError(RuntimeError):
    pass

def digest(data):
    return hashlib.sha256(data).hexdigest()

GIT_LOCATION_VARS = {"GIT_DIR","GIT_WORK_TREE","GIT_COMMON_DIR","GIT_INDEX_FILE",
                     "GIT_OBJECT_DIRECTORY","GIT_ALTERNATE_OBJECT_DIRECTORIES",
                     "GIT_CONFIG_COUNT","GIT_CONFIG_PARAMETERS","GIT_NAMESPACE","GIT_PREFIX",
                     "GIT_CEILING_DIRECTORIES","GIT_REPLACE_REF_BASE"}

def clean_env(extra=None):
    env={k:v for k,v in os.environ.items() if k not in GIT_LOCATION_VARS
         and not k.startswith(("GIT_CONFIG_KEY_","GIT_CONFIG_VALUE_"))}
    if extra:
        for key,value in extra.items():
            if key in GIT_LOCATION_VARS and key != "GIT_INDEX_FILE":
                continue
            if key.startswith(("GIT_CONFIG_KEY_","GIT_CONFIG_VALUE_")):
                continue
            env[key]=value
    env["GIT_NO_REPLACE_OBJECTS"]="1"
    return env

def command(args, root, env=None, data=None, check=True):
    done = subprocess.run(args, cwd=root, env=clean_env(env), input=data, capture_output=True,
                          timeout=180, check=False)
    if check and done.returncode:
        # Never echo credential-bearing subprocess URLs or authentication output.
        raise SyncError("command failed: " + args[0] + " " + args[1] +
                        " (exit " + str(done.returncode) + ")")
    return done

def git(root, *args, **kw):
    return command(["git", "-C", str(root), *args], root, **kw)

def text(root, *args):
    return git(root, *args).stdout.decode("utf-8").strip()

def checked_repo(root):
    root = Path(root).resolve()
    if Path(text(root, "rev-parse", "--show-toplevel")).resolve() != root:
        raise SyncError("select the repository root")
    origin_urls(root)
    return root

def origin_urls(root):
    allowed=("https://github.com/"+ORIGIN,"https://github.com/"+ORIGIN+".git",
             "git@github.com:"+ORIGIN+".git","ssh://git@github.com/"+ORIGIN+".git")
    raw_fetch=text(root,"config","--get-all","remote.origin.url").splitlines()
    raw_push=git(root,"config","--get-all","remote.origin.pushurl",check=False)
    if raw_push.returncode not in (0,1):raise SyncError("cannot read push configuration")
    raw_push_urls=raw_push.stdout.decode("utf-8").strip().splitlines() if raw_push.returncode==0 else raw_fetch
    fetch_urls=text(root,"remote","get-url","--all","origin").splitlines()
    push_urls=text(root,"remote","get-url","--push","--all","origin").splitlines()
    if any(len(values)!=1 or values[0] not in allowed
           for values in (raw_fetch,raw_push_urls,fetch_urls,push_urls)):
        raise SyncError("unexpected or multiple fetch/push origins; no writes performed")
    return fetch_urls,push_urls

def commit(root, rev):
    if not SHA.fullmatch(rev):
        raise SyncError("an exact commit SHA is required")
    if text(root, "rev-parse", "--verify", rev + "^{commit}") != rev:
        raise SyncError("commit identity mismatch")
    return rev

def main_head(root):
    return commit(root, text(root, "rev-parse", "refs/remotes/origin/main"))

def fetch(root):
    # No pull, merge, checkout, force update or working-tree mutation.
    origin_urls(root)
    # The remote name applies its URL rewrite once; passing an expanded URL would rewrite it again.
    git(root, "fetch", "--no-tags", "--refmap=", "origin", "refs/heads/main:refs/remotes/origin/main")
    return main_head(root)

def push_branch(root, commit_sha, branch):
    origin_urls(root)
    # Keep the validated remote name so Git does not apply insteadOf rules a second time.
    git(root, "push", "--no-follow-tags", "origin", commit_sha + ":refs/heads/" + branch)

def safe_path(root, name):
    rel = PurePosixPath(name)
    if rel.is_absolute() or ".." in rel.parts or str(rel) != name or "\\" in name:
        raise SyncError("unsafe path")
    if not (name == "README.md" or name == "Assets/Resources/UiText.en.txt" or
            name.startswith(SAFE_ROOTS)):
        raise SyncError("protected or non-source path")
    if rel.suffix not in SAFE_SUFFIXES:
        raise SyncError("not a supported source file")
    if any(part.startswith(".") or part.casefold() in
           ("privateart", "secrets", "credentials", "library", "temp", "builds")
           for part in rel.parts):
        raise SyncError("protected path")
    path = root.joinpath(*rel.parts)
    for parent in (path, *path.parents):
        if parent == root:
            break
        if parent.is_symlink():
            raise SyncError("symlink is not eligible")
    if not path.resolve().is_relative_to(root):
        raise SyncError("path escapes project")
    return path

def source_bytes(data):
    if len(data) > MAX_SIZE or b"\0" in data:
        raise SyncError("binary or oversized source")
    try:
        data.decode("utf-8")
    except UnicodeError as exc:
        raise SyncError("non-UTF8 source") from exc
    return data

def git_file(root, rev, name):
    # Allowlisted path + full commit only; no shell, external diff or executable filters.
    ent = git(root, "ls-tree", "-z", rev, "--", name).stdout
    if not ent:
        raise SyncError("not tracked at the specified revision")
    mode_type, path = ent.rstrip(b"\0").split(b"\t", 1)
    mode, kind, object_sha = mode_type.decode("ascii").split()
    if path.decode("utf-8") != name or kind != "blob" or mode != "100644":
        raise SyncError("unsupported object type or mode")
    return source_bytes(git(root, "cat-file", "blob", object_sha).stdout)

def existing(path):
    if not path.is_file():
        raise SyncError("missing existing file; manual review required")
    return source_bytes(path.read_bytes())

def verify_meta(name, old, new):
    if name.endswith(".meta"):
        a, b = GUID.findall(old), GUID.findall(new)
        if len(a) != 1 or a != b:
            raise SyncError("Unity GUID cannot be changed automatically")

LINE_TERMINATORS=(("\r\n","CRLF"),("\n","LF"),("\r","CR"),("\v","VT"),
                  ("\f","FF"),("\x1c","FS"),("\x1d","GS"),("\x1e","RS"),
                  ("\x85","NEL"),("\u2028","LS"),("\u2029","PS"))

def review_line(line):
    for suffix,label in LINE_TERMINATORS:
        if line.endswith(suffix):
            return line[:-len(suffix)]+"<"+label+">"
    return line+"<EOF>"

def diff_preview(old,new,name,full=False):
    raw=list(difflib.unified_diff(old.decode("utf-8").splitlines(keepends=True),
                                 new.decode("utf-8").splitlines(keepends=True),
                                 fromfile="base/"+name,tofile="candidate/"+name,n=2,lineterm=""))
    lines=[line if i<2 or line.startswith("@@") else review_line(line) for i,line in enumerate(raw)]
    if full and (len(lines)>1200 or sum(len(x) for x in lines)>90000):
        raise SyncError("diff too large for full Editor review; use a manually reviewed PR")
    return {"added":sum(x.startswith("+") for x in raw[2:]),
            "removed":sum(x.startswith("-") for x in raw[2:]),
            "preview":lines if full else lines[:80],"truncated":False if full else len(lines)>80}

def reject_private_content(data):
    # Supplemental conservative check, not a guarantee of no secrets.
    if re.search(rb"(?i)(-----BEGIN [A-Z ]*PRIVATE KEY-----|github_pat_[A-Za-z0-9_]{20,}|gh[pousr]_[A-Za-z0-9]{20,}|sk-[A-Za-z0-9_-]{20,}|file:/)", data):
        raise SyncError("potential credential or machine-local path")

def changed_paths(root, base, target):
    raw = git(root, "diff", "--name-status", "-z", "--no-renames", base, target).stdout
    fields = raw.rstrip(b"\0").split(b"\0") if raw else []
    if len(fields) % 2:
        raise SyncError("unexpected diff structure")
    return {fields[i+1].decode("utf-8"):fields[i].decode("ascii") for i in range(0,len(fields),2)}

def incoming(root, base, target, paths=None):
    base, target = commit(root, base), commit(root, target)
    if git(root, "merge-base", "--is-ancestor", base, target, check=False).returncode:
        raise SyncError("base is not an ancestor of target")
    if git(root, "merge-base", "--is-ancestor", target, main_head(root), check=False).returncode:
        raise SyncError("automatic import is restricted to merged origin/main history")
    changes = changed_paths(root, base, target)
    selected = sorted(set(paths or changes))
    rows = []
    for name in selected:
        row = {"path":name,"change":changes.get(name,"-")}
        try:
            if row["change"] != "M":
                raise SyncError("addition, deletion, rename or unchanged path needs manual review")
            path = safe_path(root, name)
            old, new, local = git_file(root,base,name),git_file(root,target,name),existing(path)
            verify_meta(name,old,new)
            row.update(before=digest(local),base=digest(old),target=digest(new),diff=diff_preview(old,new,name))
            row["state"] = "CURRENT" if local == new else "READY" if local == old else "CONFLICT"
        except SyncError as exc:
            row.update(state="BLOCKED", reason=str(exc))
        rows.append(row)
    return {"schema":1,"operation":"incoming","repo":str(root),"base":base,
            "target":target,"paths":selected,"files":rows}

def verified_outgoing_base(root, upstream, name, old, local):
    """Recognize known upstream-identical bytes and reject known restored content."""
    head_match=False
    try:
        local_head=commit(root,text(root,"rev-parse","HEAD"))
        head_match=git_file(root,local_head,name)==old
    except SyncError:
        pass
    backups=gitdir(root)/"pallisade-sync"/"backups"
    if backups.is_symlink():return None
    match=None
    for path in backups.glob("*/receipt.json"):
        if path.is_symlink() or path.parent.is_symlink():continue
        try:
            receipt=json.loads(path.read_text(encoding="utf-8"))
            if receipt.get("status")!="APPLIED":continue
            target=commit(root,receipt["target"])
            if git(root,"merge-base","--is-ancestor",target,upstream,check=False).returncode:continue
            row=next((x for x in receipt.get("verified_files",[]) if x.get("path")==name),None)
            if not row:continue
            if row.get("before")==digest(local) and row.get("target")!=digest(local):
                return None # known pre-import content, not a new edit
            if row.get("target")==digest(local) and row.get("target")!=digest(old):
                return None # known imported content superseded by newer upstream bytes
            if row.get("target")==digest(old) and git_file(root,target,name)==old:
                match=target
        except (SyncError,OSError,ValueError,KeyError,TypeError):
            continue
    return "checked-out HEAD" if head_match else match

def outgoing(root, base, paths):
    assert_no_pending_recovery(root)
    base = commit(root, base)
    if base != main_head(root):
        raise SyncError("publish base must be the current fetched origin/main")
    names = sorted(set(paths))
    if not names or len(names) > MAX_PUBLISH:
        raise SyncError("explicit 1-30 source files required")
    rows = []
    for name in names:
        row = {"path":name}
        try:
            # Never include untracked or protected binary/Unity asset changes automatically.
            path = safe_path(root,name)
            old, local = git_file(root,base,name),existing(path)
            verify_meta(name,old,local)
            reject_private_content(local)
            if old==local:
                row.update(base=digest(old),local=digest(local),state="CURRENT",diff=diff_preview(old,local,name,full=True))
            else:
                verified=verified_outgoing_base(root,base,name,old,local)
                if verified is None:
                    raise SyncError("upstream source differs from local verified base; reconcile before publishing")
                row.update(base=digest(old),local=digest(local),state="READY",verified_base=verified,
                           diff=diff_preview(old,local,name,full=True))
        except SyncError as exc:
            row.update(state="BLOCKED",reason=str(exc))
        rows.append(row)
    if sum(len(json.dumps(r)) for r in rows)>200000:
        raise SyncError("selected diffs too large for review; select fewer files")
    return {"schema":1,"operation":"outgoing","repo":str(root),"base":base,
            "paths":names,"files":rows}

def gitdir(root):
    return Path(text(root,"rev-parse","--absolute-git-dir")).resolve()

@contextlib.contextmanager
def lock(root, allow_pending_recovery=False):
    folder=gitdir(root)/"pallisade-sync"
    folder.mkdir(mode=0o700,exist_ok=True)
    if folder.is_symlink():
        raise SyncError("unsafe synchronization lock path")
    fsync_directory(folder.parent)
    file=folder/"busy.lock"
    backups=folder/"backups"
    if folder.is_symlink() or file.is_symlink() or backups.is_symlink():
        raise SyncError("unsafe synchronization lock path")
    fd=os.open(file,os.O_CREAT|os.O_RDWR|os.O_NOFOLLOW,0o600)
    try:
        try:
            fcntl.flock(fd,fcntl.LOCK_EX|fcntl.LOCK_NB)
        except BlockingIOError as exc:
            raise SyncError("another synchronization is running; inspect the lock") from exc
        prior=os.read(fd,256).strip()
        # A previous O_EXCL implementation stored only its PID. Do not disturb
        # a still-running legacy process during a tool upgrade.
        if prior.isdigit() and Path("/proc",prior.decode()).exists():
            raise SyncError("legacy synchronization lock has a live PID; inspect before recovery")
        pending=folder/"pending-recovery.json"
        if pending.is_symlink():
            raise SyncError("unsafe pending recovery path")
        if pending.exists() and not allow_pending_recovery:
            raise SyncError("pending recovery exists; close Unity and run the recover action")
        os.lseek(fd,0,os.SEEK_SET)
        os.ftruncate(fd,0)
        os.write(fd,("flock-v1 pid="+str(os.getpid())+"\\n").encode())
        yield folder
    finally:
        os.close(fd) # OS releases the advisory lock; never unlink the shared inode.

def is_editor_process(item):
    try:
        exe=os.readlink(item/"exe")
    except PermissionError:
        try:
            comm=(item/"comm").read_text(encoding="utf-8").strip()
        except (OSError,UnicodeError):
            return False
        return comm in ("Unity","Unity Main Thre") or comm.startswith("AssetImportWork")
    except OSError:
        return False
    return "/Editor/Unity" in exe or "AssetImportWorker" in exe

def require_no_editor():
    # Server implementation deliberately fails closed on non-Linux hosts.
    proc=Path("/proc")
    if not proc.is_dir():
        raise SyncError("automatic write requires Linux process visibility")
    for item in proc.iterdir():
        if not item.name.isdigit():continue
        if is_editor_process(item):
            raise SyncError("Unity editor/worker is active; wait until it closes")

def write_json_atomic(path,value):
    fd,tmp=tempfile.mkstemp(prefix=".pending-recovery-",dir=path.parent)
    try:
        with os.fdopen(fd,"w",encoding="utf-8") as stream:
            json.dump(value,stream,indent=2)
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(tmp,path)
        fsync_directory(path.parent)
    finally:
        if os.path.exists(tmp):os.unlink(tmp)

def assert_no_pending_recovery(root):
    path=gitdir(root)/"pallisade-sync"/"pending-recovery.json"
    if path.is_symlink():
        raise SyncError("unsafe pending recovery path")
    if path.exists():
        raise SyncError("pending recovery exists; close Unity and run the recover action")

def verified_backup_file(backup,name,before):
    dest=backup.joinpath(*PurePosixPath(name).parts)
    for parent in (dest,*dest.parents):
        if parent==backup:
            break
        if parent.is_symlink():
            raise SyncError("unsafe recovery backup path")
    if not dest.is_file() or dest.is_symlink():
        raise SyncError("verified recovery backup is missing")
    data=source_bytes(dest.read_bytes())
    if digest(data)!=before:
        raise SyncError("verified recovery backup hash mismatch")
    return data

def atomic(path,data):
    fd,tmp=tempfile.mkstemp(prefix=".pallisade-sync-",dir=path.parent)
    try:
        with os.fdopen(fd,"wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        shutil.copymode(path,tmp)
        os.replace(tmp,path)
        fsync_directory(path.parent)
    finally:
        if os.path.exists(tmp):os.unlink(tmp)

def apply(root, ticket):
    require_no_editor()
    with lock(root) as folder:
        fresh=incoming(root,ticket["base"],ticket["target"],ticket["paths"])
        if fresh!=ticket:
            raise SyncError("plan stale; analyze again")
        if any(row["state"] not in ("READY","CURRENT") for row in fresh["files"]):
            raise SyncError("plan contains blocked/conflicting files; select only safe changes")
        ready=[row for row in fresh["files"] if row["state"]=="READY"]
        backup=folder/"backups"/uuid.uuid4().hex
        backup.mkdir(mode=0o700,parents=True)
        for row in ready:
            name=row["path"]
            path=safe_path(root,name)
            old=existing(path)
            if digest(old)!=row["before"]:raise SyncError("local file changed")
            dest=backup/name
            dest.parent.mkdir(parents=True,exist_ok=True)
            with dest.open("xb") as stream:
                stream.write(old);stream.flush();os.fsync(stream.fileno())
            if digest(dest.read_bytes())!=row["before"]:raise SyncError("backup verification failed")
            parent=dest.parent
            while parent!=backup:
                fsync_directory(parent)
                parent=parent.parent
        for parent in (backup,backup.parent,folder):
            fsync_directory(parent)
        require_no_editor()
        journal_path=folder/"pending-recovery.json"
        journal={"schema":1,"backup":backup.name,"files":[
            {"path":row["path"],"before":row["before"],"target":row["target"]}
            for row in ready
        ]}
        write_json_atomic(journal_path,journal)
        receipt_path=backup/"receipt.json"
        tmp_receipt=None
        journal_unlinked=False
        try:
            for row in ready:
                require_no_editor()
                name=row["path"]
                path=safe_path(root,name)
                old=existing(path)
                new=git_file(root,ticket["target"],name)
                if digest(old)!=row["before"] or digest(new)!=row["target"]:raise SyncError("stale plan")
                atomic(path,new)
                if digest(path.read_bytes())!=row["target"]:raise SyncError("readback mismatch")
            require_no_editor()
            for row in fresh["files"]:
                if digest(existing(safe_path(root,row["path"])))!=row["target"]:
                    raise SyncError("post-apply verified baseline mismatch")
            receipt={"status":"APPLIED","base":fresh["base"],"target":fresh["target"],
                     "files":ready,"verified_files":fresh["files"],"backup":str(backup)}
            fd,tmp_receipt=tempfile.mkstemp(prefix=".receipt-",dir=backup)
            with os.fdopen(fd,"w",encoding="utf-8") as stream:
                json.dump(receipt,stream,indent=2)
                stream.flush()
                os.fsync(stream.fileno())
            os.replace(tmp_receipt,receipt_path)
            tmp_receipt=None
            fsync_directory(backup)
            journal_path.unlink()
            journal_unlinked=True
            fsync_directory(folder)
            return receipt
        except BaseException as apply_error:
            if journal_unlinked:
                # A completed receipt and imported bytes are already durable.
                # Never roll them back after the only recovery journal was removed.
                raise SyncError("apply completed but journal cleanup durability uncertain; inspect receipt before retrying") from apply_error
            cleanup_errors=[]
            if tmp_receipt:
                try:
                    Path(tmp_receipt).unlink(missing_ok=True)
                except OSError as cleanup_error:
                    cleanup_errors.append(cleanup_error)
            try:
                receipt_path.unlink(missing_ok=True)
                fsync_directory(backup)
            except OSError as cleanup_error:
                cleanup_errors.append(cleanup_error)
            try:
                # Do not restore while Unity is active or overwrite concurrent edits.
                require_no_editor()
                for row in reversed(ready):
                    name=row["path"]
                    path=safe_path(root,name)
                    current=digest(existing(path))
                    if current==row["before"]:
                        continue
                    if current!=row["target"]:
                        raise SyncError("concurrent edit during rollback; inspect verified backup")
                    backup_data=verified_backup_file(backup,name,row["before"])
                    require_no_editor()
                    if digest(existing(path))!=row["target"]:
                        raise SyncError("concurrent edit during rollback; inspect verified backup")
                    atomic(path,backup_data)
                    if digest(existing(path))!=row["before"]:
                        raise SyncError("rollback readback mismatch")
                if cleanup_errors:
                    raise SyncError("receipt cleanup failed; recovery journal retained")
                journal_path.unlink(missing_ok=True)
                fsync_directory(folder)
            except BaseException as recovery_error:
                raise SyncError(
                    "apply failed; verified backup and recovery journal retained; close Unity and run recover"
                ) from recovery_error
            raise

def recover(root):
    require_no_editor()
    with lock(root,allow_pending_recovery=True) as folder:
        require_no_editor()
        journal_path=folder/"pending-recovery.json"
        if journal_path.is_symlink() or not journal_path.is_file():
            raise SyncError("no valid pending recovery journal")
        journal=json.loads(journal_path.read_text(encoding="utf-8"))
        backup_id=journal.get("backup")
        rows=journal.get("files")
        if (journal.get("schema")!=1 or not isinstance(backup_id,str) or
                not re.fullmatch(r"[0-9a-f]{32}",backup_id) or not isinstance(rows,list)):
            raise SyncError("invalid pending recovery journal")
        backups=folder/"backups"
        backup=backups/backup_id
        if backups.is_symlink() or backup.is_symlink() or not backup.is_dir():
            raise SyncError("pending recovery backup is missing or unsafe")
        if not backup.resolve().is_relative_to(backups.resolve()):
            raise SyncError("pending recovery backup escapes the sync directory")
        names=set()
        restore=[]
        for row in rows:
            if not isinstance(row,dict):
                raise SyncError("invalid pending recovery entry")
            name,before,target=row.get("path"),row.get("before"),row.get("target")
            if (not isinstance(name,str) or name in names or
                    not isinstance(before,str) or not re.fullmatch(r"[0-9a-f]{64}",before) or
                    not isinstance(target,str) or not re.fullmatch(r"[0-9a-f]{64}",target)):
                raise SyncError("invalid pending recovery entry")
            names.add(name)
            path=safe_path(root,name)
            current=digest(existing(path))
            if current==before:
                continue
            if current!=target:
                raise SyncError("local edit differs from both verified hashes; inspect before recovery")
            restore.append((row,path,verified_backup_file(backup,name,before)))
        for row,path,data in reversed(restore):
            require_no_editor()
            if digest(existing(path))!=row["target"]:
                raise SyncError("concurrent edit during recovery; verified backup retained")
            atomic(path,data)
            if digest(existing(path))!=row["before"]:
                raise SyncError("recovery readback mismatch")
        receipt=backup/"receipt.json"
        cleanup=[receipt,*backup.glob(".receipt-*")]
        for item in cleanup:
            if item.is_symlink():
                raise SyncError("unsafe receipt path blocks recovery")
            try:
                item.unlink(missing_ok=True)
            except OSError as cleanup_error:
                raise SyncError("receipt cleanup failed; recovery journal retained") from cleanup_error
        fsync_directory(backup)
        journal_path.unlink()
        fsync_directory(folder)
        return {"status":"RECOVERED","backup":backup_id,"files":[row["path"] for row in rows]}

def build_scoped_commit(root,fresh,title,folder):
    """Build the explicitly reviewed commit with an independent, real Git index."""
    ready=[row for row in fresh["files"] if row["state"]=="READY"]
    if not ready:raise SyncError("no selected changes")
    if any(row["state"] not in ("READY","CURRENT") for row in fresh["files"]):
        raise SyncError("blocked publication plan")
    if not 8<=len(title)<=120 or "\n" in title:raise SyncError("invalid PR title")
    with tempfile.TemporaryDirectory(dir=folder) as temp:
        env=clean_env({"GIT_INDEX_FILE":str(Path(temp)/"index")})
        git(root,"read-tree",fresh["base"],env=env)
        for row in ready:
            name=row["path"];data=existing(safe_path(root,name))
            if digest(data)!=row["local"]:raise SyncError("local file changed")
            reject_private_content(data)
            sha=git(root,"hash-object","-w","--stdin",data=data).stdout.decode().strip()
            git(root,"update-index","--add","--cacheinfo",f"100644,{sha},{name}",env=env)
        tree=text_with_env(root,env,"write-tree")
        if outgoing(root,fresh["base"],fresh["paths"])!=fresh:raise SyncError("publication plan changed")
        new=text(root,"commit-tree",tree,"-p",fresh["base"],"-m",title)
    actual=changed_paths(root,fresh["base"],new)
    if actual!={row["path"]:"M" for row in ready}:
        raise SyncError("isolated commit changed unselected paths")
    return new

def fsync_directory(path):
    directory_fd=os.open(path,os.O_RDONLY|getattr(os,"O_DIRECTORY",0))
    try:
        os.fsync(directory_fd)
    finally:
        os.close(directory_fd)

def publication_path(folder,ticket):
    directory=folder/"publications"
    existed=directory.exists()
    directory.mkdir(mode=0o700,exist_ok=True)
    if directory.is_symlink():raise SyncError("unsafe publication receipt directory")
    if not existed:
        fsync_directory(directory.parent)
    key=digest(json.dumps(ticket,sort_keys=True,separators=(",",":")).encode())
    path=directory/(key+".json")
    if path.is_symlink():raise SyncError("unsafe publication receipt")
    return path

def durable_publication(path,value,first=False):
    if first:
        with path.open("x",encoding="utf-8") as stream:
            json.dump(value,stream,indent=2);stream.flush();os.fsync(stream.fileno())
        fsync_directory(path.parent)
        return
    fd,temp=tempfile.mkstemp(prefix=".publication-",dir=path.parent)
    try:
        with os.fdopen(fd,"w",encoding="utf-8") as stream:
            json.dump(value,stream,indent=2);stream.flush();os.fsync(stream.fileno())
        os.replace(temp,path)
        fsync_directory(path.parent)
    finally:
        if os.path.exists(temp):os.unlink(temp)

def update_publication_receipt(path,value):
    try:durable_publication(path,value)
    except OSError:
        # External effects may already be visible. Retain the identity in
        # stdout and in the original durable pre-push record, never retry.
        value["receipt_write_error"]="inspect original publication receipt; do not retry"

def publish(root,ticket,title):
    # A user-confirmed, explicit allowlist only. No live index/HEAD/main mutation.
    with lock(root) as folder:
        publication=publication_path(folder,ticket)
        if publication.exists():
            prior=json.loads(publication.read_text(encoding="utf-8"))
            return {"status":"PLAN_ALREADY_ATTEMPTED","prior":prior,
                    "action":"inspect the existing branch and PR; never retry an uncertain push"}
        fetch(root)
        fresh=outgoing(root,ticket["base"],ticket["paths"])
        if fresh!=ticket or any(row["state"] not in ("READY","CURRENT") for row in fresh["files"]):
            raise SyncError("stale or blocked publication plan")
        new=build_scoped_commit(root,fresh,title,folder)
        branch="pallisade-sync/"+uuid.uuid4().hex[:16]
        origin_urls(root)
        ref="refs/heads/"+branch
        receipt={"status":"PUSH_PENDING","commit":new,"branch":branch,"base":fresh["base"]}
        durable_publication(publication,receipt,first=True)
        try:
            push_branch(root,new,branch)
        except (SyncError,OSError,subprocess.TimeoutExpired):
            pass # A timeout/failure can still have created the branch. Read it back.
        try:
            observed=text(root,"ls-remote","--heads","origin",ref).splitlines()
            confirmed=observed==[new+"\t"+ref]
        except (SyncError,OSError,subprocess.TimeoutExpired):
            confirmed=False
        if not confirmed:
            receipt["status"]="PUSH_UNCONFIRMED"
            update_publication_receipt(publication,receipt)
            return receipt
        receipt["status"]="BRANCH_PUSHED_PR_UNCONFIRMED"
        update_publication_receipt(publication,receipt)
        # A failed PR creation must not push again. The verified branch is already recorded.
        gh=shutil.which("gh") or str(Path.home()/".local/bin/gh")
        try:
            command([gh,"pr","create","--repo",ORIGIN,"--base","main","--head",branch,
                     "--draft","--title",title,"--body",
                     "Explicit Pallisade synchronization source selection. CI, reviews and native evidence pending."],root)
        except (SyncError,OSError,subprocess.TimeoutExpired):
            pass
        try:
            view=command([gh,"pr","view",branch,"--repo",ORIGIN,"--json","url,headRefOid,baseRefName,isDraft"],root)
            observed=json.loads(view.stdout)
            if (observed.get("headRefOid")==new and observed.get("baseRefName")=="main"
                    and observed.get("isDraft") is True
                    and str(observed.get("url","")).startswith("https://github.com/"+ORIGIN+"/pull/")):
                receipt.update(status="DRAFT_PR_VERIFIED",pr=observed["url"])
                update_publication_receipt(publication,receipt)
        except (SyncError,OSError,ValueError,subprocess.TimeoutExpired):
            pass
        return receipt

def text_with_env(root,env,*args):
    return git(root,*args,env=env).stdout.decode("utf-8").strip()

def write_result(path,value):
    fd,tmp=tempfile.mkstemp(prefix=".result-",dir=path.parent)
    try:
        with os.fdopen(fd,"w",encoding="utf-8") as stream:
            json.dump(value,stream,indent=2)
            stream.flush()
            os.fsync(stream.fileno())
        os.link(tmp,path)
        fsync_directory(path.parent)
    finally:
        Path(tmp).unlink(missing_ok=True)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo",required=True,type=Path)
    parser.add_argument("--result",type=Path)
    sub=parser.add_subparsers(dest="action",required=True)
    analyze=sub.add_parser("analyze")
    analyze.add_argument("--base")
    analyze.add_argument("--fetch",action="store_true")
    analyze.add_argument("--path",action="append")
    analyze.add_argument("--out",type=Path,required=True)
    apply_parser=sub.add_parser("apply")
    apply_parser.add_argument("--plan",type=Path,required=True)
    apply_parser.add_argument("--after-editor",type=int)
    prepare=sub.add_parser("prepare-pr")
    prepare.add_argument("--path",action="append",required=True)
    prepare.add_argument("--fetch",action="store_true")
    prepare.add_argument("--out",type=Path,required=True)
    publish_parser=sub.add_parser("publish-pr")
    publish_parser.add_argument("--plan",type=Path,required=True)
    publish_parser.add_argument("--title",required=True)
    sub.add_parser("recover")
    args=parser.parse_args()
    try:
        root=checked_repo(args.repo)
        if args.result and (args.result.exists() or args.result.is_symlink()):
            raise SyncError("result path already exists; choose an unused path before acting")
        if args.result:
            args.result.parent.mkdir(parents=True,exist_ok=True)
        if args.action=="recover":
            value=recover(root)
        elif args.action=="analyze":
            target=fetch(root) if args.fetch else main_head(root)
            value=incoming(root,args.base or text(root,"rev-parse","HEAD"),target,args.path)
        elif args.action=="prepare-pr":
            target=fetch(root) if args.fetch else main_head(root)
            value=outgoing(root,target,args.path)
        else:
            ticket=json.loads(args.plan.read_text(encoding="utf-8"))
            if ticket.get("repo")!=str(root):raise SyncError("wrong repository for plan")
            if args.action=="apply":
                if ticket.get("operation")!="incoming":raise SyncError("wrong operation")
                if args.after_editor:
                    until=time.monotonic()+1800
                    while Path("/proc",str(args.after_editor)).exists() and time.monotonic()<until:
                        time.sleep(2)
                value=apply(root,ticket)
            else:
                if ticket.get("operation")!="outgoing":raise SyncError("wrong operation")
                value=publish(root,ticket,args.title)
        if args.action in ("analyze","prepare-pr"):
            # Plan is kept outside Assets by the Editor window; never overwrite another receipt.
            args.out.parent.mkdir(parents=True,exist_ok=True)
            with args.out.open("x",encoding="utf-8") as f:json.dump(value,f,indent=2)
        result_write_failed=False
        if args.result:
            try:
                write_result(args.result,value)
            except OSError:
                # The operation may already have completed. Preserve its actual
                # identifiers on stdout, but fail explicitly so the Editor does not
                # treat a missing result file as a successful handoff.
                value["result_write_error"]="result file unavailable; inspect operation readback"
                result_write_failed=True
        print(json.dumps(value,indent=2))
        if result_write_failed:
            return 3
    except (SyncError,ValueError,KeyError,OSError,subprocess.TimeoutExpired) as exc:
        message="SYNC BLOCKED: "+(str(exc) if isinstance(exc,SyncError) else type(exc).__name__)
        if args.result and not args.result.exists():
            try:
                write_result(args.result,{"status":"BLOCKED","reason":message})
            except OSError:pass
        print(message,file=sys.stderr)
        return 2
    return 0

if __name__=="__main__":
    raise SystemExit(main())
