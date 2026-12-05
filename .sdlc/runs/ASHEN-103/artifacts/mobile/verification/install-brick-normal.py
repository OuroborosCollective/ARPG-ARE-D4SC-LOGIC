from pathlib import Path
import fcntl, hashlib, json, os, re, shutil, struct, subprocess, tempfile
root=Path.cwd()
evidence=root/'.sdlc/runs/ASHEN-103/artifacts/mobile/verification'
source_record=Path('/var/lib/fab-archive/unreal-work/ashen-unity-goal/modernisierung/haunted-mansion/MOB-001-brick-quelle.json')
digest=lambda data:hashlib.sha256(data).hexdigest()
assert digest(source_record.read_bytes())=='50d08bd0bf37bef25c2ccf6f139bcc98d5086001519cda1fc66985f10c3c5f4d'
proof=json.loads(source_record.read_text())
source=Path(proof['mobilePath'])
dest=Path('Assets/PrivateArt/Ressourcenland/Mansion/Texturen/T_Bricks01_N.png')
def unity(code,timeout=140):
 command=['runuser','-u','unityarpg','--','/var/lib/unityarpg/.local/bin/unity','--json','command','--timeout',str(timeout),'--project-path',str(root),'--result-only','script','eval',code]
 result=subprocess.run(command,capture_output=True,text=True,timeout=timeout+35)
 if result.returncode:raise RuntimeError('Native Unity CLI '+str(result.returncode)+' '+(result.stdout+result.stderr)[:2000])
 return json.loads(result.stdout)
with Path('/var/lib/unityarpg/.local/share/are-arpg/serach-aschenvogt-spiel-20261202/einzelpruefung.lock').open('rb') as lock:
 fcntl.flock(lock,fcntl.LOCK_EX|fcntl.LOCK_NB)
 state=unity(Path('/var/lib/unityarpg/.local/share/are-arpg/serach-aschenvogt-spiel-20261202/laufender-prueflauf.cs').read_text(),40)
 assert state['pid']==2531327 and not any(state[x] for x in ('playing','editorPlaying','compile','refresh')),state
 contents=source.read_bytes()
 assert digest(contents)==proof['mobilePngSha256']=='05a4b3a826912ab6945c384cc8b43cddf480caa8a06920f5828c2b25324e22f1'
 assert struct.unpack('>IIBBBBB',contents[16:29])==(2048,2048,16,6,0,0,0)
 for f,want in proof['originalMaterialsSha256'].items(): assert digest(Path(f).read_bytes())==want,f
 if dest.exists():assert digest(dest.read_bytes())==proof['mobilePngSha256']
 else:
  assert not Path(str(dest)+'.meta').exists()
  with tempfile.NamedTemporaryFile(dir=evidence, prefix='brick-', suffix='.pending') as temp:
   temp.write(contents); temp.flush(); os.fsync(temp.fileno())
   sample=dest.with_name('T_Bricks03_B.png').stat()
   os.fchown(temp.fileno(),sample.st_uid,sample.st_gid); os.fchmod(temp.fileno(),sample.st_mode & 0o777)
   os.link(temp.name,dest)
 read=unity(Path('.sdlc/runs/ASHEN-103/artifacts/mobile/verification/brick-import.cs').read_text())
 assert read.get('pid')==2531327 and read.get('path')==str(dest) and re.fullmatch('[a-f0-9]{32}',read.get('guid','')),read
 assert read['normal'] and read['linear'] and read['flipGreen'] and not read['fromColor'],read
 assert (read['max'],read['width'],read['height'])==(2048,2048,2048),read
 meta=Path(str(dest)+'.meta')
 assert ('guid: '+read['guid']) in meta.read_text()
 owners=[]
 for directory in ('Assets','Packages'):
  for entry in Path(directory).rglob('*.meta'):
   with entry.open('rb') as handle:
    if ('guid: '+read['guid']).encode() in handle.read(1024):owners.append(str(entry))
 assert owners==[str(meta)],owners
 receipt=evidence/'brick-import-native.json'
 if receipt.exists(): assert json.loads(receipt.read_text())==read
 else:
  with receipt.open('x') as out:json.dump(read,out,indent=2);out.write('\n')
 print(json.dumps(read))
 print('MOBPIN',str(dest),digest(dest.read_bytes()));print('MOBPIN',str(meta),digest(meta.read_bytes()))
