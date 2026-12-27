"""The mod's hull faces lie there twice, one looking in and one out. Finds the outer ones, by where a ray can leave."""
import bpy
from common import *
from mathutils.bvhtree import BVHTree
from mathutils import Vector
V=[];F=[];b=0
for x in O:
    w=world(x)
    for t in x['tris']:
        if len(t): F.append(t+b)
    V.append(w); b+=len(w)
V=np.concatenate(V);F=np.concatenate(F); T=BVHTree.FromPolygons(V.tolist(),F.tolist())
rng=np.random.default_rng(1); R=rng.normal(size=(14,3)); R/=np.linalg.norm(R,axis=1)[:,None]
out={}
for x in O:
    w=world(x);N=nrm(x); r=[]
    for t in x['tris']:
        k=np.ones(len(t),bool)
        if len(t):
            h=np.sort(np.round(w[t]*500).astype(np.int64)@np.array([73856093,19349663,83492791]),1)
            _,inv,c=np.unique(h,axis=0,return_inverse=True,return_counts=True); inv=inv.reshape(-1)
            p=w[t]; f=np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0])*np.sign(np.linalg.det(x['m'][:3,:3])); f/=np.maximum(np.linalg.norm(f,axis=1),1e-9)[:,None]; cen=w[t].mean(1); sc=np.zeros(len(t))
            for i in np.where(c[inv]>1)[0]:
                o=cen[i]+f[i]*.004
                for d in R:
                    d=d*np.sign(d@f[i]) ; d=d+f[i]*.3
                    if T.ray_cast(Vector(o),Vector(d))[0] is None: sc[i]+=1+max(0,d@f[i])*.01
            u=cen-np.array([0,.2,0]); u[:,2]=0; sc+=.9*((f*u).sum(1)>0)
            best=np.full(len(c),-1.); np.maximum.at(best,inv,sc); k=(c[inv]<2)|(sc>=best[inv]-1e-9)
            # ties: keep only the first
            seen=set()
            for i in np.where((c[inv]>1)&k)[0]:
                if inv[i] in seen: k[i]=False
                seen.add(inv[i])
            if __import__('re').search('fuselage|cockpit_|tail_sk|nose|belly|P220Primrose$',x['path'].split('/')[-1]): k&=~((c[inv]<2)&((f*u).sum(1)<0))
        r.append(k)
    out[x['path']]=r
pickle.dump(out,open(WORK+'/front.pkl','wb'))
