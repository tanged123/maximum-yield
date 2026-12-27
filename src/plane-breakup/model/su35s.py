"""Cuts the hull, tail and wings of the Su-35S into the pieces that come off with the game's parts, and closes the open ends.

    python3 su35s.py <Su-35S_0.5.5.dll> <folder of the .bin files>    writes su35s.bin and torn.bin

Cuts are made in the aircraft's axes (x right, y up, z forward, in metres). A piece is written in the axes of the shape it was cut from."""
import os
import struct
import sys
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler
here=os.path.dirname(os.path.abspath(__file__))
sys.path+=[os.path.join(here,'../../../tools/breakup'),os.path.join(here,'../../courier-fixes/model')]
import etcpak
import pack
from cutting import *
# A cut is (axis, where, what lies below, what lies above); a name is the game's part. '' is the middle of the aircraft.
MIDDLE=(0,-.4,'gearbay_L',(0,.4,'','gearbay_R'))
INTAKES=(1,-.3,(0,.01,'intake_L','intake_R'),(0,-1.6,'wingRoot_L',(0,1.6,'','wingRoot_R')))
HULL=(2,-1.5,'fuselage_R',(2,1.2,MIDDLE,(2,2.6,INTAKES,(2,4.95,'fuselage_F',(2,9.15,'cockpit','nose')))))
REAR=(0,-.42,(1,.8,'engine_L','tail_L'),(0,.42,'tail',(1,.8,'engine_R','tail_R')))
def across(*parts):
    """a wing's three parts from its root out, on the left and on the right"""
    a,b,c=[(p+'_L',p+'_R') for p in parts]; return (0,-5.95,c[0],(0,-4.2,b[0],a[0])),(0,4.2,a[1],(0,5.95,b[1],c[1]))
WING=across('wing1','wing2','wingtip')
CUTS={'fuse':HULL,'tail':REAR,'wing_l':WING[0],'wing_r':WING[1],'slat_l':WING[0],'slat_r':WING[1]}
for name in ('flaperon','flaperon1'): CUTS|={name+'_l':(0,-4.2,'aileron_L','flap_L'),name+'_r':(0,4.2,'flap_R','aileron_R')}
KIND=12                         # the column that holds which of the shape's materials a point wears
def leaves(tree): return {tree} if isinstance(tree,str) else leaves(tree[2])|leaves(tree[3])
def shapes(file):
    """the visible shapes to cut: name, where it stands in the aircraft, points with everything on them, and faces"""
    d=open(file,'rb').read(); e=UnityPy.load(d[d.index(b'UnityFS\0'):]); by={o.path_id:o for o in e.objects}; known={}
    def place(i):
        if i not in known:
            t=by[i].read(); q=t.m_LocalRotation; x,y,z,w=q.x,q.y,q.z,q.w; s,p=t.m_LocalScale,t.m_LocalPosition; up=t.m_Father.path_id; m=np.eye(4)
            m[:3,:3]=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])*(s.x,s.y,s.z); m[:3,3]=p.x,p.y,p.z
            before,path=place(up) if up in by else (np.eye(4),''); known[i]=(before@m,path+'/'+t.m_GameObject.read().m_Name)
        return known[i]
    for o in e.objects:
        if o.type.name!='MeshFilter': continue
        f=o.read(); g=f.m_GameObject.read()
        if g.m_Name not in CUTS: continue
        m,path=place(next(c.component.path_id for c in g.m_Component if by[c.component.path_id].type.name=='Transform'))
        if not path.startswith('/Su35S/Su35S_Visual/'): continue
        h=MeshHandler(f.m_Mesh.read()); h.process(); q=np.zeros((h.m_VertexCount,13)); t=[np.array(k,int).reshape(-1,3) for k in h.get_triangles()]
        for k,a,n in ((0,h.m_Vertices,3),(3,h.m_Normals,3),(6,h.m_UV0,2),(8,h.m_Tangents,4)): q[:,k:k+n]=np.array(a,float).reshape(len(q),-1)[:,:n]
        own=[]              # each material gets points of its own, so that a point can say which it wears
        for k,faces in enumerate(t):
            u,i=np.unique(faces,return_inverse=True); v=q[u].copy(); v[:,KIND]=k; own.append((v,i.reshape(-1,3)))
        yield g.m_Name,m,*joined(own)
def moved(q,m):
    """a shape in other axes; m only turns and moves"""
    q=q.copy(); q[:,:3]=q[:,:3]@m[:3,:3].T+m[:3,3]; q[:,3:6]=q[:,3:6]@m[:3,:3].T; q[:,8:11]=q[:,8:11]@m[:3,:3].T; return q
