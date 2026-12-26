"""New fittings and finer edges, built in metres on the aircraft and joined to the mod's own parts.
apply(aircraft, parts) returns the parts with the new shapes; changed(aircraft, parts) only those that changed."""
import os
WORK=os.environ['LOOKS_WORK']
import re,numpy as np
from render import world,nrm
from mathutils.bvhtree import BVHTree
from mathutils import Vector
unit=lambda v: v/max(np.linalg.norm(v),1e-12)
SW={'rubber':0,'steel':1,'dark':2,'glass':3,'red':4,'gold':5,'light':6,'grey':7}      # colour patches on the sheet, painted by swatches.py
PLACE={'centurion':(0,0),'praetor':(0,0)}
def swatch(d,n):
    import json; x,y,c=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'swatch.json')))[d]; i=SW[n]; return np.array([(x+(i%4+.5)*c)/4096,1-(y+(i//4+.5)*c)/4096])
# --- building blocks: (points, triangles), outside faces counter-clockwise in Unity's left-handed way
def grid(P,close_u=False):
    """P[row,col,3]"""
    r,c=P.shape[:2]; i=np.arange(r*c).reshape(r,c); j=np.roll(i,-1,1) if close_u else i[:,1:]; a=i if close_u else i[:,:-1]
    q=np.stack([a[:-1],j[:-1],j[1:],a[1:]],-1).reshape(-1,4); return P.reshape(-1,3),np.concatenate([q[:,[0,1,2]],q[:,[0,2,3]]])
def revolve(prof,o,ax,n=20,up=None):
    """prof: (along, radius) pairs"""
    ax=unit(ax); u=unit(np.cross(ax,(0,1,0) if abs(ax[1])<.9 else (1,0,0))); v=np.cross(ax,u); a=np.linspace(0,2*np.pi,n,endpoint=False); ring=np.cos(a)[:,None]*u+np.sin(a)[:,None]*v
    return grid(np.array([o+ax*z+ring*r for z,r in prof]),True)
def blob(o,f,s,n,L,W,H,nose=.38,m=18,k=14,sharp=1.):
    """half a drop lying on the skin: L long along f, W wide along s, H high along n"""
    t=np.linspace(0,1,m); w=np.where(t<nose,np.sqrt(np.clip(1-(1-t/nose)**2,0,1)),np.cos((t-nose)/(1-nose)*np.pi/2)**sharp); a=np.linspace(-.12*np.pi,1.12*np.pi,k)
    return grid(np.array([[o+f*L*(nose-q)+s*np.cos(b)*W/2*g+n*np.sin(b)*H*g for b in a] for q,g in zip(t,w)]))
def fin(o,f,s,n,c,h,sweep,taper=.6,th=.1):
    """blade aerial or vortex vane: root chord c, height h"""
    x=np.array([0,.06,.2,.5,.8,1.,1.,.8,.5,.2,.06]); y=np.array([0,.55,1,.9,.45,.12,-.12,-.45,-.9,-1,-.55])*th*c/2; R=[]
    for q in(-.06,.5,.97,1.):
        cc=c*(1-(1-taper)*q)*(1 if q<1 else .9); R.append([o+n*h*q-f*(sweep*h*q+a*cc)+s*b*(1 if q<1 else .15) for a,b in zip(x,y)])
    R=np.array(R); p,t=grid(R,True); e=len(p); cap=np.array([[e,e+i,e+i+1] for i in range(1,10)]); return np.concatenate([p,p[-11:]]),np.concatenate([t,cap])          # the tip has corners of its own, to look flat
def tube(pts,r,k=8):
    pts=np.asarray(pts,float); d=np.gradient(pts,axis=0); R=[]; ref=np.array([.3,.8,.52])
    for p,q in zip(pts,d): q=unit(q); u=unit(np.cross(q,ref)); v=np.cross(q,u); a=np.linspace(0,2*np.pi,k,endpoint=False); R.append(p+r*(np.cos(a)[:,None]*u+np.sin(a)[:,None]*v))
    return grid(np.array(R),True)
def box(o,f,s,n,L,W,H,b=.12):
    """a plate with bevelled edges"""
    R=[]
    for h,g in((-.4,1),(1-b*2,1),(1,1-b)): R.append([o+f*x*L/2*g+s*y*W/2*g+n*H*h for x,y in((1,1),(1,-1),(-1,-1),(-1,1))])
    p,t=grid(np.array(R),True); return p,np.concatenate([t,[[8,9,10],[8,10,11]]])
def orient(p,t,centre=None,out=None):
    """turns every face outwards (Unity draws clockwise ones, so cross products point out as stored)"""
    e1=p[t[:,1]]-p[t[:,0]];e2=p[t[:,2]]-p[t[:,0]]; f=np.cross(e1,e2); c=p[t].mean(1)-(p.mean(0) if centre is None else centre)
    if out is not None: s=(f*out).sum()
    else: s=(f*c).sum()
    return t if s>0 else t[:,::-1]
class Skin:
    """the painted outside of the aircraft: where a ray meets it, and the sheet's coordinates there"""
    def __init__(s,d,xs):
        s.d=d;V=[];T=[];U=[];O=[];b=0; s.xs={x['path']:x for x in xs}
        for i,x in enumerate(xs):
            w=world(x)
            for t,m in zip(x['tris'],x['mats']):
                if m==d.capitalize()+'_skin' and len(t):
                    f=np.cross(w[t[:,1]]-w[t[:,0]],w[t[:,2]]-w[t[:,0]])*np.sign(np.linalg.det(x['m'][:3,:3])); N=nrm(x)[t].mean(1); T.append(t+b); O+=[x['path']]*len(t)
            V.append(w);U.append(x['uv'] if x['uv'] is not None else np.zeros((len(w),2)));b+=len(w)
        s.V=np.concatenate(V);s.U=np.concatenate(U);s.T=np.concatenate(T);s.O=np.array(O); s.tree=BVHTree.FromPolygons(s.V.tolist(),s.T.tolist())
    def hit(s,o,d):
        p,n,i,_=s.tree.ray_cast(Vector(o),Vector(unit(np.asarray(d,float))))
        if p is None: return None
        n=np.array(n); d=np.asarray(d); n=-n if n@d>0 else n; return np.array(p),n,s.O[i]
    def side(s,z,a,cy=-.2,sd=1):
        """hull point at height angle a (degrees above level) seen from side sd"""
        a=np.radians(a); v=np.array([sd*np.cos(a),np.sin(a),0]); return s.hit(np.array([0,cy,z])+v*40,-v)
    def uv(s,p,t):
        """sheet places for a new fitting: a small patch of the skin beneath its middle, so it has the paint around it"""
        q,_,j,_=s.tree.find_nearest(Vector(p.mean(0))); q=np.array(q); tri=s.V[s.T[j]]; u=s.U[s.T[j]]; e1,e2=tri[1]-tri[0],tri[2]-tri[0]; G=np.linalg.inv(np.array([[e1@e1,e1@e2],[e1@e2,e2@e2]])+np.eye(2)*1e-12)
        r=np.concatenate([[q],q+(p-p.mean(0))*.25])-tri[0]; ab=np.stack([r@e1,r@e2],1)@G; w=u[0]+ab[:,:1]*(u[1]-u[0])+ab[:,1:]*(u[2]-u[0]); return (w[0]+np.clip(w[1:]-w[0],-.006,.006))[t]
class Kit:
    def __init__(s,d,xs): s.d=d; s.skin=Skin(d,xs); s.new={}; s.xs=xs
    def add(s,host,shape,look='skin',out=None,centre=None,flat=False):
        p,t=shape; t=orient(p,t,centre,out); s.new.setdefault(host,[]).append((p,t,look,flat))
    def done(s):
        res={}
        for host,items in s.new.items():
            x=s.skin.xs[host]; im=np.linalg.inv(x['m'][:3,:3]); det=np.sign(np.linalg.det(x['m'][:3,:3])); P=[x['v']];N=[x['n']];U=[x['uv']];b=len(x['v']); k=[i for i,m in enumerate(x['mats']) if m.endswith('_skin')][0]; extra=[]
            for p,t,look,flat in items:
                f=np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]]); 
                if look=='skin':          # own corners for each face, since each has its place on the sheet
                    n=np.zeros_like(p); [np.add.at(n,t[:,c],f) for c in range(3)]; n/=np.maximum(np.linalg.norm(n,axis=1),1e-12)[:,None]; uv=s.skin.uv(p,t).reshape(-1,2); pp=p[t].reshape(-1,3); nn=n[t].reshape(-1,3); tt=np.arange(len(pp)).reshape(-1,3)
                    key=np.round(np.concatenate([pp,uv*40],1),4); _,i,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); pp,nn,uv=pp[i],nn[i],uv[i]; tt=inv.reshape(-1,3)
                elif flat: pp=p[t].reshape(-1,3); nn=np.repeat(f/np.maximum(np.linalg.norm(f,axis=1),1e-12)[:,None],3,0); tt=np.arange(len(pp)).reshape(-1,3); uv=np.tile(swatch(s.d,look),(len(pp),1))
                else: n=np.zeros_like(p); [np.add.at(n,t[:,c],f) for c in range(3)]; nn=n/np.maximum(np.linalg.norm(n,axis=1),1e-12)[:,None]; pp,tt=p,t; uv=np.tile(swatch(s.d,look),(len(pp),1))
                tt=tt[np.linalg.norm(np.cross(pp[tt[:,1]]-pp[tt[:,0]],pp[tt[:,2]]-pp[tt[:,0]]),axis=1)>1e-9]          # no faces without a surface
                g=np.cross(pp[tt[:,1]]-pp[tt[:,0]],pp[tt[:,2]]-pp[tt[:,0]]); g/=np.maximum(np.linalg.norm(g,axis=1),1e-12)[:,None]; odd=np.where((g*nn[tt].sum(1)).sum(1)<.3)[0]
                if len(odd):          # on sharp edges the rounded shading would light a face from behind: such faces get corners of their own
                    c=tt[odd].ravel(); tt=tt.copy(); tt[odd]=np.arange(len(pp),len(pp)+len(c)).reshape(-1,3); pp=np.concatenate([pp,pp[c]]); uv=np.concatenate([uv,uv[c]]); nn=np.concatenate([nn,np.repeat(g[odd],3,0)])
                P.append((pp-x['m'][:3,3])@im.T); q=nn@x['m'][:3,:3]; N.append(q/np.maximum(np.linalg.norm(q,axis=1),1e-12)[:,None]); U.append(uv); extra.append((tt if det>0 else tt[:,::-1])+b); b+=len(pp)
            tris=list(x['tris']); tris[k]=np.concatenate([tris[k]]+extra); assert b<65535,(host,b); res[host]=dict(x,v=np.concatenate(P),n=np.concatenate(N),uv=np.concatenate(U),tris=tris)
        return res
