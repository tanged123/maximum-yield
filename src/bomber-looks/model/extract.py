import os
WORK=os.environ['LOOKS_WORK']
import os,pickle,sys
import numpy as np, UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
src,out=sys.argv[1:3]; other=sys.argv[3] if len(sys.argv)>3 else None; os.makedirs(out,exist_ok=True)
d=open(src,'rb').read(); e=UnityPy.load(d[d.find(b'UnityFS\0'):]); by={o.path_id:o for o in e.objects}
ob={}
if other:
    dd=open(other,'rb').read(); e2=UnityPy.load(dd[dd.find(b'UnityFS\0'):]); ob={o.path_id:o for o in e2.objects}
def loc(t):
    q=t.m_LocalRotation;x,y,z,w=q.x,q.y,q.z,q.w
    r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    m=np.eye(4);s=t.m_LocalScale;p=t.m_LocalPosition;m[:3,:3]=r*np.array([s.x,s.y,s.z]);m[:3,3]=[p.x,p.y,p.z];return m
T={}
def world(pid):
    if pid not in T:
        t=by[pid].read();f=t.m_Father.path_id;g=t.m_GameObject.read();m,pa,ac=(np.eye(4),'',True) if f==0 else world(f)
        T[pid]=(m@loc(t),pa+'/'+g.m_Name,ac and bool(g.m_IsActive))
    return T[pid]
geo=[];mc={}
for o in e.objects:
    if o.type.name!='GameObject':continue
    g=o.read();c={}
    for x in g.m_Component:
        p=x.component.path_id if hasattr(x,'component') else x[1].path_id
        if p in by:c[by[p].type.name]=by[p]
    rk='MeshRenderer' if 'MeshRenderer' in c else 'SkinnedMeshRenderer' if 'SkinnedMeshRenderer' in c else None
    if not rk or 'Transform' not in c:continue
    r=c[rk].read(); mp=r.m_Mesh if rk[0]=='S' else c['MeshFilter'].read().m_Mesh if 'MeshFilter' in c else None
    if mp is None: continue
    src_=by if not mp.m_FileID else ob if mp.m_FileID==2 else {}
    if mp.path_id not in src_: continue
    if mp.path_id not in mc:
        me=src_[mp.path_id].read();h=MeshHandler(me);h.process();v=np.array(h.m_Vertices,float).reshape(-1,3);A=lambda a,k:np.array(a,float).reshape(len(v),-1)[:,:k] if a is not None and len(a) else None
        mc[mp.path_id]=dict(mesh=me.m_Name,v=v,n=A(h.m_Normals,3),uv=A(h.m_UV0,2),uv2=A(h.m_UV1,2),tan=A(h.m_Tangents,4),tris=[np.array(t,int).reshape(-1,3) for t in h.get_triangles()],readable=me.m_IsReadable)
    m,pa,ac=world(c['Transform'].path_id)
    geo.append(dict(mc[mp.path_id],path=pa,m=m,active=ac and bool(r.m_Enabled),skinned=rk[0]=='S',mats=[by[k.path_id].read().m_Name if k.path_id in by and not k.m_FileID else ob[k.path_id].read().m_Name if k.path_id in ob else 'ext%d'%k.path_id for k in r.m_Materials]))
pickle.dump(geo,open(out+'/geo.pkl','wb'))
for o in e.objects:
    if o.type.name=='Texture2D':
        t=o.read()
        if t.m_Width>=1024 and not os.path.exists(f'{out}/{t.m_Name}.png'): t.image.save(f'{out}/{t.m_Name}.png',compress_level=1); print(t.m_Name,t.m_Width,t.m_TextureFormat)