def cut(q,t,caps,tree,seed,done):
    """goes down the cuts; caps are the closed ends so far, each with the parts that hide it"""
    if isinstance(tree,str):
        got=done.setdefault(tree,([],[])); got[0].append((q,t)); got[1].extend(caps); return
    axis,at,low,high=tree; q,t=refine(q,t,axis,at,.16); q,below,above,line=split(q,t,axis,at); sides=([],[]); also=[np.empty((0,2,3))]
    for v,f,behind in caps:
        v,a,b,l=split(v,f,axis,at,False); also.append(v[l][:,:,:3]); sides[0].append((v,a,behind)); sides[1].append((v,b,behind))
    for k,(tree,faces,other,side) in enumerate(((low,below,high,-1),(high,above,low,1))):
        end=torn(q[:,:3],line,axis,at,side,(seed*2+k)%2**32,np.concatenate(also)) if len(line) else None
        if end: v,n,uv,f,area=end; print('  closed %.2f square metres at %s %.2f'%(area,'xyz'[axis],at)); sides[k].append((np.concatenate([v,n,uv],1),f,leaves(other)))
        cut(q,faces,[c for c in sides[k] if len(c[1])],tree,seed*2+k+1,done)
def joined(parts):
    """several (points, faces) as one, without the points no face uses"""
    at=np.cumsum([0]+[len(q) for q,_ in parts]); q=np.concatenate([q for q,_ in parts]); t=np.concatenate([f+a for (_,f),a in zip(parts,at)]); u,i=np.unique(t,return_inverse=True); return q[u],i.reshape(-1,3)
def pieces(file):
    """(shape it was cut from, the game's part, the parts that hide it or None if it is skin, points, faces of each material)"""
    for number,(name,m,q,t) in enumerate(sorted(shapes(file),key=lambda s:s[0])):
        assert np.allclose(m[:3,:3]@m[:3,:3].T,np.eye(3),atol=1e-4) and np.linalg.det(m[:3,:3])>0,name+' is stretched or mirrored'
        done={}; cut(moved(q,m),t,[],CUTS[name],number*100+1,done); back=np.linalg.inv(m)
        for part,(skins,caps) in done.items():
            skins=[s for s in skins if len(s[1])]
            if skins: v,f=joined(skins); kind=np.round(v[f[:,0],KIND]).astype(int); yield name,part,None,moved(v,back),[f[kind==k] for k in range(kind.max()+1)]
            if caps:
                v,f=joined([c[:2] for c in caps]); full=np.zeros((len(v),13)); full[:,:8]=v; full[:,6:8]-=np.floor(v[:,6:8].min(0)); full[:,11]=1
                yield name,part,sorted(set().union(*(c[2] for c in caps))-{part}),moved(full,back),[f]
def written(made):
    text=lambda s: struct.pack('<B',len(s))+s.encode(); small=lambda a: np.round(np.clip(a,-1,1)*32767).astype('<i2').tobytes(); unit=lambda a: a/np.maximum(np.linalg.norm(a,axis=1,keepdims=True),1e-9)
    d=struct.pack('<H',len(made))
    for name,part,hiding,q,faces in made:
        d+=text(name)+text(part)+struct.pack('<B',hiding is None)+text(','.join(hiding or []))+struct.pack('<i',len(q))
        d+=q[:,:3].astype('<f4').tobytes()+small(unit(q[:,3:6]))+q[:,6:8].astype('<f4').tobytes()+small(np.concatenate([unit(q[:,8:11]),np.where(q[:,11:12]<0,-1.,1.)],1))+struct.pack('<B',len(faces))
        for f in faces: d+=struct.pack('<i',f.size)+f.astype('<i4').tobytes()
    return d
def picture(image):
    d=b''; image=image.transpose(Image.FLIP_TOP_BOTTOM); w=image.width
    while w>=1:
        a=np.asarray(image.resize((w,w),Image.BOX)); a=a if w>=4 else np.tile(a[:1,:1],(4,4,1)); d+=etcpak.compress_bc7(np.ascontiguousarray(a).tobytes(),max(w,4),max(w,4),None); w//=2
    return struct.pack('<HI',image.width,len(d))+d
if __name__=='__main__':
    made=list(pieces(sys.argv[1])); folder=sys.argv[2]
    for name,part,hiding,q,faces in made: print('%-12s %-11s %-6s %6d faces'%(name,part or 'the middle','skin' if hiding is None else 'inside',sum(map(len,faces))))
    pack.write(os.path.join(folder,'su35s.bin'),written(made)); pack.write(os.path.join(folder,'torn.bin'),picture(metal()))
