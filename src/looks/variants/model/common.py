"""What the three variants' scripts share. WORK is a folder with one file per original, <name>.pkl: (objects, materials) of its model as it stands,
each object with path, m (to the aircraft's axes), v, n, uv, tris and mats; and with the pictures that the scripts name."""
import os,sys
import numpy as np
from PIL import Image,ImageFilter
import numba as nb
WORK=os.environ['VARIANTS_WORK']+'/'
sys.path.insert(1,os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../courier-fixes/model'))
import pack
Image.MAX_IMAGE_PIXELS=None
@nb.njit(cache=True)
def _ras(P,N,UV,pos,nor,hit,S):
    for i in range(len(P)):
        x=UV[i,:,0]*S-.5; y=(1-UV[i,:,1])*S-.5; A=(x[1]-x[0])*(y[2]-y[0])-(x[2]-x[0])*(y[1]-y[0])
        if abs(A)<1e-9: continue
        for r in range(max(0,int(np.floor(y.min()-1.5))),min(S,int(np.ceil(y.max()+1.5))+1)):
            for c in range(max(0,int(np.floor(x.min()-1.5))),min(S,int(np.ceil(x.max()+1.5))+1)):
                b=((c-x[0])*(y[2]-y[0])-(x[2]-x[0])*(r-y[0]))/A; g=((x[1]-x[0])*(r-y[0])-(c-x[0])*(y[1]-y[0]))/A; a=1-b-g; e=min(a,b,g)
                h=max(abs(x[1]-x[0]),abs(y[1]-y[0]),abs(x[2]-x[0]),abs(y[2]-y[0]),1.)
                if e>=0 or (e*h>-2. and hit[r,c]==0):
                    for k in range(3): pos[r,c,k]=a*P[i,0,k]+b*P[i,1,k]+g*P[i,2,k]; nor[r,c,k]=a*N[i,0,k]+b*N[i,1,k]+g*N[i,2,k]
                    hit[r,c]=2 if e>=0 else 1
def at(x): return x['v']@x['m'][:3,:3].T+x['m'][:3,3]
def facing(x): n=x['n']@np.linalg.inv(x['m'][:3,:3]); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
def maps(objects,materials,S):
    """for each pixel of the sheet: where on the aircraft it is, which way it faces, and whether it is used"""
    pos=np.zeros((S,S,3),'f4'); nor=np.zeros((S,S,3),'f4'); hit=np.zeros((S,S),'i1')
    for x in objects:
        for t,m in zip(x['tris'],x['mats']):
            if m in materials and len(t): _ras(at(x)[t].astype(float),facing(x)[t].astype(float),x['uv'][t].astype(float),pos,nor,hit,S)
    return pos,nor/np.maximum(np.linalg.norm(nor,axis=2,keepdims=True),1e-6),hit>0
rgb=lambda *c:np.array(c,'f4')
step=lambda x,a,b:np.clip((x-a)/(b-a),0,1)[...,None]
mix=lambda a,b,t:a*(1-t)+b*t
def noise(pos,k,seed):
    r=np.random.default_rng(seed); o=np.zeros(pos.shape[:2],'f4')
    for _ in range(6): d=r.normal(size=3)*k; o+=np.sin(pos@d.astype('f4')+r.uniform(0,6.3))
    return o/6
def sheet(name,S): return np.asarray(Image.open(WORK+name).convert('RGB').resize((S,S))).astype('f4')/255
def lines(name,S):
    """what a sheet shows of seams and wear: the sheet against its own blur"""
    a=Image.open(WORK+name).convert('L').resize((S,S),Image.LANCZOS); b=np.asarray(a.filter(ImageFilter.GaussianBlur(10))).astype('f4'); return np.clip((np.asarray(a).astype('f4')+12)/(b+12),.55,1.25)[...,None]
def write(out,name,c):
    im=Image.fromarray((np.clip(c,0,1)*255).astype('u1')); im.save(WORK+os.path.basename(os.path.normpath(out))+'_'+name+'.png'); pack.write(os.path.join(out,name+'.bin'),pack.colour(im.convert('RGBA')))
