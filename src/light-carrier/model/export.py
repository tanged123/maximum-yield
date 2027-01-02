"""Writes carrier.bin: the hull of the game's Cursor in our paint, with our shapes on it. Contains the game's meshes, so it stays private.
    python3 export.py <folder of van.pkl and van_c.pkl> <folder for carrier.bin>
The two .pkl files hold the game's prefabs, meshes and vertex colours as read out of its resources."""
import gzip, os, pickle, struct, sys
import numpy as np
import bpy  # brings mathutils
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from shapes import *
SEA=-6.0    # below it the hull is black, and red further down
SHIP="SmallCarrier1"
# The Cursor's own plating and deck carry its baked shade on a second sheet, which our shapes have no place on. The plain ones have none; shade() stands in for it.
PAINTS={"SmallCarrier1_plating":PLATE,"SmallCarrier1_deck":DECK}
GONE=("bridge","radar")     # the island in their place is ours
FAR="LOD"

def repaint(w,c,t,name):
    i=np.unique(t); q=c[i,:3]; red=(q[:,0]>.25)&(q[:,1]<.02)
    if name==PLATE: q[~red]=HULL; q[red]=(.36,.045,.04)
    elif name==DECK: q[:]=DK
    c[i,:3]=q

def waterline(rows,t):
    """splits the plating's triangles at the sea's height, so that the black reaches up to one line. rows: place, normal, uv, colour"""
    keep,new=[],[]
    for tri in t:
        if rows[tri,1].min()>=SEA or rows[tri,9].max()<.1: keep.append(tri); continue
        F=list(rows[tri])
        for side in(1,-1):
            o=[]
            for a,b in zip(F,F[1:]+F[:1]):
                ya,yb=(a[1]-SEA)*side,(b[1]-SEA)*side
                if ya>=0: o.append(a)
                if ya*yb<0: o.append(a+(b-a)*ya/(ya-yb))
            if len(o)<3: continue
            o=np.array(o)
            if side<0: o[:,8:11]=(.045,.048,.052)
            new+=[o[[0,j,j+1]] for j in range(1,len(o)-1)]
    return np.array(keep,int).reshape(-1,3),np.concatenate(new) if new else np.zeros((0,12))

def shade(rows,tree,rays):
    """how much sky each point sees, as the game's pictures of it would show"""
    out=np.empty(len(rows))
    for i,r in enumerate(rows):
        n=r[3:6]; d=rays+n*1.02; d/=np.linalg.norm(d,axis=1,keepdims=True); at=Vector(r[12:15]+n*.05)
        out[i]=np.mean([tree.ray_cast(at,Vector(k),9.0)[0] is None for k in d])
    return .45+.55*out

