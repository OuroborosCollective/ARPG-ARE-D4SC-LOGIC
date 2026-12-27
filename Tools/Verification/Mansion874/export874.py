import bpy,sys,os,hashlib
from pathlib import Path
p=Path(os.environ['M'])/'authoring/Exterior873-v6.blend'
assert hashlib.sha256(p.read_bytes()).hexdigest()=='d5fa447c1382fa10da7b5b2857929a52bd950a7ed475c8fe2b1a6f222a5cb248'
bpy.ops.wm.open_mainfile(filepath=str(p),load_ui=False,use_scripts=False)
import struct, collections, math
D=Path(os.environ['D']); M=Path(os.environ['M'])
f=(M/'authoring/v6-detail.bytes').open('rb')
def num():return struct.unpack('<I',f.read(4))[0]
assert f.read(4)==b'OWP1' and num()==62
out=bytearray(b'V6UV')
for i in range(62):
 name=f.read(num()).decode(); nv=num();nt=num()
 pos=f.read(12*nv);idx=f.read(12*nt)
 if i<59:continue
 assert name in ['SM_Door02_D_LOD0','SM_Door02_E_LOD0','SM_DoorStep02_LOD0']
 o=bpy.data.objects[name];m=o.data;m.calc_loop_triangles()
 assert nv==len(m.vertices) and nt==len(m.loop_triangles)
 pbytes=bytearray()
 for v in m.vertices:
  p=o.matrix_world@v.co; pbytes+=struct.pack('<fff',p.x,p.z,p.y)
 assert bytes(pbytes)==pos
 tbytes=bytearray()
 nmat=o.matrix_world.to_3x3().inverted().transposed()
 out+=struct.pack('<I',nt)
 for tri in m.loop_triangles:
  for order in (0,2,1):
   vi=tri.vertices[order];loop=tri.loops[order]
   tbytes+=struct.pack('<I',vi)
   norm=(nmat@m.corner_normals[loop].vector).normalized()
   uv=m.uv_layers[0].data[loop].uv
   vals=[norm.x,norm.z,norm.y,uv.x,uv.y]
   assert all(map(math.isfinite,vals)) and norm.length>.99
   out+=pbytes[12*vi:12*vi+12]+struct.pack('<fffff',*vals)
 assert tbytes==idx
 print('verified all positions, triangle indices, corner normals and UV0',name,nv,nt)
assert not f.read()
print('geometry',len(out),hashlib.sha256(out).hexdigest())
(D/'v6-portal-uv.bytes').write_bytes(out)