def frame(n,f=(0,0,1)):
    n=unit(n); f=np.asarray(f,float); f=unit(f-n*(f@n)); return f,np.cross(n,f),n
def build(d,xs):
    K=Kit(d,xs); s=K.skin; k={'centurion':1.,'praetor':1.5}[d]; root={'centurion':'/Centurion/','praetor':'/Praetor/'}[d]
    at={'centurion':dict(chin=16.45,cheek=11.7,probe=16.6,mws=12.7,spine=[7.4,-3.2,-9.],belly=[10.4,-1.,-9.8],tailz=-15.2,flare=-13.4,cy=-.6),
        'praetor':dict(chin=30.8,cheek=24.3,probe=31.1,mws=25.8,spine=[21.,-6.,-14.],belly=[19.,8.,-16.5],tailz=-22.6,flare=-24.,cy=-.8)}[d]
    F=np.array([0,0,1.])
    def put(h,fn):
        if h is None: print('no skin there'); return
        p,n,host=h; f,sd,n=frame(n); fn(p,f,sd,n,host)
    for sd in(-1,1):
        # chin sensor turrets, as on the B-52: a fat fairing and a ball with a window looking ahead
        def chin(p,f,s_,n,h):
            n=unit(np.array([0,-1.,0])*.75+n*.25); f,s_,n=frame(n); K.add(h,blob(p-n*.05*k,f,s_,n,1.9*k,.82*k,.30*k,.3),out=None,centre=p-n*.4)
            o=p+f*.18*k+n*.16*k; a=np.linspace(-.35*np.pi,.5*np.pi,12); K.add(h,revolve([(np.sin(q)*.31*k,np.cos(q)*.31*k) for q in a],o,n,24),'dark',centre=o)
            w=unit(f*.92+n*.38); K.add(h,revolve([(.255*k,.205*k),(.318*k,.2*k),(.325*k,.17*k)],o,w,22),'steel',centre=o); K.add(h,revolve([(.318*k,.172*k),(.322*k,.09*k),(.324*k,.0005)],o,w,22),'glass',out=None,centre=o)
        put(s.side(at['chin'],-52,at['cy'],sd),chin)
        # antenna fairings on the cheeks and beside the tail
        def cheek(p,f,s_,n,h): K.add(h,blob(p-n*.03*k,f,s_,n,2.5*k,.62*k,.21*k,.34),centre=p-n*.5)
        put(s.side(at['cheek'],-12,at['cy'],sd),cheek)
        # missile warning eyes: a collar and a glass dome
        def eye(p,f,s_,n,h):
            K.add(h,revolve([(-.05*k,.20*k),(.05*k,.19*k),(.075*k,.15*k),(.07*k,.115*k)],p,n,22),'grey',centre=p-n*.1); a=np.linspace(0,np.pi/2,7); K.add(h,revolve([(.05*k+np.sin(q)*.09*k,max(np.cos(q)*.115*k,.0005)) for q in a],p,n,20),'gold',centre=p)
        put(s.side(at['mws'],14,at['cy'],sd),eye); put(s.side(at['tailz'],24,at['cy']+.5,sd),eye)
        # air data probes: a base plate and a bent tube
        for dz,a in((0,2),(-.42,-7)):
            def probe(p,f,s_,n,h):
                K.add(h,box(p,f,s_,n,.26*k,.10*k,.016*k),'steel',centre=p-n*.1); o=p+n*.0; K.add(h,tube([o,o+n*.07*k,o+n*.12*k+f*.03*k,o+n*.135*k+f*.10*k,o+n*.135*k+f*.34*k],.013*k),'steel',centre=None)
            put(s.side(at['probe']+dz*k,a,at['cy'],sd),probe)
        # flare and chaff dispensers: plates with rows of cartridge lids
        def flare(p,f,s_,n,h):
            K.add(h,box(p,f,s_,n,.96*k,.52*k,.02*k,.05),'dark',centre=p-n*.1)
            for i in range(9):
                for j in range(5): K.add(h,box(p+f*(i-4)*.1*k+s_*(j-2)*.094*k+n*.018*k,f,s_,n,.078*k,.072*k,.01*k,.1),'grey',centre=p-n*.1,flat=True)
        for i in(0,1): put(s.side(at['flare']-i*1.15*k,-30,at['cy'],sd),flare)
        # vortex generators in rows on the wings, where the outer sections slide inside and not over
        for i in range(26 if d=='praetor' else 20):
            x=np.linspace(*((5.2,18.6) if d=='centurion' else (6.,34.)),26 if d=='praetor' else 20)[i]; fr=s_fr(s,sd*x)
            if fr is None: continue
            h=s.hit((sd*x,30,fr),(0,-1,0))
            if h and ('wing_root' in h[2] or 'wing_outer' in h[2]) and h[1][1]>.6:
                f,sv,n=frame(h[1]); a=np.radians(16*(1 if i%2 else -1)); f=f*np.cos(a)+sv*np.sin(a); sv=np.cross(n,f); K.add(h[2],fin(h[0]+f*.1*k,f,sv,n,.20*k,.075*k,.8,.55,.07),'skin' if 0 else 'grey')
        # vanes on the engine cowls
    for z in at['spine']: put(s.hit((.8*k,40,z),(0,-1,0)),lambda p,f,s_,n,h: K.add(h,fin(p+f*.2*k,f,s_,n,.42*k,.36*k,.55,.55,.11)))
    for z in at['belly']: put(s.hit((1.95*k,-40,z),(0,1,0)),lambda p,f,s_,n,h: K.add(h,fin(p+f*.2*k,f,s_,n,.40*k,.34*k,.6,.55,.11)))
    engines(K,d,k); return K.done()