def main(source,target):
    data=pickle.load(open(os.path.join(source,"van.pkl"),"rb")); colours=pickle.load(open(os.path.join(source,"van_c.pkl"),"rb"))
    near,far,objects={},{},{}
    for l in data["P"][SHIP][0]:
        name=l["path"].split("/")[-1]; g=data["G"][l["mesh"]]; short=name.replace("smallCarrier1_","")
        if name=="lights_external": near[name]=(l,g); objects[name]=name; continue
        if l["lod"]==1: far[l["path"]]=(l,g)
        elif l["lod"]==0 and l["on"] or short=="elevator": short={SHIP:"","hull_RRL":"elevator1"}.get(short,short); near[short]=(l,g); objects[short]=name
    ours={}
    for m,c,p,v,n,uv,inside in faces(): ours.setdefault(part_of(p,v),[]).append((m,c,p,v,n,uv,inside))
    missing=set(ours)-set(near); assert not missing,missing
    sheets={}
    for name,(l,g) in near.items():
        M=l["M"]; c=colours[l["mesh"]].astype("f4").copy(); w=g["v"]@M[:3,:3].T+M[:3,3]; n=g["n"][:,:3]@np.linalg.inv(M[:3,:3]); n/=np.linalg.norm(n,axis=1,keepdims=True)
        by={}
        mats=[data["M"][k]["name"] for k in l["mats"]]
        drop=(w[:,0]<-8)&(w[:,2]>18)&(w[:,1]>4.6) if name=="lights_external" else np.zeros(len(w),bool)
        rows=np.c_[w,n,g["uv"][:,:2],c]
        for k,t in enumerate(g["t"]):
            if not len(t) or name in GONE: continue
            t=t[~drop[t].any(1)]; paint=PAINTS.get(mats[min(k,len(mats)-1)],mats[min(k,len(mats)-1)])
            repaint(w,rows[:,8:],t,paint); extra=np.zeros((0,12))
            if paint==PLATE: t,extra=waterline(rows,t)
            r=np.concatenate([rows[t].reshape(-1,12),extra]); by.setdefault(paint,[]).append(np.c_[r,r[:,:3]])
        for m,col,p,v,no,uv,inside in ours.get(name,[]): by.setdefault(m,[]).append(np.c_[v,no,uv,np.tile((*col,1),(3,1)),inside])
        sheets[name]=(M,{m:np.concatenate(r) for m,r in by.items()})
    # the game's faces and ours have to turn the same way
    for name,(M,by) in sheets.items():
        for m,r in by.items():
            q=r.reshape(-1,3,15); cross=np.cross(q[:,1,:3]-q[:,0,:3],q[:,2,:3]-q[:,0,:3]); wrong=((cross*q[:,:,3:6].mean(1)).sum(1)<0); print(f"{name or 'hull':16}{m:16}{len(q):6} faces, {wrong.mean():.0%} turned")
    solid=np.concatenate([r[:,:3] for name,(M,by) in sheets.items() if name!="lights_external" for r in by.values()]); tree=BVHTree.FromPolygons(solid.tolist(),np.arange(len(solid)).reshape(-1,3).tolist())
    g=np.random.default_rng(1).normal(size=(40,3)); rays=g/np.linalg.norm(g,axis=1,keepdims=True)
    out=[]
    for name,(M,by) in sheets.items():
        back=np.linalg.inv(M); V,T=[],[]; base=0
        # the game shows damage on the first material only
        for m,r in sorted(by.items(),key=lambda x:x[0]!=PLATE):
            u,i=np.unique(np.round(r,5),axis=0,return_inverse=True); u=u.copy()
            if m in(PLATE,DECK): u[:,8:11]*=shade(u,tree,rays)[:,None]
            u=u[:,:12]
            u[:,:3]=u[:,:3]@back[:3,:3].T+back[:3,3]; u[:,3:6]=u[:,3:6]@M[:3,:3]; V.append(u); T.append((m,i.reshape(-1)+base)); base+=len(u)
        out.append((objects[name],0,np.concatenate(V),T))
    # from afar: the game's simple hull, and our large shapes on it
    for path,(l,g) in far.items():
        host=path.split("/")[-2]; name=next((k for k,v in objects.items() if v==host),None)
        if name is None: continue    # the lift's far shape hangs on a hidden one
        big=[(v,n,uv) for m,c,p,v,n,uv,_ in ours.get(name,[]) if m in(PLATE,DECK) and np.sort(np.ptp(p.v,axis=0))[1]>1.5]
        if not big: continue
        M=l["M"]; back=np.linalg.inv(M); r=np.concatenate([np.c_[v@back[:3,:3].T+back[:3,3],n@M[:3,:3],uv,np.ones((3,4))] for v,n,uv in big])
        if name not in GONE: t=np.concatenate(g["t"]).reshape(-1); r=np.concatenate([np.c_[g["v"],g["n"][:,:3],g["uv"][:,:2],np.ones((len(g["v"]),4))][t],r])
        u,i=np.unique(np.round(r,5),axis=0,return_inverse=True); out.append((path.split("/")[-1],1,u,[(FAR,i.reshape(-1))]))
    blocks=[]
    for name,corners in solids():
        p=hull(corners); back=np.linalg.inv(sheets[name][0]); blocks.append((objects[name],p.v@back[:3,:3].T+back[:3,3],[x for f in p.f for i in range(1,len(f)-1) for x in(f[0],f[i],f[i+1])]))
    text=lambda s:struct.pack("<B",len(s))+s.encode(); b=[b"CARRIER1",struct.pack("<i",len(out))]
    for name,distant,v,T in out:
        b+=[text(name),struct.pack("<Bi",distant,len(v)),v[:,:8].astype("<f4").tobytes(),np.clip(v[:,8:]*255+.5,0,255).astype("u1").tobytes(),struct.pack("<B",len(T))]
        for m,i in T: b+=[text(m),struct.pack("<i",len(i)),i.astype("<i4").tobytes()]
    b.append(struct.pack("<i",len(blocks)))
    for name,v,i in blocks: b+=[text(name),struct.pack("<i",len(v)),np.asarray(v,"<f4").tobytes(),struct.pack("<i",len(i)),np.asarray(i,"<i4").tobytes()]
    raw=b"".join(b); path=os.path.join(target,"carrier.bin"); open(path,"wb").write(gzip.compress(raw,9,mtime=0))
    print(sum(len(v) for _,d,v,_ in out),"points,",sum(len(i)//3 for _,d,_,T in out for _,i in T),"triangles,",len(raw)//1024,"KB,",os.path.getsize(path)//1024,"packed")
if __name__=="__main__": main(*sys.argv[1:])
