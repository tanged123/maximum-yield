"""The P-220M's naval paint and shapes: python3 p220m.py <data/p220m> [paint,shapes]. Reads p220.pkl from WORK, and two of our liveries for the P-220, pala.png and plink.png:
both show the same seams, and lettering in different places, so what both show is hardly ever lettering; their relief, relief.png, sorts out the rest."""
import sys,pickle,re,struct
from scipy import ndimage as nd
from scipy.spatial import cKDTree,ConvexHull
from common import *
S=4096; objects,materials=pickle.load(open(WORK+'p220.pkl','rb')); skin=[i for i,m in materials.items() if m['name']=='P220_skin']; out=sys.argv[1]; which=sys.argv[2].split(',') if len(sys.argv)>2 else ['paint','shapes']
hull=[x for x in objects if x['active'] and re.match('/P220Primrose(/|$)',x['path']) and not x['path'].endswith('_lod1')]
# the wings' inner skins lie on the outer ones and face the other way: what counts is which side of the wing a point is on
def turned(x):
    if not re.search('wing|hstab|slat|flap|aileron|spoiler|elev',x['path'].split('/')[-1]) or x['n'] is None: return x
    w=at(x); near=w[:,[0,2]]*[1,.5]; middle=np.array([(w[i,1].max()+w[i,1].min())/2 for i in cKDTree(near).query_ball_point(near,.35)]); n=facing(x); n=n*np.where((n[:,1]>0)==(w[:,1]>=middle),1,-1)[:,None]; return dict(x,v=w,n=n,m=np.eye(4))
top,low,dark=rgb(.36,.40,.43),rgb(.63,.66,.67),rgb(.17,.19,.205)
if 'paint' in which:
    pos,nor,hit=maps([turned(x) for x in hull],skin,S); old=sheet('pala.png',S); X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.5,5),noise(pos,2.,8)
    c=mix(low,top,step(Y-np.interp(Z,[-19,-12,-4,10,17,19.3],[.35,-.1,-.55,-.55,-.45,-.5])+n*.16,-.03,.03)); c=np.where(((abs(X)>2.05)&(Y<1.3))[...,None],mix(low,top,step(up,-.04,.04)),c); fin=(Y>2.1)&(Z<-9.5)&(abs(X)<.6); c=np.where(fin[...,None],top,c)
    engine=(abs(X)>4)&(abs(X)<6.6)&(Y<-1.15)&(Z>2); c=np.where(engine[...,None],low*.95,c); c=np.where((engine&(Z>6.25))[...,None],rgb(.5,.5,.5),c)
    c=np.where(((Z>18.35)&(Y<.1))[...,None],dark*1.5,c); c=np.where((fin&(Y>7.0))[...,None],dark*1.6,c); c=np.where(((Z>16.0)&(Z<18.9)&(Y>.35)&(up>.1)&(abs(X)<1.3))[...,None],dark,c)          # nose, fin tip and the patch against glare
    both=np.maximum(*(np.minimum(lines(k,S),1) for k in('pala.png','plink.png')))
    # where the letters of both cross, the relief tells: a seam is a groove, a letter is flat
    bumps=np.asarray(Image.open(WORK+'relief.png')).astype('f4'); bumps=bumps[...,[3,1]] if bumps.shape[2]==4 else bumps[...,:2]
    groove=nd.maximum_filter((abs(bumps-np.median(bumps,axis=(0,1))).max(2)>9).astype('f4'),9); groove=nd.gaussian_filter(groove,1.5)[...,None]; both=both*groove+np.maximum(both,.985)*(1-groove)
    c=c*(1+fine*.02)[...,None]*both*(1-np.clip(noise(pos*rgb(6,6,.35),1.5,9),0,1)*.06)[...,None]
    far,(r,q)=nd.distance_transform_edt(~hit,return_indices=True); c=np.where((far<12)[...,None],c[r,q],old); write(out,'naval',c)        # past the edges of each piece, so that the smaller sizes stay clean
