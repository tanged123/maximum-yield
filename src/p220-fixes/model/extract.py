"""Reads the model and paint out of the mod's DLL: python extract.py <P220Primrose.dll>"""
import os,pickle,sys
import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
WORK=os.environ['P220_WORK']; dll=open(sys.argv[1],'rb').read()
e=UnityPy.load(dll[dll.find(b'UnityFS'):])
for o in e.objects:
    if o.type.name=='Texture2D' and o.read().m_Name.startswith('P220_skin'): o.read().image.save(f'{WORK}/{o.read().m_Name}.png',compress_level=1); by={o.path_id:o for o in e.objects}
def loc(t):
    q=t.m_LocalRotation;x,y,z,w=q.x,q.y,q.z,q.w
    r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    m=np.eye(4); s=t.m_LocalScale;p=t.m_LocalPosition
    m[:3,:3]=r*np.array([s.x,s.y,s.z]); m[:3,3]=[p.x,p.y,p.z]; return m
T={}
def world(pid):
    if pid not in T:
        t=by[pid].read(); f=t.m_Father.path_id
        g=t.m_GameObject.read(); m,pa,ac=(np.eye(4),'',True) if f==0 else world(f)
        T[pid]=(m@loc(t),pa+'/'+g.m_Name,ac and bool(g.m_IsActive))
    return T[pid]
out=[]
for o in e.objects:
    if o.type.name!='GameObject': continue
    g=o.read(); c={}
    for x in g.m_Component:
        p=x.component.path_id if hasattr(x,'component') else x[1].path_id
        if p in by: c[by[p].type.name]=by[p]
    if 'MeshFilter' not in c or 'MeshRenderer' not in c or 'Transform' not in c: continue
    mp=c['MeshFilter'].read().m_Mesh
    if mp.path_id not in by or mp.m_FileID: continue
    mesh=mp.read(); r=c['MeshRenderer'].read()
    h=MeshHandler(mesh); h.process()
    m,pa,ac=world(c['Transform'].path_id)
    mats=[by[k.path_id].read().m_Name if k.path_id in by else str(k.path_id) for k in r.m_Materials]
    v=np.array(h.m_Vertices,float).reshape(-1,3)
    out.append(dict(path=pa,m=m,active=ac and bool(r.m_Enabled),mesh=mesh.m_Name,v=v,n=np.array(h.m_Normals,float).reshape(len(v),-1)[:,:3] if h.m_Normals is not None and len(h.m_Normals) else None,
      uv=np.array(h.m_UV0,float).reshape(len(v),-1)[:,:2] if h.m_UV0 is not None and len(h.m_UV0) else None,tris=[np.array(t,int).reshape(-1,3) for t in h.get_triangles()],mats=mats,readable=mesh.m_IsReadable))
pickle.dump(out,open(WORK+'/geo.pkl','wb'))
