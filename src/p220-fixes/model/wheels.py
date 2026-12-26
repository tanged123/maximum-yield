"""Round wheels for the P220: tyres with grooves and dished hubs, two to an axle. Unity's axes, the axle along x."""
import numpy as np
SEG=48
# the hub's picture lies in a free corner of the paint sheet: centre (from the left, from the top) and radius, of 4096
HUB=(1870/4096,4024/4096,60/4096)
def lathe(profile,flip,cx):
    """profile: (x, r) from the outside in; every corner sharper than 40 degrees gets its own normals"""
    p=np.array(profile,float); d=np.diff(p,axis=0); d/=np.linalg.norm(d,axis=1)[:,None]; n=np.stack([-d[:,1],d[:,0]],1)
    P=[];N=[];T=[]; a=np.linspace(0,2*np.pi,SEG+1); c,s=np.cos(a),np.sin(a)
    def ring(q,m):
        P.append(np.stack([np.full(SEG+1,q[0]),q[1]*c,q[1]*s],1)); N.append(np.stack([np.full(SEG+1,m[0]),m[1]*c,m[1]*s],1)); return (len(P)-1)*(SEG+1)
    for i in range(len(d)):
        def corner(j,k):
            if 0<=k<len(d) and n[i]@n[k]>.76: m=n[i]+n[k]; return m/np.linalg.norm(m)
            return n[i]
        u,v=ring(p[i],corner(i,i-1)),ring(p[i+1],corner(i+1,i+1))
        for k in range(SEG):
            for t in((u+k,v+k,u+k+1),(u+k+1,v+k,v+k+1)): T.append(t)
    P,N,T=np.concatenate(P),np.concatenate(N),np.array(T)
    # turn every face towards its normal, as Unity sees it (clockwise is the front)
    f=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); ok=np.linalg.norm(f,axis=1)>1e-9; T,f=T[ok],f[ok]; w=(f*N[T].sum(1)).sum(1)<0; T[w]=T[w][:,::-1]
    if flip: P=P*[-1,1,1]; N=N*[-1,1,1]; T=T[:,::-1]
    return P+[cx,0,0],N,T
def wheel(R,rim,half):
    """one wheel, its outer face towards +x"""
    k=R-rim; g=.016*R/.58
    side=[(half*.62,rim*.985),(half*.80,rim+.10*k),(half*.97,rim+.34*k),(half,rim+.55*k),(half*.95,rim+.76*k),(half*.80,rim+.92*k),(half*.62,rim+.985*k)]
    tread=[]
    for c in(.40,0.,-.40): tread+=[(half*c+g,R-.004*abs(c)),(half*c+g*.8,R-g),(half*c-g*.8,R-g),(half*c-g,R-.004*abs(c))]
    tyre=side+tread+[(-x,r) for x,r in side[::-1]]
    hub=[(half*.62,rim*.99),(half*.74,rim*.97),(half*.74,rim*.90),(half*.60,rim*.86),(half*.34,rim*.80),(half*.26,rim*.62),(half*.40,rim*.42),(half*.66,rim*.33),(half*.70,rim*.20),(half*.64,.0)]
    back=[(-half*.62,rim*.99),(-half*.72,rim*.96),(-half*.72,rim*.88),(-half*.30,rim*.80),(-half*.30,0.)]
    return tyre,hub,back
def axle(R,rim,half,apart):
    """points, normals, places on the sheet, and the triangles of hub (paint sheet) and tyre"""
    P=[];N=[];U=[];hubs=[];tyres=[];b=0
    tyre,hub,back=wheel(R,rim,half)
    for sg in(1,-1):
        for prof,out,isback in((tyre,tyres,0),(hub,hubs,0),(back,hubs,1)):
            p,n,t=lathe(prof[::1],sg<0,sg*apart)
            if (n[:,0]*(1 if sg>0 else -1)*(-1 if isback else 1)).sum()<0 and out is hubs: n=-n; t=t[:,::-1]
            if out is tyres and (n[:,1]*p[:,1]+n[:,2]*p[:,2]).sum()<0: n=-n; t=t[:,::-1]
            r=.96*HUB[2]/rim; U.append(np.stack([HUB[0]+p[:,2]*r,1-(HUB[1]-p[:,1]*r)],1)); P.append(p);N.append(n);out.append(t+b); b+=len(p)
    return np.concatenate(P),np.concatenate(N),np.concatenate(U),np.concatenate(hubs),np.concatenate(tyres)
WHEELS=dict(wheel_L=(.58,.33,.19,.32),wheel_R=(.58,.33,.19,.32),wheel_F=(.36,.205,.108,.21))
def art(n=120):
    """the hub seen from the side: colour, metal, smoothness"""
    k=8; y,x=(np.mgrid[:n*k,:n*k]+.5)/(n*k/2)-1; r=np.hypot(x,y); a=np.arctan2(y,x)
    c=np.full(r.shape,.60); m=np.full(r.shape,.0); g=np.full(r.shape,.42)
    st=lambda q:np.clip(q*60+.5,0,1)
    ang=(a+np.pi/9)%(2*np.pi/9)-np.pi/9; hole=st(.085-np.hypot((r-.70)*1.25,ang*.70)); c=c*(1-hole)+.035*hole; g=g*(1-hole)+.15*hole
    an2=(a+np.pi/10)%(np.pi/5)-np.pi/10; bolt=st(.034-np.hypot(r-.50,an2*.5)); c=c*(1-bolt)+.30*bolt
    c*=1-.35*np.exp(-((r-.90)/.035)**2)-.30*np.exp(-((r-.36)/.03)**2); cap=st(.28-r); c=c*(1-cap)+.50*cap; c*=1-.12*st(r-.93)
    q=lambda v:v.reshape(n,k,n,k).mean((1,3)); return q(c),q(m),q(g)
