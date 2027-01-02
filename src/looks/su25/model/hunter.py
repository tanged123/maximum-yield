"""The Su-39's own shapes over the Su-25's: humped spine, blunt nose with the sight's window, radar pod, jammer's fairing.
    python3 hunter.py <folder of the .bin files>    writes su39.bin; hunter_paint.py writes its paint

They lie over the Su-25's hull and borrow its places on the sheet, so a livery for the Su-25 fits both. A shape's name is
"<material>|<what it is>", with "skin" for those that wear the livery, and its part is the game's part that carries it off."""
import sys
from forms import *
from model import *
import hull
from cut import BODY,outside
from scipy.interpolate import PchipInterpolator as Smooth
import bpy  # brings mathutils
from mathutils.bvhtree import BVHTree
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../tank-pack/model'))
import kit

x=outside('Fuselage'); h={q['name']:q for q in hull.hull()}['Fuselage']
AT=h['v']@x['m'][:3,:3].T+x['m'][:3,3]; FACES=np.concatenate(h['tris']); UV=h['uv']; TREE=BVHTree.FromPolygons(AT.tolist(),FACES.tolist())
made=[]
def place(centre,way):
    """where on the sheet the old hull lies under a point, seen from the middle outwards"""
    hit=TREE.ray_cast(tuple(centre+way*4),tuple(-way))
    if hit[0] is None: hit=TREE.find_nearest(tuple(centre+way*.6))
    t=FACES[hit[2]]; a=np.stack([AT[t[1]]-AT[t[0]],AT[t[2]]-AT[t[0]]],1); q=np.linalg.lstsq(a,np.array(hit[0])-AT[t[0]],rcond=None)[0]
    return UV[t[0]]+q[0]*(UV[t[1]]-UV[t[0]])+q[1]*(UV[t[2]]-UV[t[0]])
def part_at(z): return BODY[1][int(np.searchsorted(BODY[0],z))]
def sheet(P,Q,name,flip):
    """rows along the hull, cut where the hull itself breaks. The normals come from the whole sheet, so a cut doesn't show."""
    n=np.cross(np.gradient(P,axis=0),np.gradient(P,axis=1)); n/=np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-9); n=-n if flip else n
    z=P[:,0,2]; middles=(z[1:]+z[:-1])/2; owners=np.array([part_at(m) for m in middles])
    for part in dict.fromkeys(owners):
        rows=np.flatnonzero(owners==part); a,b=rows[0],rows[-1]+2; w=P.shape[1]; i=np.arange((b-a)*w).reshape(b-a,w)
        t=np.concatenate([np.stack([i[:-1,:-1],i[1:,:-1],i[1:,1:]],-1).reshape(-1,3),np.stack([i[:-1,:-1],i[1:,1:],i[:-1,1:]],-1).reshape(-1,3)])
        made.append((f'skin|{name} {part or "middle"}',part,True,P[a:b].reshape(-1,3),n[a:b].reshape(-1,3),Q[a:b].reshape(-1,2),t[:,::-1] if flip else t))
def own(p,material,name,part,box=(640,404,1000,478)):
    v,n=[],[]
    for f in p.f:
        q=p.v[f]; up=kit.newell(q); up=up/max(np.linalg.norm(up),1e-9)
        for i in range(1,len(f)-1): v+=[q[0],q[i],q[i+1]]; n+=[up]*3
    v,n=np.array(v),np.array(n)
    if p.smooth>30:   # corners in one place share a normal where their faces are nearly level
        g=np.unique(np.round(v,4),axis=0,return_inverse=True)[1].ravel(); m=np.zeros((g.max()+1,3)); np.add.at(m,g,n); m=m[g]; m/=np.maximum(np.linalg.norm(m,axis=1,keepdims=True),1e-9); n=np.where(((m*n).sum(1)>.8)[:,None],m,n)
    lo,hi=v.min(0),v.max(0); a=(v-lo)/np.maximum(hi-lo,1e-6); round_=np.abs(np.arctan2(v[:,0]-(lo+hi)[0]/2,v[:,1]-(lo+hi)[1]/2))/np.pi
    x0,y0,x1,y1=box; uv=np.c_[(x0+(x1-x0)*a[:,2])/1400,1-(y0+(y1-y0)*(round_ if p.smooth>30 else a[:,1]))/1400]     # a plain stretch of the belly's paint
    made.append((f'{material}|{name}',part,material=='skin',v,n,uv,np.arange(len(v)).reshape(-1,3)))