made=[]; BODY=np.concatenate([at(x)[np.unique(np.concatenate([t for t,m in zip(x['tris'],x['mats']) if m in skin]+[np.zeros((0,3),int)]))] for x in hull]); SHEET=np.concatenate([x['uv'][np.unique(np.concatenate([t for t,m in zip(x['tris'],x['mats']) if m in skin]+[np.zeros((0,3),int)]))] for x in hull])
def add(paint,name,part,v,t,flat=False,wear=None):
    """a shape in the aircraft's axes. One that wears the skin lies on a small plain patch of the sheet, next to the hull's point nearest to `wear`."""
    v,t=np.array(v,float),np.array(t)
    if flat: v=v[t.ravel()]; t=np.arange(len(v)).reshape(-1,3); n=np.repeat(np.cross(v[1::3]-v[::3],v[2::3]-v[::3]),3,0)
    else:
        n=np.zeros_like(v); f=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]])
        for i in range(3): np.add.at(n,t[:,i],f)
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9); uv=(v[:,[2,1]]-v[:,[2,1]].min(0))/np.maximum(np.ptp(v[:,[2,1]],axis=0),1e-6)
    if wear is not None: uv=SHEET[np.argmin(((BODY-wear)**2).sum(1))]+(uv-.5)*24/S
    made.append((f'{paint}|{name}',part,wear is not None,v,n,uv,t))
def loft(paint,name,part,rings,wear=None):
    """rings from front to back: z, x, y, half width, half height"""
    a=np.linspace(0,2*np.pi,29)[:-1]; v=np.concatenate([np.stack([x+w*np.cos(a),y+h*np.sin(a),np.full(28,z)],1) for z,x,y,w,h in rings]); t=[]
    for i in range(len(rings)-1):
        for j in range(28): p,q=i*28+j,i*28+(j+1)%28; t+=[(p,p+28,q),(q,p+28,q+28)]
    add(paint,name,part,v,t,wear=wear)
def box(paint,name,part,points,wear=None):
    p=np.array(points,float); h=ConvexHull(p); add(paint,name,part,p,[s if np.dot(np.cross(p[s[1]]-p[s[0]],p[s[2]]-p[s[0]]),e[:3])>0 else s[::-1] for s,e in zip(h.simplices,h.equations)],flat=True,wear=wear)
SKIN=np.concatenate([at(x)[t] for x in hull for t in x['tris'] if len(t)]); SKIN=SKIN[(SKIN[:,:,1].max(1)<-.9)&(abs(SKIN[:,:,0]).min(1)<1.2)]
def low(px,pz):
    """how high the belly is there"""
    a,b,c=[SKIN[:,i][:,[0,2]] for i in range(3)]; p=np.array([px,pz]); cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; d=cr(b-a,c-a); d=np.where(abs(d)<1e-9,np.nan,d); u=cr(p-a,c-a)/d; v=cr(b-a,p-a)/d; k=(u>=0)&(v>=0)&(u+v<=1); return (SKIN[k,0,1]+u[k]*(SKIN[k,1,1]-SKIN[k,0,1])+v[k]*(SKIN[k,2,1]-SKIN[k,0,1])).min()
