"""Lathed wheels, axle along x (outboard = +x), centred. Returns points, normals, uv(0..1 in own tile), tris, kind"""
import numpy as np
TURN=8      # wheels repeat eight times round, so one eighth is modelled and painted
def lathe(prof,n,whole=False):
    """prof: list of (x,r,smoothgroup). A profile that runs towards +x is lit from outside, one towards -x from inside."""
    P=[];N=[];U=[];T=[]; prof=np.array(prof,float); s=0; L=np.r_[0,np.cumsum(np.hypot(*np.diff(prof[:,:2],axis=0).T))]; L/=L[-1]
    n=n if whole else n//TURN; a=np.linspace(0,2*np.pi/(1 if whole else TURN),n+1)
    g=prof[:,2]; segs=[]; i=0
    while i<len(prof)-1:
        j=i+1
        while j<len(prof)-1 and g[j]==0: j+=1
        segs.append((i,j)); i=j
    for i,j in segs:                                   # a sharp edge wherever the third number is 1
        q=prof[i:j+1]; d=np.gradient(q[:,:2],axis=0) if len(q)>2 else np.repeat(np.diff(q[:,:2],axis=0),len(q),0); nn=np.stack([-d[:,1],d[:,0]],1); nn/=np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-9)
        b=len(P)
        for k in range(len(q)):
            for m in range(n+1):
                P.append((q[k,0],q[k,1]*np.cos(a[m]),q[k,1]*np.sin(a[m]))); N.append((nn[k,0],nn[k,1]*np.cos(a[m]),nn[k,1]*np.sin(a[m]))); U.append((a[m]/2/np.pi,L[i+k]))
        for k in range(len(q)-1):
            for m in range(n):
                A=b+k*(n+1)+m;B=A+1;C=A+n+1;D=C+1; T+=[(A,B,C),(B,D,C)]
    P=np.array(P);N=np.array(N);T=np.array(T); P3=P[T]; f=np.cross(P3[:,1]-P3[:,0],P3[:,2]-P3[:,0]); ok=np.linalg.norm(f,axis=1)>1e-12; T=T[ok]; f=f[ok]
    fl=(f*N[T].mean(1)).sum(1)<0; T[fl]=T[fl][:,::-1]
    return P,N,np.array(U),T
def tyre(R,w,rim,n=56):
    """round shoulders, three grooves, side wall down to the rim"""
    h=w/2; pr=[]
    side=[(h*.80,rim),(h*.93,rim+.012),(h*1.0,rim+(R-rim)*.35),(h*1.0,rim+(R-rim)*.52),(h*.955,rim+(R-rim)*.72),(h*.86,rim+(R-rim)*.875),(h*.70,R-.012)]
    crown=[h*.60]; 
    pr=[(x,r,0) for x,r in side]
    for c in(.42,0,-.42):
        e=.022*h/.2; pr+=[(c*h+e,R-.004*abs(c)*2,1),(c*h+e*.7,R-.013,1),(c*h-e*.7,R-.013,1),(c*h-e,R-.004*abs(c)*2,1)]
    pr+=[(-x,r,0) for x,r in side[::-1]]
    return lathe(pr[::-1],n)            # towards +x, so that the outside is the lit side
def join(parts):
    k=0;P=[];N=[];U=[];T=[]
    for p,n,u,t in parts: P.append(p);N.append(n);U.append(u);T.append(t+k);k+=len(p)
    return np.concatenate(P),np.concatenate(N),np.concatenate(U),np.concatenate(T)
def bolts(x,r,size,h,turn=.5):
    """a hexagon head in every eighth, standing out along +x from the plane x"""
    a=2*np.pi*turn/TURN; p,nn,u,t=lathe([(x,size,1),(x+h,size*.98,1),(x+h,0,1)],6,True); return p+[0,r*np.cos(a),r*np.sin(a)],nn,u,t
def hub(rim,w,face,cap):
    """one side of a wheel, outboard = +x. rim: its radius, w: half the width at the rim, face: depth of the disc"""
    r=rim; f=w-face
    disc=lathe([(w*.80,r+.004,1),(w*.80+.012,r+.002,1),(w*.80+.012,r-.014,1),(w*.80-.004,r-.022,0),(f+.03,r-.030,0),(f+.004,r-.045,0),(f,r-.065,1),(f+.002,r*.52,1),(f+.026,r*.48,1),(f+.030,r*.36,1),(f+.034,r*.34,1),(f+.034+cap*.8,r*.31,0),(f+.034+cap,r*.24,0),(f+.036+cap,0,1)],48)
    q=[disc,bolts(f+.028,r*.42,r*.03,.007)]
    for i in(0,):                   # a strengthening rib between the middle and the rim
        a=2*np.pi*.25/TURN; c,s=np.cos(a),np.sin(a); t0=.007; ri,ro=r*.49,r-.040; V=[];N=[];T=[]
        cr=[[(ri,-t0),(ri,t0),(ro,t0),(ro,-t0)],[(ri,-t0*.6),(ri,t0*.6),(ro,t0*.6),(ro,-t0*.6)]]; X=[[f,f,f,f],[f+.024,f+.024,f+.016,f+.016]]
        pt=lambda l,k:np.array([X[l][k],cr[l][k][0]*c-cr[l][k][1]*s,cr[l][k][0]*s+cr[l][k][1]*c]); m=np.mean([pt(l,k) for l in(0,1) for k in range(4)],0)
        for quad in([(1,0),(1,1),(1,2),(1,3)],[(0,0),(1,0),(1,3),(0,3)],[(0,1),(1,1),(1,2),(0,2)]):
            p=[pt(*z) for z in quad]; n=np.cross(p[1]-p[0],p[3]-p[0]); n/=np.linalg.norm(n); k=len(V); fl=np.dot(n,p[0]-m)<0; n=-n if fl else n; V+=p; N+=[n]*4; T+=[(k,k+2,k+1),(k,k+3,k+2)] if fl else [(k,k+1,k+2),(k,k+2,k+3)]
        q.append((np.array(V),np.array(N),np.zeros((len(V),2)),np.array(T)))
    return join(q)
def drum(rim,w,inner):
    """the brake inside the wheel, seen from inboard (+x): stacked discs round the shaft and a ring of pistons"""
    r=rim; pr=[(w*.80,r+.004,1),(w*.80+.010,r+.002,1),(w*.80+.010,r-.012,1),(w*.35,r-.026,1)]; x=w*.35
    for k in range(3): pr+=[(x,r-.030,1),(x+.012,r-.030,1),(x+.012,r-.044,1),(x+.018,r-.044,1)]; x+=.018
    pr+=[(x,r*.62,1),(x+.02,r*.58,1),(x+.02,inner,1)]
    return join([lathe(pr,48),bolts(x+.001,r*.72,r*.075,.018)])
def flip(m): p,n,u,t=m; return p*[-1,1,1],n*[-1,1,1],u,t[:,::-1]
def main_hub(): return join([flip(hub(.235,.196,.075,.028)),drum(.235,.196,.05)])       # the left wheel: outboard is -x
def nose_hub(): h=hub(.165,.095,.035,.012); return join([h,flip(h)])
def whole(m):
    """all eight eighths of a wheel; the first one's triangles come first"""
    p,n,u,t=m; q=[]
    for i in range(TURN):
        a=2*np.pi*i/TURN; R=np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]]); q.append((p@R.T,n@R.T,u,t))
    return join(q)
