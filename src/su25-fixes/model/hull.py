"""Rounds off the hull: every face of the mod's own shapes becomes four, on the curve that its corners' normals describe.
Each point keeps its place on the sheet, and open edges stay where they are, so doors and neighbours still fit."""
from model import *
NAMES=['Fuselage','EngineLeft','EngineRight','EngineIntakesLeft','EngineIntakesRight','EngineNozzleLeft','EngineNozzleRight','EngineExhaustLeft','EngineExhaustRight','CanopyArch','FrontArch','Tail']
def rounder(v,n,uv,t):
    v,n,uv=[a.astype('f8') for a in(v,n,uv)]; n=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
    _,w=np.unique(np.round(v,5),axis=0,return_inverse=True); w=w.ravel(); wt=w[t]
    e=np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]); we=np.sort(w[e],1); key=we[:,0]*len(v)+we[:,1]; uk,inv,cnt=np.unique(key,return_inverse=True,return_counts=True)
    # an edge is bent only if its two faces agree about the normals at both ends
    a,b=e[:,0],e[:,1]; d=v[b]-v[a]; L=np.linalg.norm(d,axis=1)
    m=(v[a]+v[b])/2+((d*n[b]).sum(1)[:,None]*n[b]-(d*n[a]).sum(1)[:,None]*n[a])*.125
    off=m-(v[a]+v[b])/2; s=np.zeros((len(uk),3)); np.add.at(s,inv,off); mean=s/cnt[:,None]; dev=np.zeros(len(uk)); np.maximum.at(dev,inv,np.linalg.norm(off-mean[inv],axis=1))
    lo=np.zeros(len(uk)); np.maximum.at(lo,inv,np.linalg.norm(off,axis=1)/np.maximum(L,1e-6)); bend=(cnt==2)&(dev<1e-3)&(lo<.12); mean[~bend]=0
    mv=(v[a]+v[b])/2+mean[inv]; mn=n[a]+n[b]; mn/=np.maximum(np.linalg.norm(mn,axis=1,keepdims=True),1e-9); mu=(uv[a]+uv[b])/2
    # one new point per edge and its corners' own numbers, so shared points stay shared
    k2=np.sort(e,1); k2=k2[:,0].astype('i8')*len(v)+k2[:,1]; q,first,i2=np.unique(k2,return_index=True,return_inverse=True); T=len(t); base=len(v); m0,m1,m2=[base+i2[k*T:(k+1)*T] for k in range(3)]
    V=np.concatenate([v,mv[first]]); N_=np.concatenate([n,mn[first]]); U_=np.concatenate([uv,mu[first]]); A,B_,C=t.T
    return V,N_,U_,np.concatenate([np.stack(k,1) for k in((A,m0,m2),(m0,B_,m1),(m2,m1,C),(m0,m1,m2))]),bend.sum(),len(uk)
def hull():
    r=[]
    for name in NAMES:
        x=[x for x in O if x['path'].startswith('/Su25/Su25Ext') and x['path'].endswith('/'+name)][0]; base=0; assert len(x['tris'])==len(x['mats'])
        V,N_,U_,_,b,e=rounder(x['v'],x['n'],x['uv'],np.concatenate(x['tris'])); q=rounder(x['v'],x['n'],x['uv'],np.concatenate(x['tris']))[3]; T=len(q)//4; k=0; tr=[]
        for t in x['tris']: i=np.arange(k,k+len(t)); tr.append(np.concatenate([q[i+j*T] for j in range(4)])); k+=len(t)
        mv=np.linalg.norm(V[len(x['v']):],axis=1); r.append(dict(name=name,v=V,n=N_,uv=U_,tris=tr,mats=x['mats'])); print(name,len(np.concatenate(x['tris'])),'->',len(q),'bent',b,'of',e,'mats',x['mats'])
    return r
if __name__=='__main__': hull()
