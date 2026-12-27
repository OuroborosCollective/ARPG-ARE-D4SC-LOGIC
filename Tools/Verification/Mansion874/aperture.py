from pathlib import Path
import hashlib,struct,os,numpy as np
D=Path(os.environ['D']); M=Path(os.environ['M'])/'authoring'
def pin(f,h):
 assert hashlib.sha256(f.read_bytes()).hexdigest()==h,f
 return f
points=pin(M/'ExteriorProbes.bytes','e4127db4eb3134e983c1773f3e6dcf4e4796fd274ecd36a0f4f5bad341d8ed34')
s=points.read_bytes()
assert struct.unpack_from('<I',s,0)[0]==3674
rays=np.frombuffer(s,dtype='<f4',offset=4+3674*12).reshape(1215,2,3).astype(float)
assert np.all(abs(np.linalg.norm(rays[:,1]-rays[:,0],axis=1)-2.4)<.001)
def load(f,hash):
 with pin(f,hash).open('rb') as r:
  def n():return struct.unpack('<I',r.read(4))[0]
  assert r.read(4)==b'OWP1' and n()==62
  pick={}
  for i in range(62):
   name=r.read(n()).decode('utf-8')
   a,b=n(),n()
   v=np.frombuffer(r.read(a*12),dtype='<f4').reshape(-1,3).astype(float)
   t=np.frombuffer(r.read(b*12),dtype='<u4').reshape(-1,3)
   if i>=58:pick[name]=v[t]
  assert not r.read()
  return pick
old=load(D/'control-v4.bytes','d957a5e7f359dafd2f75fe1670913ee44cbaf691d42ee0c12d67656bce0cd29a')
new=load(M/'v6-detail.bytes','662c670e97bc1bd5f750a56e8df78937d68ab0b760ab1c646d5532b4d45c1ef7')
assert old.keys()==new.keys() and len(old)==4
for k in old: assert np.array_equal(old[k],new[k]) != k.startswith('SM_Door02_')
def count(tris):
 a,b,c=tris.transpose(1,0,2);e=b-a;f=c-a
 lo=tris.min(1);hi=tris.max(1);blocked=[]
 for start,end in rays:
  d=end-start
  select=(np.maximum(start,end)>=lo).all(1)&(np.minimum(start,end)<=hi).all(1)
  v=e[select];w=f[select];cross=np.cross(d,w);det=np.sum(v*cross,axis=1)
  delta=start-a[select];side=np.cross(delta,v)
  safe=np.where(np.abs(det)>1e-12,det,1.)
  u=np.sum(delta*cross,axis=1)/safe;z=np.sum(d*side,axis=1)/safe;t=np.sum(side*w,axis=1)/safe
  ok=(abs(det)>1e-12)&(u>=0)&(z>=0)&(u+z<=1)&(t>=0)&(t<=1)
  blocked.append(bool(ok.any()))
 return sum(blocked)
for tag,g,expect in [('V4',old,1188),('V6',new,1215)]:
 frame=np.concatenate([t for name,t in g.items() if not name.startswith('SM_Door02_')])
 leaves=np.concatenate([t for name,t in g.items() if name.startswith('SM_Door02_')])
 before=count(frame); closed=count(leaves)
 print(tag,'frame only blocked',before,'door blocked',closed,'open',1215-closed)
 assert before==0 and closed==expect,(tag,before,closed)
print('PASS independent double-sided triangle checks')
