"""For every pixel of the paint sheet: the spot on the aircraft it covers, which way that faces, and the part."""
from common import *
import numba as nb
S=4096
@nb.njit(cache=True)
def ras(P,N,UV,pid,pos,nor,part,S):
    for i in range(len(P)):
        x=UV[i,:,0]*S-.5; y=(1-UV[i,:,1])*S-.5
        A=(x[1]-x[0])*(y[2]-y[0])-(x[2]-x[0])*(y[1]-y[0])
        if abs(A)<1e-9: continue
        for r in range(max(0,int(np.floor(y.min()-.5))),min(S,int(np.ceil(y.max()+.5))+1)):
            for c in range(max(0,int(np.floor(x.min()-.5))),min(S,int(np.ceil(x.max()+.5))+1)):
                b=((c-x[0])*(y[2]-y[0])-(x[2]-x[0])*(r-y[0]))/A; g=((x[1]-x[0])*(r-y[0])-(c-x[0])*(y[1]-y[0]))/A; a=1-b-g
                inside=a>=0 and b>=0 and g>=0; near=inside
                if not inside:                 # the nearest spot on the triangle, if it is within a texel
                    best=1.0
                    for q in range(3):
                        w=(q+1)%3; ex=x[w]-x[q]; ey=y[w]-y[q]; L=ex*ex+ey*ey
                        if L<=0: continue
                        h=min(1.,max(0.,((c-x[q])*ex+(r-y[q])*ey)/L)); dd=(x[q]+h*ex-c)**2+(y[q]+h*ey-r)**2
                        if dd<best:
                            best=dd; near=True; bc=[0.,0.,0.]; bc[q]=1-h; bc[w]=h; a,b,g=bc
                if near:
                    if part[r,c]>0 and not inside: continue
                    if part[r,c]<0 or part[r,c]==0 or inside:
                        for k in range(3): pos[r,c,k]=a*P[i,0,k]+b*P[i,1,k]+g*P[i,2,k]; nor[r,c,k]=a*N[i,0,k]+b*N[i,1,k]+g*N[i,2,k]
                        part[r,c]=pid if inside else -pid
pos=np.zeros((S,S,3),'f4');nor=np.zeros((S,S,3),'f4');part=np.zeros((S,S),'i2'); names=['']
for x in O+G+LASER:
    if x['uv'] is None: continue
    w=world(x);N=nrm(x); f=outer(x); names.append(x['path'].split('/')[-1]+('#'+x['path'].split('/')[-2] if 'everser' in x['path'] else ''))
    for t,k,m in zip(x['tris'],f,x['mats']):
        if m=='P220_skin' and k.any():
            t=t[k]; ras(w[t],N[t],x['uv'][t].astype(float),len(names)-1,pos,nor,part,S)
nor/=np.maximum(np.linalg.norm(nor,axis=2,keepdims=True),1e-6)
print((part!=0).mean()); np.savez(WORK+'/map.npz',pos=pos,nor=nor.astype('f2'),part=part,names=np.array(names))
