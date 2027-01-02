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
if 'shapes' in which:
    belly=(.9,-1.75,-6.); fuselage,rear='fuselage_F','fuselage_R'
    loft('skin','magnetic boom','tail',[(-17.2,0,.62,.55,.55),(-18.4,0,.66,.42,.42),(-19.1,0,.69,.30,.30),(-19.7,0,.71,.2,.2),(-22.6,0,.74,.145,.145),(-23.1,0,.745,.12,.12),(-23.3,0,.745,.06,.06),(-23.34,0,.745,.01,.01)],wear=belly)
    loft('dark','boom ring','tail',[(-20.0,0,.713,.195,.195),(-20.01,0,.713,.205,.205),(-20.06,0,.714,.205,.205),(-20.07,0,.714,.195,.195)])
    loft('dark','sea radar',fuselage,[(13.3,0,-1.75,.05,.05),(13.15,0,-1.85,.45,.28),(12.8,0,-1.95,.72,.46),(12.2,0,-2.0,.86,.60),(11.4,0,-2.0,.88,.64),(10.7,0,-1.98,.82,.56),(10.2,0,-1.92,.62,.38),(9.8,0,-1.82,.3,.18),(9.6,0,-1.75,.05,.05)])
    loft('skin','camera mount',fuselage,[(14.95,0,-1.72,.02,.02),(14.94,0,-1.72,.27,.25),(14.35,0,-1.72,.27,.25),(14.34,0,-1.72,.02,.02)],wear=belly)
    loft('black','camera',fuselage,[(14.65+.3*np.cos(a),0,-2.02,max(.3*np.sin(a),.005),max(.3*np.sin(a),.005)) for a in np.linspace(0,np.pi,9)])
    box('skin','buoy plate',rear,[(x,y,z) for x in(-.62,.62) for y in(-1.62,-1.97) for z in(-4.9,-3.0)],wear=belly)
    a=np.linspace(0,2*np.pi,21)[:-1]; v,t=[],[]
    for i in range(5):
        for j in range(3): x,z,k=(j-1)*.4,-3.22-.37*i,len(v); v+=[(x,-1.975,z)]+[(x+.125*np.cos(b),-1.975,z+.125*np.sin(b)) for b in a]; t+=[(k,k+1+q,k+1+(q+1)%20) for q in range(20)]
    add('black','buoy tubes',rear,v,t)
    for s,side in((-1,'L'),(1,'R')):
        for z,part in((7.2,fuselage),(-7.8,rear)): box('skin',f'feeler {side} {part}',part,[(s*.5+e*.02,-2.02,z+q) for e in(-1,1) for q in(0,-.5)]+[(s*.5+e*.01,-2.42,z+q) for e in(-1,1) for q in(-.25,-.5)],wear=belly)
        loft('dark','feeler pod '+side,'wingtip_'+side,[(-1.95,s*17.35,1.0,.02,.02),(-2.1,s*17.35,1.0,.09,.09),(-3.9,s*17.35,1.02,.09,.09),(-4.1,s*17.35,1.02,.02,.02)])
    d=struct.pack('<B',len(made))
    for name,part,wears,v,n,uv,t in made:
        d+=b''.join(struct.pack('<B',len(q))+q.encode() for q in(name,part))+struct.pack('<?H',wears,len(v))+np.concatenate([v,n,uv],1).astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
    pack.write(os.path.join(out,'p220m.bin'),d); pickle.dump(made,open(WORK+'p220m_shapes.pkl','wb')); print(len(made),'shapes',sum(len(q[6]) for q in made),'faces')
