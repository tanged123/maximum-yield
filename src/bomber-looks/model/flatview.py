"""Straight views of the paint, to see that text reads right on both sides:
python flatview.py <aircraft> <livery>,<livery>... <R|L|T|B>[:<z from>:<z to>:<y from>:<y to>] <picture> [<pixels per metre>]
CLIP=1 or CLIP=-1 leaves only the right or left half of the aircraft, for the inner sides of the fins."""
import sys,os,pickle,numpy as np,numba as nb
from render import world
WORK=os.environ['LOOKS_WORK']
from PIL import Image
CLIP=int(os.environ.get('CLIP','0'))
@nb.njit(cache=True)
def ras(X,Y,Z,U,V,ti,tex,out,zb):
    H,W=zb.shape; S=tex.shape[1]
    for i in range(len(X)):
        x=X[i];y=Y[i]; d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(d)<1e-9: continue
        for r in range(max(0,int(y.min())),min(H-1,int(y.max())+1)+1):
            for c in range(max(0,int(x.min())),min(W-1,int(x.max())+1)+1):
                a=((y[1]-y[2])*(c-x[2])+(x[2]-x[1])*(r-y[2]))/d;b=((y[2]-y[0])*(c-x[2])+(x[0]-x[2])*(r-y[2]))/d;g=1-a-b
                if min(a,b,g)<-1e-4: continue
                z=a*Z[i,0]+b*Z[i,1]+g*Z[i,2]
                if z<=zb[r,c]: continue
                zb[r,c]=z
                if ti[i]<0: out[r,c]=60; continue
                u=a*U[i,0]+b*U[i,1]+g*U[i,2];v=a*V[i,0]+b*V[i,1]+g*V[i,2]; q=int((1-v%1.0)*S)%S; p=int((u%1.0)*S)%S
                for k in range(3): out[r,c,k]=tex[ti[i],q,p,k]
def view(d,livs,side,box,out,ppm=60,xs=None):
    xs=xs or pickle.load(open(f'{WORK}/{d}/shaped.pkl','rb'))
    if d=='praetor': import moved; xs=moved.apply(xs)
    pic=lambda f: np.asarray(Image.open(f).convert('RGB').resize((4096,4096)))
    P=[];UV=[];TI=[]
    for x in xs:
        w=world(x); det=np.linalg.det(x['m'][:3,:3])
        for t,m in zip(x['tris'],x['mats']):
            if not len(t): continue
            ti=-1 if x['uv'] is None else (0 if d=='b1b' and m in('B1b_skin','B1b_bare') or d!='b1b' and m.startswith(d.capitalize()) and m.endswith(('_skin','_bare')) else 1 if d=='praetor' and m=='Centurion_skin' else -1)
            f=np.cross(w[t[:,1]]-w[t[:,0]],w[t[:,2]]-w[t[:,0]])*np.sign(det); s={'R':f[:,0]>0,'L':f[:,0]<0,'T':f[:,1]>0,'B':f[:,1]<0}[side]; t=t[s]
            if CLIP: c=w[t][...,0].mean(1)*CLIP; t=t[c>0]
            P.append(w[t]); UV.append(x['uv'][t] if x['uv'] is not None else np.zeros((len(t),3,2))); TI.append(np.full(len(t),ti))
    P=np.concatenate(P);UV=np.concatenate(UV);TI=np.concatenate(TI)
    if box is None: a=P.reshape(-1,3).min(0);b=P.reshape(-1,3).max(0); box=(a[2],b[2],a[1],b[1]) if side in'RL' else (a[2],b[2],a[0],b[0])
    z0,z1,y0,y1=box; W=int((z1-z0)*ppm);H=int((y1-y0)*ppm)
    if side=='R': X=(P[...,2]-z0)*ppm;Y=(y1-P[...,1])*ppm;Z=P[...,0]
    if side=='L': X=(z1-P[...,2])*ppm;Y=(y1-P[...,1])*ppm;Z=-P[...,0]
    if side=='T': X=(P[...,2]-z0)*ppm;Y=(P[...,0]-y0)*ppm;Z=P[...,1]
    if side=='B': X=(P[...,2]-z0)*ppm;Y=(y1-P[...,0])*ppm;Z=-P[...,1]
    ims=[]
    for l in livs:
        q=f'{WORK}/{d}/new/{l}.png'; tex=[pic(q)]
        if d=='praetor': tex.append(pic(f'{WORK}/centurion/new/{l}.png'))
        o=np.full((H,W,3),215,'u1'); ras(X.astype('f8'),Y.astype('f8'),Z.astype('f8'),UV[...,0].astype('f8'),UV[...,1].astype('f8'),TI,np.stack(tex),o,np.full((H,W),-1e9)); ims.append(o)
    Image.fromarray(np.concatenate(ims)).save(out)
if __name__=='__main__':
    d,l,s,out=sys.argv[1:5]; s,*b=s.split(':'); view(d,l.split(','),s,tuple(map(float,b)) or None,out,float(sys.argv[5]) if len(sys.argv)>5 else 60)