_FR={}
def s_fr(s,x):
    """a fifth of the way back on the wing at this span"""
    z=[q for q in np.arange(14,-8,-.12) if (h:=s.hit((x,30,q),(0,-1,0))) and re.search('wing_(root|outer)_.$',h[2])]
    return max(z)-.17*(max(z)-min(z)) if len(z)>8 else None
def engines(K,d,k):
    for x in K.xs:
        n=x['path'].split('/')[-1]
        if not re.match(r'nacelle_\d$',n): continue
        w=world(x); fan=[y for y in K.xs if re.search(r'fan_%s_mesh'%n[-1],y['path'])]; c=world(fan[0]); c=(c.max(0)+c.min(0))/2 if fan else (w.max(0)+w.min(0))/2
        sk=x['tris'][[i for i,m in enumerate(x['mats']) if m.endswith('_skin')][0]]; r=np.hypot(w[:,0]-c[0],w[:,1]-c[1]); own=np.unique(sk); z0=w[own][:,2].min()
        e=own[(w[own][:,2]<z0+.12*k)&(r[own]>1.2)]; R=np.percentile(r[e],92); print(n,'axis',c.round(2),'rear z',round(z0,2),'radius',np.percentile(r[e],[5,50,95]).round(2))
        # soft teeth on the rear edge of the cowl, to quieten the jet
        m=18; P=[];a=np.linspace(0,2*np.pi,m*10,endpoint=False); wave=.5-.5*np.cos(a*m)
        for q,dr in((-.10,.012),(0,.012),(.55,-.012),(1,-.035),(.55,-.055),(0,-.06),(-.10,-.06)):
            L=.34*k*wave*max(q,0)+(.10*k*q if q<0 else 0); rr=R+dr*k*1.; P.append(np.stack([c[0]+rr*np.cos(a),c[1]+rr*np.sin(a),np.full_like(a,z0+.02*k)-L],1) if q>=0 else np.stack([c[0]+rr*np.cos(a),c[1]+rr*np.sin(a),np.full_like(a,z0+.12*k)],1))
        p,t=grid(np.array(P),True); mid=np.array([c[0],c[1],z0]); o=p.mean(0)
        f=np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]]); q=p[t].mean(1)-mid; q[:,2]=0; half=len(t)//2; fl=np.arange(len(t))%(len(t)//2)<(m*10*3); s1=(f[fl]*q[fl]).sum(); K.new.setdefault(x['path'],[]).append((p,t if s1>0 else t[:,::-1],'grey',False))
        for sd in(-1,1):          # a vane on each shoulder of the cowl
            a=np.radians(90-sd*52); v=np.array([np.cos(a),np.sin(a),0]); h=K.skin.hit(np.array([c[0],c[1],c[2]-1.3*k])+v*(R+.9),-v)
            if h and 'nacelle' in h[2]: f,sv,nn=frame(h[1]); K.add(h[2],fin(h[0]+f*.5*k,f,sv,nn,1.15*k,.30*k,1.7,.45,.035))
def apply(d,xs):
    new=build(d,xs); return [new.get(x['path'],x) for x in xs]
