from pathlib import Path
import base64, hashlib, json, shutil, zipfile, xml.etree.ElementTree as ET
from datetime import datetime
root=Path('/var/lib/fab-archive/unreal-work/ashen-unity-goal/modernisierung/haunted-mansion')
out=Path('.sdlc/runs/ASHEN-103/artifacts/mobile/verification')
record=json.loads((root/'recovery-backup.json').read_text())
digest=lambda b:hashlib.sha256(b).hexdigest()
archive=Path(record['archive'])
assert digest(archive.read_bytes())==record['archive_sha256']
files=['Assets/PrivateArt/Ressourcenland/Mansion/Materialien/MI_Bricks_External_Wall.mat','Assets/PrivateArt/Ressourcenland/Mansion/Materialien/MI_Bricks_External_BaseWall.mat']
with zipfile.ZipFile(archive) as z:
 for name in files:
  matches=[x for x in z.namelist() if x.endswith(name)]
  assert len(matches)==1,(name,matches)
  assert digest(z.read(matches[0]))==digest(Path(name).read_bytes())
  print('verified_zip_original',name,digest(z.read(matches[0])))
print('archive_sha256',record['archive_sha256'])
for label in ['ashen103-mob001-village-red-retry1','ashen103-mob001-mansion-red','ashen103-mob001-mansion-green1','ashen103-mob001-mansion-green2','ashen103-mob001-wildwood-green']:
 xml=Path('/var/lib/unityarpg/.local/share/are-arpg/serach-aschenvogt-spiel-20261202')/(label+'.xml')
 dst=out/(label+'.xml')
 data=xml.read_bytes()
 if dst.exists(): assert dst.read_bytes()==data
 else:
  with dst.open('xb') as f:f.write(data)
 tree=ET.fromstring(data)
 print(label,tree.get('result'),tree.get('duration'),digest(data))
for name in ['spielkamera','vorplatz-augensicht','vorplatz-ohne-eingang']:
 src=Path('/tmp/OuroborosCollective/ARE Ashen Crypt/AshenCryptMansion')/(name+'.jpg')
 assert src.stat().st_mtime>=Path('/var/lib/unityarpg/.local/share/are-arpg/serach-aschenvogt-spiel-20261202/ashen103-mob001-mansion-green2.auftrag').stat().st_mtime
 b=src.read_bytes(); dst=out/(name+'-vor-ziegelnormalen.jpg')
 if dst.exists():assert dst.read_bytes()==b
 else:
  with dst.open('xb') as f:f.write(b)
 print(dst.name,len(b),digest(b))
