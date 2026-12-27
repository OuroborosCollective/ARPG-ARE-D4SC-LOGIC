from pathlib import Path
import numpy as np, os, hashlib, struct,sys, json
d=Path(os.environ['D']);m=Path(os.environ['M'])
rows=(d/'branches.log').read_text().splitlines()
assert rows[0]=='radius 450' and rows[-1]=='PASS steps 2546 reloads 161 alternates 10'
r=.45
f=m/'authoring/v6-detail.bytes'
assert hashlib.sha256(f.read_bytes()).hexdigest()=='662c670e97bc1bd5f750a56e8df78937d68ab0b760ab1c646d5532b4d45c1ef7'
src=f.open('rb')
def num():return struct.unpack('<I',src.read(4))[0]
assert src.read(4)==b'OWP1' and num()==62
meshes={}
for i in range(62):
 name=src.read(num()).decode(); nv=num();nt=num()
 vertices=np.frombuffer(src.read(nv*12),dtype='<f4').reshape(-1,3).astype(float)
 triangles=np.frombuffer(src.read(nt*12),dtype='<u4').reshape(-1,3)
 if i>=58:
  meshes[name]=vertices[triangles]
  print(name,nt,np.round(vertices.min(0),4),np.round(vertices.max(0),4))
assert not src.read()
def slice_segments(tri,y):
 a=tri;b=tri[:,[1,2,0]]
 mask=(a[:,:,1]<=y)!=(b[:,:,1]<=y)
 assert set(mask.sum(1))<={0,2}
 p,q=a[mask],b[mask]
 return (p+(q-p)*((y-p[:,1])/(q[:,1]-p[:,1]))[:,None])[:,[0,2]].reshape(-1,2,2)
def distance(p,segments):
 if len(segments)==0:return 100.
 a=segments[:,0];s=segments[:,1]-a
 f=np.sum((p-a)*s,axis=1)/np.maximum(1e-18,np.sum(s*s,axis=1))
 return float(np.linalg.norm(a+s*np.clip(f,0,1)[:,None]-p,axis=1).min())
heights=[.20,1.,1.70]
parts={k:[slice_segments(v,22.069+h) for h in heights] for k,v in meshes.items()}
leaves=[k for k in parts if k.startswith('SM_Door02_')]
assert len(leaves)==2
frame=[k for k in parts if k not in leaves]
hits=[];pred=[];closed=[];frames=[];outside=[];near={}
vs=(d/'policy.txt').read_text().splitlines()
assert sum(not s.startswith('alternate ') for s in rows[1:-1])==161
assert sum(s.startswith('alternate ') for s in rows[1:-1])==10
assert len(vs)==len(rows)-2 and set(vs)=={'closed','open'}
allv=np.concatenate([meshes[k].reshape(-1,3) for k in leaves])[:,[0,2]]
lo=np.floor(allv.min(axis=0)*1000).astype(int); hi=np.ceil(allv.max(axis=0)*1000).astype(int)
print('Leaf bounds',lo,hi)
assert tuple(lo)==(672993,261598) and tuple(hi)==(675297,262215)
for row,view in zip(rows[1:-1],vs):
 name,x,y,z,house,roof,toggle=row.split()
 p=np.array([int(x),int(z)])*.001

 hv=house=='True'
 vals={k:[distance(p,v) for v in vv] for k,vv in parts.items()}
 dist=min(min(vals[k]) for k in leaves)
 frame_d=min(min(vals[k]) for k in frame)
 if frame_d<r:frames.append((name,x,z,round(frame_d,5)))
 show=view=='closed'
 if hv:assert not show
 if name=='alternate':assert show==(dist>r)
 if name=='alternate':print('reloaded exit',x,z,'leaf distance mm',round(dist*1000,3),'can toggle',toggle)
 if not hv and name!='alternate':outside.append(show)
 if show and dist<r:hits.append((name,x,z,round(dist,6)))
 if not hv and dist<r:near[(x,z)]=round(dist,6)
 if show:closed.append(dist)
 pred.append([name,int(x),int(z),hv,show,dist,frame_d])
print('samples',len(pred),'exterior closed',sum(outside),'of',len(outside),'min closed',min(closed),'min frame',min(t[-1] for t in pred))
print('reloaded positions requiring clearance',near,'door intersections',hits,'frame intersections',frames[:6])
assert not hits,'visible door intersects the 450 mm player radius'
assert not frames,'frame intersects the player radius'
assert len(outside)==137 and all(outside)
assert len(pred)==171 and len(near)==1
print('PASS visibility and player volume at the three sampled heights')