turned=lambda points,at: kit.turned(points,20,'z',at,smooth=50)

def spine():
    Z=[2.72,2.45,2.1,1.7,1.2,.6,0,-.7,-1.4,-2.1,-2.8,-3.4,-3.9]; top=[1.37,1.50,1.60,1.645,1.64,1.59,1.52,1.43,1.335,1.23,1.11,.97,.80]
    half=[.43,.435,.44,.44,.435,.42,.40,.375,.345,.31,.27,.22,.15]; foot=[.60,.60,.60,.60,.62,.62,.62,.62,.60,.60,.58,.56,.55]
    z=np.unique(np.round(np.r_[np.linspace(-3.9,2.72,60),[a for a in BODY[0] if -3.9<a<2.72]],4))[::-1]
    top,half,foot=[Smooth(Z[::-1],a[::-1])(z) for a in (top,half,foot)]; turn=np.linspace(0,np.pi/2,13)
    for s in (-1,1):
        P=np.array([[(s*half[i]*np.cos(a)**.85,foot[i]+(top[i]-foot[i])*np.sin(a)**.80,z[i]) for a in turn] for i in range(len(z))])
        b=np.radians(25+64.5*turn/(np.pi/2)); Q=np.array([[place(np.array([0,.3,k]),np.array([s*np.cos(c),np.sin(c),0])) for c in b] for k in z]); sheet(P,Q,'spine '+'LR'[s>0],s<0)
def nose():
    """the old outline, made fuller towards a blunt end"""
    zn=[5.25,5.5,5.8,6.1,6.4,6.65,6.85,6.97,7.03]; K=([.585,.555,.52,.475,.415,.345,.265,.17,.08],[-.475,-.475,-.475,-.47,-.455,-.43,-.39,-.33,-.25],[.505,.50,.49,.475,.445,.40,.335,.245,.14])
    z=np.r_[5.25,5.35,np.linspace(5.45,6.85,17),6.91,6.95,6.99,7.02,7.03]; up,down,half=[Smooth(zn,a)(z) for a in K]; turn=np.linspace(-np.pi/2,np.pi/2,21); cy,height=(up+down)/2,(up-down)/2
    for s in (-1,1):
        P=np.array([[(s*half[i]*abs(np.cos(a))**.80,cy[i]+height[i]*np.sign(np.sin(a))*abs(np.sin(a))**.88,z[i]) for a in turn] for i in range(len(z))])
        Q=np.array([[place(np.array([0,.02,min(k,6.55)]),np.array([s*np.cos(c),np.sin(c),0])) for c in np.clip(turn,-1.555,1.555)] for k in z]); sheet(P,Q,'nose '+'LR'[s>0],s>0)
    own(kit.hull([(.155*e,y,w) for e in (-1,1) for y,w in ((-.27,7.02),(.09,7.015),(-.27,6.75),(.09,6.75))]),'dark','window frame','nose')
    own(kit.hull([(.125*e,y,w) for e in (-1,1) for y,w in ((-.235,7.028),(.055,7.023),(-.235,6.95),(.055,6.95))]),'glass','sight window','nose')
def fittings():
    pod=(0,-1.17,0); own(turned([(-1.75,0),(-1.72,.09),(-1.35,.22),(-.9,.275),(1.15,.275),(1.17,.28),(1.20,.28)],pod),'skin','radar pod','fuselage_F')
    own(turned([(1.20,.272),(1.55,.255),(1.85,.20),(2.05,.12),(2.12,.05),(2.13,0)],pod),'radome','radar nose','fuselage_F')
    own(kit.slab([(-1.0,-.95),(-.8,-.66),(.9,-.66),(1.05,-.95)],-.075,.075),'skin','pod pylon','fuselage_F')
    own(turned([(-8.05,0),(-8.04,.085),(-7.95,.125),(-7.3,.15),(-6.4,.14),(-5.9,.07),(-5.7,0)],(0,.70,0)),'dark','jammer','tail')
def shapes():
    if not made: spine(); nose(); fittings()
    return made
if __name__=='__main__':
    p=shapes(); [print('%-28s %-11s %5d faces'%(q[0],q[1] or 'the middle',len(q[6]))) for q in p]; pack.write(os.path.join(sys.argv[1],'su39.bin'),models(p))
