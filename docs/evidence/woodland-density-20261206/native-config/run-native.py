import subprocess,json,pathlib,os
p=pathlib.Path("/srv/ashen-source/woodland-density-readback-20261206/native-final-config")
args=["env","XDG_CONFIG_HOME="+str(p/"prefs"),"UNITY_NO_BANNER=1","LIBGL_ALWAYS_SOFTWARE=1","LP_NUM_THREADS=2","taskset","-c",",".join(str(x) for x in sorted(os.sched_getaffinity(0))[:2]),"xvfb-run","-a","--server-args=-screen 0 1280x800x24 -nolisten tcp","/var/lib/unityarpg/.local/bin/unity","test","/var/lib/unityarpg/workspaces/ashen-woodland-integration-20261206","--mode","PlayMode","--filter","AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests.ExpandedWoodlandCreaturesAppearAndSurviveReload;AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests.LegacyWoodlandCreaturesAppearAndSurviveColdReload","--output",str(p/"woodland-density.xml"),"--timeout","600","--format","json","--","-force-glcore"]
with (p/"cli.json").open("w") as o,(p/"cli.log").open("w") as e:
 r=subprocess.run(args,stdout=o,stderr=e)
(p/"exit.json").write_text(json.dumps({"exitCode":r.returncode}))

# Capture the actual imported config before restoring the isolated test copy.
import hashlib,difflib,xml.etree.ElementTree as ET,shutil
project=pathlib.Path("/var/lib/unityarpg/workspaces/ashen-woodland-integration-20261206")
before=json.loads((p/"source-before.json").read_text())
changes={}
for name,h in before["files"].items():
 actual=hashlib.sha256((project/name).read_bytes()).hexdigest()
 if actual!=h:changes[name]={"before":h,"after":actual}
settings=project/"ProjectSettings/ProjectSettings.asset"
original=subprocess.check_output(["git","-C",str(project),"show","HEAD:ProjectSettings/ProjectSettings.asset"])
original_lines=original.decode().splitlines();actual_lines=settings.read_text().splitlines()
fields=[]
for prefix,line in [(x[:2],x[2:]) for x in difflib.ndiff(original_lines,actual_lines) if x[:2] in ("- ","+ ")]:
 key,sep,value=line.strip().partition(":")
 fields.append({"operation":"remove" if prefix=="- " else "add","field":key,"had_separator":bool(sep),"value_empty":not value.strip(),"line_sha256":hashlib.sha256(line.encode()).hexdigest()})
report={"status":"completed","exitCode":r.returncode,"source_manifest_before_sha256":hashlib.sha256((p/"source-before.json").read_bytes()).hexdigest(),"tracked_changes_during_run":changes,"settings_changes":fields,"same_line_count":len(original_lines)==len(actual_lines),"source_files_unchanged":not(set(changes)-{"ProjectSettings/ProjectSettings.asset"})}
xml=p/"woodland-density.xml"
if xml.exists():
 root=ET.parse(xml).getroot();report["xml"]={"sha256":hashlib.sha256(xml.read_bytes()).hexdigest(),"attributes":root.attrib,"test_cases":[e.attrib for e in root.iter("test-case")]}
report["assemblies"]={str(f.relative_to(project)):hashlib.sha256(f.read_bytes()).hexdigest() for f in (project/"Library/ScriptAssemblies").glob("AreArpg*.dll")}
shutil.copy2(project/"Logs/Editor.log",p/"Editor.log");report["editor_log_sha256"]=hashlib.sha256((p/"Editor.log").read_bytes()).hexdigest()
report["runner_sha256"]=hashlib.sha256((p/"run-native.py").read_bytes()).hexdigest()
(p/"readback-before-restore.json").write_text(json.dumps(report,indent=2,sort_keys=True))
assert set(changes)<={"ProjectSettings/ProjectSettings.asset"},changes
assert {f["field"] for f in fields}<={"ps4NPTitleSecret","ps4Passcode","metroCertificatePassword"},fields
settings.write_bytes(original)
report["after_settings_restore_all_tracked_files_match_before"]=all(hashlib.sha256((project/n).read_bytes()).hexdigest()==h for n,h in before["files"].items())
(p/"readback.json").write_text(json.dumps(report,indent=2,sort_keys=True))