if 'shapes' in which:
    belly=(.9,-1.75,-6.); fuselage,rear='fuselage_F','fuselage_R'
    # the boom grows out of the open end of the tail, as wide as that is, and closes it
    loft('skin','magnetic boom','tail',[(-18.6,0,.925,.30,.29),(-18.90,0,.955,.318,.312),(-18.96,0,.955,.322,.316),(-19.1,0,.955,.305,.30),(-19.35,0,.955,.262,.26),(-19.65,0,.955,.215,.215),(-19.95,0,.955,.18,.18),(-20.3,0,.955,.16,.16),(-22.6,0,.955,.145,.145),(-23.0,0,.955,.13,.13),(-23.25,0,.955,.09,.09),(-23.36,0,.955,.045,.045),(-23.39,0,.955,.005,.005)],wear=(.5,1.25,-17.6))
    loft('dark','boom ring','tail',[(-20.38,0,.955,.155,.155),(-20.385,0,.955,.168,.168),(-20.45,0,.955,.168,.168),(-20.455,0,.955,.155,.155)])
    a=np.linspace(0,np.pi,19); loft('dark','sea radar',fuselage,[(11.5+1.75*np.cos(q),0,-1.93,max(.84*np.sin(q)**.8,.004),max(.68*np.sin(q)**.8,.004)) for q in a])
    rim=lambda k,h:[(11.5+1.75*np.cos(q)*k,k*.84*abs(np.sin(q))**.8*np.sign(np.sin(q)),h) for q in np.linspace(0,2*np.pi,49)[:-1]]; v,t=[],[]           # a flat collar on the belly all around it
    for k,h in((1.10,.0),(1.08,.022),(1.0,.024),(.97,.0)): v+=[(x,low(min(abs(x),.95),z)-h,z) for z,x,_ in rim(k,h)]
    for i in range(3):
        for j in range(48): p,q=i*48+j,i*48+(j+1)%48; t+=[(p,q,p+48),(q,q+48,p+48)]
    v=np.array(v); n=np.cross(v[t[60][1]]-v[t[60][0]],v[t[60][2]]-v[t[60][0]]); add('skin','radar collar',fuselage,v,t if n[1]<0 else [q[::-1] for q in t],wear=belly)
    loft('skin','camera mount',fuselage,[(14.95,0,-1.72,.02,.02),(14.94,0,-1.72,.27,.25),(14.35,0,-1.72,.27,.25),(14.34,0,-1.72,.02,.02)],wear=belly)
    loft('black','camera',fuselage,[(14.65+.3*np.cos(a),0,-2.02,max(.3*np.sin(a),.005),max(.3*np.sin(a),.005)) for a in np.linspace(0,np.pi,9)])
    # the tubes that drop the buoys, in a plate that follows the belly
    xs,zs=np.linspace(-.66,.66,9),np.linspace(-1.75,-3.55,9); edge=lambda i,j:.03*(0<i<8 and 0<j<8); v=[(x,low(x,z)-edge(i,j)+.004*(not edge(i,j)),z) for j,z in enumerate(zs) for i,x in enumerate(xs)]; xs[1],xs[7],zs[1],zs[7]=-.63,.63,-1.78,-3.52
    v=[(x,low(x,z)-edge(i,j)+.004*(not edge(i,j)),z) for j,z in enumerate(zs) for i,x in enumerate(xs)]; t=[q for j in range(8) for i in range(8) for q in((j*9+i,j*9+i+1,j*9+i+9),(j*9+i+1,j*9+i+10,j*9+i+9))]
    n=np.cross(np.array(v[t[60][1]])-v[t[60][0]],np.array(v[t[60][2]])-v[t[60][0]]); add('skin','buoy plate',rear,v,t if n[1]<0 else [q[::-1] for q in t],wear=belly)
    a=np.linspace(0,2*np.pi,25)[:-1]; v,t,v2,t2=[],[],[],[]
    for i in range(5):
        for j in range(3):
            x,z=(j-1)*.4,-1.98-.335*i; y=lambda r,b:low(x+r*np.cos(b),z+r*np.sin(b)); k=len(v); v+=[(x,low(x,z)-.036,z)]+[(x+.118*np.cos(b),y(.118,b)-.036,z+.118*np.sin(b)) for b in a]; t+=[(k,k+1+q,k+1+(q+1)%24) for q in range(24)]
            k=len(v2); v2+=[(x+r*np.cos(b),y(r,b)-h,z+r*np.sin(b)) for r,h in((.150,.028),(.143,.046),(.120,.046),(.117,.030)) for b in a]; t2+=[q for m in range(3) for c in range(24) for q in((k+m*24+c,k+m*24+24+c,k+m*24+(c+1)%24),(k+m*24+(c+1)%24,k+m*24+24+c,k+m*24+24+(c+1)%24))]
    add('black','buoy tubes',rear,v,t); n=np.cross(np.array(v2[t2[50][1]])-v2[t2[50][0]],np.array(v2[t2[50][2]])-v2[t2[50][0]]); add('dark','buoy rings',rear,v2,t2 if n[1]<0 else [q[::-1] for q in t2])
    for s,side in((-1,'L'),(1,'R')):
        for z,part in((7.2,fuselage),(-7.8,rear)): box('skin',f'feeler {side} {part}',part,[(s*.5+e*.02,low(s*.5,z)+.03,z+q) for e in(-1,1) for q in(0,-.5)]+[(s*.5+e*.01,-2.42,z+q) for e in(-1,1) for q in(-.25,-.5)],wear=belly)
        loft('dark','feeler pod '+side,'wingtip_'+side,[(-1.95,s*17.35,1.0,.02,.02),(-2.1,s*17.35,1.0,.09,.09),(-3.9,s*17.35,1.02,.09,.09),(-4.1,s*17.35,1.02,.02,.02)])
    d=struct.pack('<B',len(made))
    for name,part,wears,v,n,uv,t in made:
        d+=b''.join(struct.pack('<B',len(q))+q.encode() for q in(name,part))+struct.pack('<?H',wears,len(v))+np.concatenate([v,n,uv],1).astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
    pack.write(os.path.join(out,'p220m.bin'),d); pickle.dump(made,open(WORK+'p220m_shapes.pkl','wb')); print(len(made),'shapes',sum(len(q[6]) for q in made),'faces')
