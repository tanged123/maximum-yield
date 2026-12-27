"""Reads the mod: python3 -I extract.py <Su25_Frogfoot_....nobp> <work folder>"""
import sys,pickle,numpy as np,UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
src,work=sys.argv[1:3]
e=UnityPy.load(open(src,'rb').read()); by={o.path_id:o for o in e.objects}
def loc(t):
    q=t.m_LocalRotation;x,y,z,w=q.x,q.y,q.z,q.w
    r=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    m=np.eye(4);s=t.m_LocalScale;p=t.m_LocalPosition;m[:3,:3]=r*np.array([s.x,s.y,s.z]);m[:3,3]=[p.x,p.y,p.z];return m
T={}
def world(pid):
    if pid not in T:
        t=by[pid].read();f=t.m_Father.path_id;g=t.m_GameObject.read()
        m,pa,ac=(np.eye(4),'',True) if f==0 or f not in by else world(f)
        T[pid]=(m@loc(t),pa+'/'+g.m_Name,ac and bool(g.m_IsActive))
    return T[pid]
nodes=[];out=[]
for o in e.objects:
    if o.type.name in('Transform','RectTransform'):
        t=o.read(); m,pa,ac=world(o.path_id); g=t.m_GameObject.read(); c=[]
        for x in g.m_Component:
            p=x.component.path_id if hasattr(x,'component') else x[1].path_id
            if p in by:
                q=by[p]; n=q.type.name
                if n=='MonoBehaviour':
                    try: n=q.read(check_read=False).m_Script.read().m_ClassName
                    except Exception as ex: n='MB?'
                c.append((n,p))
        nodes.append(dict(id=o.path_id,path=pa,m=m,active=ac,local=loc(t),comps=c,parent=t.m_Father.path_id))
        d=dict(c)
        if 'MeshFilter' in d and 'MeshRenderer' in d:
            mp=by[d['MeshFilter']].read().m_Mesh
            r=by[d['MeshRenderer']].read()
            if mp.path_id not in by or mp.m_FileID: continue
            mesh=mp.read(); h=MeshHandler(mesh);h.process(); v=np.array(h.m_Vertices,float).reshape(-1,3)
            mats=[by[k.path_id].read().m_Name if k.path_id in by else 'EXT%d:%d'%(k.m_FileID,k.path_id) for k in r.m_Materials]
            out.append(dict(path=pa,m=m,active=ac,enabled=bool(r.m_Enabled),mesh=mesh.m_Name,meshid=mp.path_id,v=v,n=np.array(h.m_Normals,float).reshape(len(v),-1)[:,:3] if h.m_Normals is not None and len(h.m_Normals) else None,uv=np.array(h.m_UV0,float).reshape(len(v),-1)[:,:2] if h.m_UV0 is not None and len(h.m_UV0) else None,tris=[np.array(t,int).reshape(-1,3) for t in h.get_triangles()],mats=mats,readable=mesh.m_IsReadable))
pickle.dump((nodes,out),open(work+'/su25.pkl','wb'))
for o in e.objects:
    if o.type.name=='Texture2D' and o.path_id==8128996352658589775: o.read().image.save(work+'/su_Default.png')
