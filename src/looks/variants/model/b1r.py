"""The B-1R, a stealthier B-1B: python3 b1r.py <data/b1r>. Reads b1b.pkl (with the hatches), its first livery, b1b.png, and its relief map, b1b_relief.png, from WORK.
hull.bin has the B-1B's own meshes, bent: a sharp edge runs from the nose into the wing roots and on to the tail, and the small vanes and probes at the nose are gone.
b1r.bin has what is new: angular engine housings with slanted intakes and flat toothed nozzles, a flat tail, and two canted fins. moving.bin has the two rudders."""
import sys,pickle,struct
from shapes import *
from common import sheet as sheet_
S=2048; objects,materials=pickle.load(open(WORK+'b1b.pkl','rb')); skin=['B1B_Exterior','B1B_Exterior_NoDamage']; out=sys.argv[1]
def soft(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
last=lambda x:x['path'].split('/')[-1]
# 1. The body. At each z: how high the edge is, how far out, and how far out the B-1B's body was there.
AT=[-14.31,-11,-9,-6.6,4.9,8.67,10,12.28,15,17,19,20.94,22,22.7,23.0]
edge_y=lambda z:np.interp(z,AT,[.30,.20,.05,.05,.0,.30,.32,.34,.33,.30,.24,.17,.12,.09,.08])
edge_x=lambda z:np.interp(z,AT,[2.02,2.05,2.1,2.1,2.5,2.50,2.34,2.14,1.94,1.72,1.43,1.02,.66,.33,.04])
was_x=lambda z:np.interp(z,AT,[1.35,1.62,2.1,2.1,2.1,2.1,1.98,1.56,1.50,1.35,1.03,.70,.52,.38,.36])
top_y=lambda z:np.interp(z,AT,[1.45,1.6,1.7,1.7,1.5,1.5,1.45,1.3,1.22,1.18,1.1,.86,.66,.5,.42]); low_y=lambda z:np.interp(z,AT,[-.60,-.60,-.56,-.55,-.52,-.52,-.50,-.50,-.50,-.50,-.50,-.50,-.42,-.33,-.28])
spine=lambda z:np.interp(z,[-14.31,-11,-7,-4],[1.50,1.72,2.02,2.12])
def bend(w):
    x,y,z=w.T; q=w.copy(); e=edge_y(z); t=np.where(y>e,(y-e)/(top_y(z)-e),(e-y)/(e-low_y(z))).clip(0,1); grow=edge_x(z)/was_x(z); on=soft(z,4.4,8.67)+(1-soft(z,-10.6,-8.6)); q[:,0]=x*(1+(grow-1)*(1-t)**1.7*on)
    nose=soft(z,20.9,23.); q[:,1]=np.where(nose>0,e+(y-e)*(1-.45*nose),y); q[:,2]=z+.35*nose                                    # the tip: flatter and longer
    s=spine(z); q[:,1]=np.where((z<-4)&(y>s-.25),s-.25+.25*np.tanh((y-s+.25)/.25*.6),q[:,1]); return q                          # no fin here any more
def cut(x,w,t,uv,n,height):
    """splits the edges that cross the line of the new edge, and then the long ones near it, always the same way on both sides of a seam"""
    def split(mark):
        nonlocal w,t,uv,n
        e=np.stack([t,np.roll(t,-1,1)],2); a,b=e[...,0],e[...,1]; f=mark(w[a],w[b]); new={}; W,U,N=[w],[uv],[n]; k=len(w); fi=np.full(t.shape,-1)
        for i,j in zip(*np.nonzero(f>0)):
            p,r=a[i,j],b[i,j]; key=(min(p,r),max(p,r)); s=f[i,j]
            if key not in new: new[key]=k; k+=1; W.append((w[p]*(1-s)+w[r]*s)[None]); U.append((uv[p]*(1-s)+uv[r]*s)[None]); N.append((n[p]*(1-s)+n[r]*s)[None])
            fi[i,j]=new[key]
        if k==len(w): return False
        T=[]
        for q,m in zip(t,fi):
            c=(m>=0).sum()
            if c==0: T.append(q)
            elif c==1: j=np.argmax(m>=0); p,r,o=q[j],q[(j+1)%3],q[(j+2)%3]; T+=[(p,m[j],o),(m[j],r,o)]
            elif c==2: j=np.argmin(m>=0); p,r,o=q[j],q[(j+1)%3],q[(j+2)%3]; u,v=m[(j+1)%3],m[(j+2)%3]; T+=[(u,o,v),(p,r,u),(p,u,v)]
            else: T+=[(q[0],m[0],m[2]),(m[0],q[1],m[1]),(m[2],m[1],q[2]),tuple(m)]
        w,uv,n=np.concatenate(W),np.concatenate(U),np.concatenate(N); t=np.array(T); return True
    def line(p,q):
        a,b=p[...,1]-height(p[...,2]),q[...,1]-height(q[...,2]); s=np.where(a*b<-1e-6,a/np.where(a==b,1,a-b),0); zone=((p[...,2]>4)|(p[...,2]<-8.4))&(abs(p[...,0])+abs(q[...,0])>.5); return np.where((s>.02)&(s<.98)&zone,s,0)
    def long(p,q): z=(p[...,2]+q[...,2])/2; zone=((z>4)|(z<-8))&(abs(p[...,0])+abs(q[...,0])>.6)&(np.minimum(p[...,1],q[...,1])<1.5); return np.where((np.linalg.norm(p-q,axis=-1)>.55)&zone,.5,0)
    split(line)
    for _ in range(5):
        if not split(long): break
    split(line); return w,t,uv,n
gone=lambda x:last(x) in('tail','rudder_L','rudder_R','Slime_tail','Slime_rudder_L') or last(x).startswith(('intake_','engines_','nozzle_'))
body=[]
for x in objects:
    if not x['active'] or x['uv'] is None or gone(x) or not any(m in skin+['B1B_Glass_3P','B1B_SlimeLight'] for m in x['mats']) or any(k in x['path'] for k in('/WingPivot','ElevatorPivot','B1B_Gear_Root','/Pilot','GloveSeal','/Bay','NavLens','liner')): continue
    w,t,uv,n=at(x),np.concatenate(x['tris']),x['uv'].astype(float),facing(x)
    if last(x) in('cockpit','fuselage_FF'):                                                                                                   # the vanes, probes and aerials are pieces of their own
        from scipy.sparse.csgraph import connected_components; from scipy.sparse import coo_matrix
        _,i=np.unique(w.round(3),axis=0,return_inverse=True); i=i.ravel(); k=i.max()+1; q=i[t]; _,l=connected_components(coo_matrix((np.ones(2*len(q)),(q[:,[0,1]].T.ravel(),q[:,[1,2]].T.ravel())),(k,k)),False); l=l[i]
        bad=[j for j in range(l.max()+1) if (lambda b:(b[:,2].min()>19.3 and b[:,2].max()<20.3) or (b[:,2].min()>17 and abs(b[:,0]).max()>1.6 and b[:,1].max()<0) or abs(np.ptp(b,0)).max()<.55 and (b[:,1].max()>1.4 and b[:,2].max()<14 or b[:,2].max()<13))(w[l==j])]; t=t[~np.isin(l[t[:,0]],bad)]
    if last(x).startswith(('wingroot','fuselage_FF','fuselage_R','cockpit','nose')): w,t,uv,n=cut(x,w,t,uv,n,edge_y)
    q=bend(w)
    if 'AftWell' in last(x): q[:,1]=np.minimum(q[:,1],1.15); q[:,0]*=1-.25*soft(q[:,1],.4,1.15)                                    # the bay's roof stuck out through the back
    if abs(q-w).max()<.01 and last(x) not in('cockpit',): continue
    body.append(dict(x=dict(x,was=w),w=q,t=t,uv=uv,n=n))
def turned(b):
    """the author's normals, turned as the skin turns, and looked at from inside each face, so that the new edge is sharp"""
    w,t=b['w'],b['t']; c=b['x']['was'][t].mean(1); p=b['x']['was'][t]; p=p+(c[:,None]-p)*.06; f=p.reshape(-1,3); h=.004; J=np.stack([(bend(f+h*e)-bend(f-h*e))/(2*h) for e in np.eye(3)],2)
    n=np.linalg.solve(J.transpose(0,2,1)+1e-9*np.eye(3),b['n'][t].reshape(-1,3)[...,None])[...,0]; n/=np.linalg.norm(n,axis=1,keepdims=True).clip(1e-9); key,i,j=np.unique(np.c_[t.ravel(),n.round(2)+0.],axis=0,return_index=True,return_inverse=True); return t.ravel()[i],n[i],j.ravel().reshape(-1,3)
d=b''; reshaped=[]
for b in body:
    i,n,q=turned(b); v,uv=b['w'][i],b['uv'][i]; x=b['x']; to=np.linalg.inv(x['m'])
    e1,e2=v[q[:,1]]-v[q[:,0]],v[q[:,2]]-v[q[:,0]]; u1,u2=uv[q[:,1]]-uv[q[:,0]],uv[q[:,2]]-uv[q[:,0]]; det=u1[:,0]*u2[:,1]-u2[:,0]*u1[:,1]; det=np.where(abs(det)<1e-12,1e-12,det)[:,None]; tg=(e1*u2[:,1:]-e2*u1[:,1:])/det; bt=(e2*u1[:,:1]-e1*u2[:,:1])/det
    tg/=np.linalg.norm(tg,axis=1,keepdims=True).clip(1e-9); bt/=np.linalg.norm(bt,axis=1,keepdims=True).clip(1e-9); A,B=np.zeros_like(v),np.zeros_like(v)
    for j in range(3): np.add.at(A,q[:,j],tg); np.add.at(B,q[:,j],bt)
    A-=n*(A*n).sum(1,keepdims=True); A/=np.linalg.norm(A,axis=1,keepdims=True).clip(1e-9); hand=np.where((np.cross(n,A)*B).sum(1)<0,-1.,1.); lv=v@to[:3,:3].T+to[:3,3]; rot=lambda a:(lambda c:c/np.linalg.norm(c,axis=1,keepdims=True).clip(1e-9))(a@x['m'][:3,:3])
    name=x['mesh'].encode(); d+=struct.pack('<B',len(name))+name+struct.pack('<H??',len(x['v']),True,False)+struct.pack('<H',len(v)); d+=lv.astype('<f4').tobytes()+rot(n).astype('<f4').tobytes()+np.c_[rot(A),hand].astype('<f4').tobytes()+uv.astype('<f4').tobytes()+struct.pack('<Bi',1,q.size)+q.astype('<u2').tobytes()
    reshaped.append(dict(x,v=lv,n=rot(n),uv=uv,tris=[q],mats=x['mats'][:1]))
os.makedirs(out,exist_ok=True); pack.write(os.path.join(out,'hull.bin'),struct.pack('<H',len(body))+d); print('hull',len(body),'meshes',sum(len(r['tris'][0]) for r in reshaped),'faces')

# 2. What is new. Panels lie on a sheet of their own, which is painted by where they are.
sheet=Sheet(2048); P=sheet.panel
def box(z,cx,top,low,wt,wl,r=.10,skew=0.,n=5):
    """a ring like a trough: top edge at height top and half as wide as 2 wt, bottom at low with wl, rounded corners; skew slants it, ahead at the top"""
    c=[(wt,top),(wl,low),(-wl,low),(-wt,top)]; p=[]
    for i in range(4):
        a,b,d=np.array(c[i-1]),np.array(c[i]),np.array(c[(i+1)%4]); u=(a-b)/np.linalg.norm(a-b); v=(d-b)/np.linalg.norm(d-b); f=min(r,.45*min(np.linalg.norm(a-b),np.linalg.norm(d-b)))
        for s in np.linspace(0,1,n): p.append(b+u*f*(1-s)**2+v*f*s**2)
        for s in np.linspace(0,1,7)[1:-1]: p.append((b+v*f)*(1-s)+(d-(v*min(r,.45*np.linalg.norm(d-b))))*s)
    p=np.array(p); return np.c_[cx+p[:,0],p[:,1],np.full(len(p),z)+skew*(p[:,1]-(top+low)/2)]
def serrate(p,inner,depth,teeth,x0,x1):
    """moves the points of a rear edge: toothed along x"""
    u=(p[:,0]-x0)/(x1-x0)*teeth; q=p.copy(); q[:,2]-=depth*(1-abs((u%1)*2-1)); return q
for s in(-1,1):
    c=3.72
    def lean(p,k,a=.95,b=-.42): q=p.copy(); q[:,2]+=k*(a*(q[:,1]+1.1)+b*(abs(q[:,0])-c)); return q                            # the intake's mouth: swept, like the wing root above it
    shell=[lean(box(z,s*c,t,l,wt,wl,r),k) for z,t,l,wt,wl,r,k in((.55,-.10,-1.80,1.27,1.00,.10,1),(.35,-.10,-1.85,1.31,1.03,.10,1),(-.6,-.12,-1.94,1.42,1.12,.14,.6),(-2.2,-.16,-2.0,1.58,1.24,.20,.15),(-4.4,-.24,-2.02,1.66,1.30,.22,0),(-6.6,-.24,-2.0,1.66,1.32,.22,0),(-8.2,-.24,-1.90,1.62,1.34,.18,0),(-9.5,-.30,-1.74,1.57,1.40,.10,0),(-10.3,-.42,-1.64,1.55,1.44,.05,0))]
    P('shell',shell,closed=True)
    lip=shell[0]; inner=lean(box(.57,s*c,-.39,-1.75,1.21,.95,.08),1); P('lip',[lip,inner],closed=True,inward=True)
    P('duct',[inner]+[lean(box(z,s*c,t,l,wt,wl,.1),k) for z,t,l,wt,wl,k in((-.5,-.40,-1.76,1.22,.97,.6),(-1.6,-.44,-1.70,1.15,.95,.2))],closed=True,inward=True,paint='sheet'); d=[box(z,s*c,t,l,w,w,.1) for z,t,l,w in((-1.6,-.44,-1.70,1.15),(-3.6,-.50,-1.6,1.05))]
    d[0]=lean(box(-1.6,s*c,-.44,-1.70,1.15,.95,.1),.2); P('deep',d,closed=True,inward=True,paint='inside'); hull('inside','end',[q+[0,0,0] for q in d[1]]+[d[1].mean(0)-[0,0,.05]])
    slab('seal','splitter',[(.25,-.42),(-.45,-1.74),(-3.5,-1.74),(-3.5,-.42)],s*c-.035,s*c+.035)
    # The nozzles: the shell's last ring goes on as two flaps and three walls, with teeth, all from one edge to the next.
    zb,ze=-10.3,-11.35; top,low=-.42,-1.64; wt=1.55
    side=lambda y:np.interp(y,[-1.64,-.42],[1.44,1.55])
    for u,y0,y1,name in((1,top,-.86,'upper flap'),(-1,low,-1.36,'lower flap')):
        n=33; xs=np.linspace(-1,1,n); r0=np.c_[s*c+xs*side(y0),np.full(n,y0),np.full(n,zb)]; r1=np.c_[s*c+xs*(side(y1)-.015),np.full(n,y1),np.full(n,ze)]
        te=serrate(r1,None,.42,4,s*c-side(y1),s*c+side(y1)); te[:,1]-=u*.06*(-(te[:,2]-ze))/.42*.5; mid=r0*.5+te*.5; mid[:,1]+=u*.03
        P(name,[r0,mid,te],face=(0,u,0)); i0=r0-[0,u*.10,0]; i1=te-[0,u*.025,0]; P('hot',[i0,i0*.5+i1*.5,i1],face=(0,-u,0),paint='inside'); P('edge',[te,i1],face=(0,0,-1))
    for e in(-1,1):                                                                                                             # outer walls
        o=lambda y,z:np.array([s*c+e*side(y),y,z]); i=lambda y,z:np.array([s*c+e*(side(y)-.07),y,z])
        a=[[o(y,zb) for y in(top,-1.1,low)],[o(y,-10.95) for y in(-.70,-1.1,-1.46)],[o(y,-11.28) for y in(-.90,-1.1,-1.32)]]; b=[[i(y,zb) for y in(top,-1.1,low)],[i(y,-10.95) for y in(-.70,-1.1,-1.46)],[i(y,-11.28) for y in(-.90,-1.1,-1.32)]]
        P('wall',a,face=(e,0,0)); P('wall in',b,face=(-e,0,0),paint='inside'); P('wall end',[a[2],b[2]],face=(0,0,-1))
    slab('inside','middle wall',[(-9.9,top-.06),(-9.9,low+.06),(-11.2,-1.34),(-11.2,-.88)],s*c-.06,s*c+.06)
    P('liner',[box(z,s*c,top-.03,low+.03,1.52,1.41,.03) for z in(-9.9,zb-.06)],closed=True,inward=True,paint='inside')
    hull('inside','bulkhead',[(s*c+e*(side(y)-.03),y,-9.95+k) for e in(-1,1) for y in(top-.05,low+.05) for k in(0,-.04)])
    for q in(-1,1):                                                                                                             # what one sees of an engine deep inside
        a=np.linspace(0,2*np.pi,25)[:-1]; hull('hot','turbine',[(s*c+q*.76+.42*np.cos(b),-1.03+.42*np.sin(b),-10.0-k) for b in a for k in(0,.03)]); hull('inside','cone',[(s*c+q*.76+.15*np.cos(b),-1.03+.15*np.sin(b),-10.02) for b in a]+[(s*c+q*.76,-1.03,-10.3)])
# 3. The tail: flat, from the ring where the body ends to a point.
ring0=np.unique(np.concatenate([b['w'][abs(b['w'][:,2]+14.31)<.02] for b in body]).round(3),axis=0); right=ring0[ring0[:,0]>-.005]
e0=edge_y(-14.31); up=right[right[:,1]>=e0-.02]; dn=right[right[:,1]<=e0+.02]
def profile(pts,m,key): 
    pts=pts[np.argsort(pts[:,0])]; x=np.linspace(0,1,m)**.8; X=x*pts[:,0].max(); f=(np.maximum if key>0 else np.minimum); xs=np.unique(pts[:,0].round(2)); ys=[(max if key>0 else min)(pts[abs(pts[:,0]-q)<.02][:,1]) for q in xs]; return X,np.interp(X,xs,ys)
xu,yu=profile(up,11,1); xl,yl=profile(dn,11,-1)
def tail_ring(z):
    k=(-14.31-z)/(20.9-14.31); W=np.interp(z,[-20.9,-20.2,-18.6,-16.5,-14.31],[.02,.75,1.72,1.95,xu.max()]); ey=np.interp(z,[-20.9,-17,-14.31],[.36,.34,e0]); hu=np.interp(z,[-20.9,-20.2,-18.6,-16.5,-14.31],[.02,.16,.48,.86,1.]); hl=np.interp(z,[-20.9,-20.2,-18.6,-16.5,-14.31],[.02,.14,.42,.80,1.])
    u=np.c_[xu/xu.max()*W,ey+(yu-e0)*hu]; l=np.c_[xl/xl.max()*W,ey+(yl-e0)*hl]; r=np.concatenate([u,l[::-1][1:]]); full=np.concatenate([r,(r*[-1,1])[::-1][1:-1]]); return np.c_[full,np.full(len(full),z)]
tail=[tail_ring(z) for z in(-14.31,-15.2,-16.5,-17.6,-18.6,-19.4,-20.2,-20.9)]; P('tail',[(tail[0]-[0,e0,0])*[.985,.985,1]+[0,e0,.35]]+tail,closed=True)
def tail_top(x,z): r=tail_ring(z); r=r[(r[:,1]>.36)&(r[:,0]>=0)]; r=r[np.argsort(r[:,0])]; return np.interp(abs(x),r[:,0],r[:,1])
# 4. Two fins, leaning out, each with its rudder.
LEAN=np.radians(33); foot=np.array([.98,.0,0])
def fin(s,h,part=(0,1),thick=1.,grow=1.,m=13):
    """a section at height h along the fin, over part of its chord, as a closed ring"""
    lead,chord=np.interp(h,[0,3.9],[-13.7,-17.4]),np.interp(h,[0,3.9],[4.9,1.9])*grow; th=np.interp(h,[0,3.9],[.25,.075])*thick
    c=np.linspace(part[0],part[1],m); half=th/2*np.where(c<.42,np.sin(np.pi/2*np.clip(c/.42,0,1)),np.interp(c,[.42,1],[1,.06])); z=lead+(grow-1)*.4*chord-c*chord; y0=1.02
    mid=np.array([foot[0]+h*np.sin(LEAN),y0+h*np.cos(LEAN)]); n=np.array([np.cos(LEAN),-np.sin(LEAN)]); pts=np.concatenate([np.c_[mid+n*q[:,None],z] for q in[half]]+[np.c_[mid-n*q[:,None],z][::-1] for q in[half]]); return pts*[s,1,1]
H=.72; lo,hi=.55,3.45; hinge={}
for s in(-1,1):
    P('fin root',[fin(s,h,(0,1),t,g) for h,t,g in((-.55,4.2,1.10),(-.15,2.6,1.07),(.08,1.7,1.035),(.28,1.15,1.01),(lo,1,1))],closed=True)
    P('fin',[fin(s,h,(0,H)) for h in(lo,1.5,2.5,hi)],closed=True); tip=[fin(s,h) for h in(hi,3.9)]; P('fin tip',tip,closed=True); m=len(tip[1])//2; P('fin cap',[tip[1][:m],tip[1][::-1][:m]],face=(0,1,0))
    for h,f in((lo,1),(hi,-1)): r=fin(s,h,(H-.01,1)); m=len(r)//2; P('fin step',[r[:m],r[::-1][:m]],face=(0,f,0))
    a,b=fin(s,lo+.03,(H+.012,1)),fin(s,hi-.03,(H+.012,1)); hinge[s]=(a[[0,-1]].mean(0),b[[0,-1]].mean(0))
    P('rudder',[a,(a+b)/2,b],closed=True); m=len(a)//2; P('rudder end',[b[:m],b[::-1][:m]],face=(0,1,0)); P('rudder foot',[a[:m],a[::-1][:m]],face=(0,-1,0)); P('rudder nose',[[a[0],b[0]],[a[-1],b[-1]]],face=(0,0,1))
sheet.lay()

# 5. Paint. Body and sheet by the same rules, so that no joint shows: dark above, lighter below, a darker band along every edge that looks ahead.
def tooth(u,n=1.1,d=.16): return d*abs(((u*n)%1)*2-1)
def coat(pos,nor):
    X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.22,6),noise(pos,1.4,9); top,mid,low,band=rgb(.20,.215,.235),rgb(.255,.27,.285),rgb(.315,.33,.345),rgb(.165,.17,.18)
    c=mix(low,mix(top,mid,step(n,-.05,.07)),step(up+fine*.03,-.3,-.05)); nose=Z+tooth(X+Y,1.5,.35)>20.75; c=np.where(nose[...,None],band*1.08,c)
    glare=(Z>14.9)&(Z+tooth(X,2.2,.25)<18.6)&(up>.55)&(abs(X)<.8)&(Y>1.); c=np.where(glare[...,None],band*.72,c); edge=(abs(Y-edge_y(Z))<.10+tooth(Z,1.4,.07))&(abs(X)>edge_x(Z)*.90)&(Z>-20)&((Z>5)|(Z<-10.6)); c=np.where(edge[...,None],c*.84+band*.1,c)
    hot=(Z<-7.5)&(abs(X)>1.7)&(abs(X)<5.6)&(Y<.1)&(Z>-13); c=mix(c,rgb(.235,.225,.215),step(-Z,7.9,10.2)*hot[...,None]*.85); return c*(1+fine*.018)[...,None]
