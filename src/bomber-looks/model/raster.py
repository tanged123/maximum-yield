"""Where on the aircraft each point of the paint sheet lies: python raster.py <aircraft>"""
import os
WORK=os.environ['LOOKS_WORK']
from render import *
import numba as nb
S=4096
@nb.njit(cache=True)
def ras(P,N,UV,pid,pos,nor,part,cnt,S):
    for i in range(len(P)):
        x=UV[i,:,0]*S-.5; y=(1-UV[i,:,1])*S-.5
        d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(d)<1e-9: continue
        for r in range(max(0,int(np.floor(y.min()))-1),min(S-1,int(np.ceil(y.max()))+1)+1):
            for c in range(max(0,int(np.floor(x.min()))-1),min(S-1,int(np.ceil(x.max()))+1)+1):
                a=((y[1]-y[2])*(c-x[2])+(x[2]-x[1])*(r-y[2]))/d; b=((y[2]-y[0])*(c-x[2])+(x[0]-x[2])*(r-y[2]))/d; g=1-a-b
                m=min(a,b,g); inside=m>=-1e-4
                if not inside:
                    ed=1.2/np.sqrt(abs(d)); 
                    if m<-min(ed,.5): continue
                if part[r,c]>0:
                    if inside:
                        e=0.
                        for k in range(3): e+=(pos[r,c,k]-(a*P[i,0,k]+b*P[i,1,k]+g*P[i,2,k]))**2
                        if e>.01: cnt[r,c]=1          # another place on the aircraft wears the same paint
                    continue
                if part[r,c]<0 and not inside: continue
                for k in range(3): pos[r,c,k]=a*P[i,0,k]+b*P[i,1,k]+g*P[i,2,k]; nor[r,c,k]=a*N[i,0,k]+b*N[i,1,k]+g*N[i,2,k]
                part[r,c]=pid if inside else -pid
def run(d):
    pos=np.zeros((S,S,3),'f4');nor=np.zeros((S,S,3),'f4');part=np.zeros((S,S),'i2');cnt=np.zeros((S,S),'u1');names=['']
    shared={}
    for x in parts(d):
        w=world(x);N=nrm(x); own=[t for t,m in zip(x['tris'],x['mats']) if m in(d.capitalize()+'_skin',d.capitalize()+'_bare') and len(t)]
        if not own: continue
        if d=='praetor' and x['path'].endswith('gear_F_mesh'): continue
        names.append(x['path']); before=cnt.sum(); h0=cnt>0
        t=np.concatenate(own); ras(w[t],N[t],x['uv'][t].astype(float)%1.0000001,len(names)-1,pos,nor,part,cnt,S)
        new=(cnt>0)&~h0; k=np.unique(np.abs(part[new]),return_counts=True)
        if new.sum()>300: 0 and print(x['path'][-40:],'shares',new.sum(),[(names[a][-28:],int(b)) for a,b in zip(*k)][:5])
    nor/=np.maximum(np.linalg.norm(nor,axis=2,keepdims=True),1e-6)
    print(d,'used',(part!=0).mean(),'shared',(cnt>0).mean()); np.savez(f'{WORK}/{d}/map.npz',pos=pos,nor=nor.astype('f2'),part=part,cnt=cnt,names=np.array(names))
if __name__=='__main__': run(sys.argv[1])