S=2048; seen=[x for x in objects if x['active'] and not gone(x) and x['path'] not in{r['path'] for r in reshaped}]+reshaped; pos,nor,hit=maps(seen,skin,S); old=sheet_('b1b.png',S)
c=coat(pos,nor)*relief('b1b_relief.png',S,.15); gear=hit&(pos[...,1]<-.62)|(pos[...,1]>1.15)&(abs(pos[...,0])<.75)&(pos[...,2]>15.9)&(pos[...,2]<17.2)&(nor[...,1]<.2); c[~hit|gear]=old[~hit|gear]; write(out,'dark',c)
r=np.asarray(Image.open(WORK+'b1b_relief.png').convert('RGB').resize((S,S))).astype('f4'); calm=np.where((hit&~gear)[...,None],.45,1.); flat=np.array([128,128,255.]); Image.fromarray((flat+(r-flat)*calm).clip(0,255).astype('u1')).save(WORK+'b1r_relief.png'); pack.write(os.path.join(out,'relief.bin'),pack.relief(Image.open(WORK+'b1r_relief.png')))
pos,nor=sheet.pos,sheet.nor; X,Y,Z=[pos[...,i] for i in range(3)]; c=coat(pos,nor); s=np.sign(X); u=abs(X)-3.72
groove=lambda f,w=.011:np.clip(1-abs(f)/w,0,1)
pod=(Z>-11.9)&(Y<0); fins=Y>1.3; aft=(Z<-14)&~fins
g=np.zeros(Z.shape,'f4')
for z0 in(-2.2,-6.3): g=np.maximum(g,pod*groove(Z-z0-tooth(u+Y,1.3,.22)))
g=np.maximum(g,pod*groove(Z+10.30,.016)); g=np.maximum(g,pod*(nor[...,1]<-.8)*np.maximum(groove(u,.009)*(Z<-2.3)*(Z>-10.2),(groove(abs(u)-.72,.009)*(Z<-3)*(Z>-6)))); g=np.maximum(g,pod*(abs(nor[...,0])>.6)*groove(Y+1.15,.009)*(Z<-3.2)*(Z>-9))
for z0 in(-16.2,-18.9): g=np.maximum(g,aft*groove(Z-z0-tooth(X,1.1,.25)))
along=(Y-1.02)/np.cos(LEAN); g=np.maximum(g,fins*groove(along-.42,.009)); lead=np.interp(along,[0,3.9],[-13.7,-17.4]); g=np.maximum(g,fins*groove(Z-lead+.34+tooth(along,1.6,.10),.009))
band=fins&(Z>lead-.34-tooth(along,1.6,.10)); c=np.where(band[...,None],c*.86,c); mouth=pod&(Z>-.9)&(Z+1.0-.95*(Y+1.1)+.42*(abs(X)-3.72)-tooth(u+Y,1.6,.14)>1.15); c=np.where(mouth[...,None],c*.82,c)
inside=pod&(Z>-1.7)&(nor[...,0]*(X-s*3.72)+nor[...,1]*(Y+1.05)<0); c=np.where(inside[...,None],c*(.25+.75*np.clip((Z+1.6)/1.9,0,1)[...,None]),c)
c=c*(1-.38*g[...,None]); c[~sheet.hit]=rgb(.22,.235,.25); write(out,'sheet',c); dents=bumps(-g*.01,S,sheet.px*1.6); dents.save(WORK+'b1r_bumps.png'); pack.write(os.path.join(out,'bumps.bin'),pack.relief(dents))
# 6. The shapes, each on the mesh of the B-1B that it replaces, so that it shows and breaks off with it. The rudders turn on joints of their own, which Looks puts on the lines from hinge[s][0] to hinge[s][1].
print('hinges',{s:[np.round(q,3).tolist() for q in h] for s,h in hinge.items()})
rudder=lambda name:name.startswith('rudder')
def joint(s):
    a,b=hinge[s]; y=(b-a)/np.linalg.norm(b-a); x=np.cross(y,[0,0,1.]); x/=np.linalg.norm(x); z=np.cross(x,y); m=np.eye(4); m[:3,:3]=np.stack([x,y,z],1); m[:3,3]=a; return m
save(os.path.join(out,'b1r.bin'),objects,lambda name,c:'tail' if c[2]<-12 else 'engines_L' if c[0]<0 else 'engines_R',only=lambda name:not rudder(name))
save(os.path.join(out,'moving.bin'),[dict(path='Rudder '+k,active=True,m=joint(s)) for k,s in(('L',-1),('R',1))],lambda name,c:'Rudder '+'LR'[int(c[0]>0)],only=rudder)
if os.environ.get('SHOW'): pickle.dump((reshaped,made),open(WORK+'b1r_show.pkl','wb'))
