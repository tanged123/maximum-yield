"""The landing gear's new movement, for the left side (right = mirrored) and the nose. p: 0 down, 1 up."""
from model import *
from comp import comps
from scipy.spatial.transform import Rotation as Ro
import wheels,bays
PV=np.array([-.959,-.452,-.476]); 
WC=np.array([-1.248,-1.3,-.63]); NW=np.array([-.055,-1.434,2.874])
ease=lambda t:(lambda t:t*t*t*(t*(6*t-15)+10))(np.clip(t,0,1))
soft=lambda t:(lambda t:t*t*(3-2*t))(np.clip(t,0,1))
win=lambda p,a,b:(p-a)/(b-a)
KEYS=np.loadtxt(os.path.join(os.path.dirname(os.path.abspath(__file__)),'keys.txt'))
def travel(t,e=.22):                    # even speed with a soft start and stop
    t=float(np.clip(t,0,1)); v=1/(1-e)
    f=lambda t:v*e*((t/e)**3-.5*(t/e)**4)
    return f(t) if t<e else 1-f(1-t) if t>1-e else v*(t-e/2)
def legrot(l):
    x=travel(l)*(len(KEYS)-1); i=min(int(x),len(KEYS)-2); f=x-i
    p0,p1,p2,p3=(KEYS[min(max(i+j,0),len(KEYS)-1)] for j in(-1,0,1,2))
    q=.5*(2*p1+(p2-p0)*f+(2*p0-5*p1+4*p2-p3)*f*f+(3*p1-p0-3*p2+p3)*f**3); return Ro.from_quat(q/np.linalg.norm(q))
def tuck(l,c):                       # a tyre without load is a little smaller; it lets the wheel through the opening
    k=1-.07*soft(l/.4); m=np.eye(4)*k; m[3,3]=1; m[:3,3]=np.array(c)*(1-k); return m
def slide(l):                          # the leg moves inboard along its hinge pin on the way up
    m=np.eye(4); m[0,3]=.03*soft((l-.05)/.35); return m
def about(R,c):
    m=np.eye(4); m[:3,:3]=R.as_matrix(); m[:3,3]=c-m[:3,:3]@c; return m
def axis(a,d): a=np.array(a,float); return Ro.from_rotvec(np.radians(d)*a/np.linalg.norm(a))
def pt(m,v): return m[:3,:3]@v+m[:3,3]
def aim(a0,b0,a,b,side=(1,0,0),stretch=False,at='a'):
    """moves a rod that ran from a0 to b0 so that it runs from a towards b (or ends at b)"""
    def fr(u):
        u=u/np.linalg.norm(u); y=np.cross(u,side); y/=np.linalg.norm(y); return np.stack([np.cross(y,u),y,u],1)
    u0,u=np.subtract(b0,a0),np.subtract(b,a); k=np.linalg.norm(u)/np.linalg.norm(u0) if stretch else 1
    M=fr(u)@np.diag([1,1,k])@fr(u0).T; m=np.eye(4); m[:3,:3]=M; m[:3,3]=(a-M@a0) if at=='a' else (b-M@b0); return m
RA,RB=np.array([-1.05,-.23,-.32]),np.array([-.975,-.769,-.128])
L0,J0,B0,F0=np.array([-.957,-.745,-.136]),np.array([-.588,-.501,-.052]),np.array([-.158,-.173,.021]),np.array([-.205,-.174,.500])
def knee(a,b,la,lb,hint):
    d=b-a; n=np.linalg.norm(d); u=d/n; n=np.clip(n,abs(la-lb)*1.001,(la+lb)*.9995); x=(la*la-lb*lb+n*n)/2/n; h=np.sqrt(max(0,la*la-x*x)); w=hint-u*np.dot(hint,u); return a+u*x+w/np.linalg.norm(w)*h
KH=np.array([.0,-.25,1.])
def doors(p):
    o=soft(win(p,0,.18))*(1-soft(win(p,.80,1)))        # the ones that only open for the passage
    back=(84+16*soft(win(p,0,.18)))*(1-soft(win(p,.80,1)))
    return dict(front=o,back=back)
H={'GearDoorFrontLeft':((-.42,-.73,.27),(.053,.071,.996),100),'GearDoorUpLeft':((-1.2,-.51,-.36),(-.034,.076,.997),-130),'GearDoorBackLeft':((-.42,-.73,.27),(-.023,-.045,-.999),-1.),
   'GearDoorNoseBack':((.26,-.61,2.7),(.007,-.049,-.999),-90),'GearDoorNoseFront':((.26,-.6,3.04),(0,-.029,-1.),-90)}
def lift(rise,hinge,wheel):
    """how many degrees an arm turns to raise its wheel by so many metres"""
    d=wheel-hinge; R=np.hypot(d[1],d[2]); s=-d[1]/R; return np.degrees(np.arcsin(s)-np.arcsin(np.clip(s-rise/R,-1,1)))
AH=np.array([-.96,-.91,-.12]); DA,DB=np.array([-.959,-.533,-.543]),np.array([-.959,-1.103,-.277])      # the arm's hinge; the damper's ends on leg and arm
# comp is how far the ground pushes a wheel up, in metres
def main_left(p,comp=0.):
    l=win(p,.15,.80); L=slide(l)@about(legrot(l),PV); I=np.eye(4); A=L@about(axis((1,0,0),lift(comp,AH,WC)),AH); da,db=pt(L,DA),pt(A,DB)
    lp=pt(L,L0); j=knee(lp,B0,np.linalg.norm(L0-J0),np.linalg.norm(J0-B0),KH); d=doors(p)
    M={'leg':L,'arm':A,'damperRod':aim(DA,DB,da,db),'damperTube':aim(DA,DB,da,db,at='b'),'static':I,'ramBody':aim(RA,RB,RA,pt(L,RB)),'ramRod':aim(RA,RB,RA,pt(L,RB),at='b'),
       'link1':aim(L0,J0,lp,j),'link2':aim(B0,J0,B0,j),'jack':aim(F0,J0,F0,j,stretch=True),'wheel':A@tuck(l,WC)}
    for n in('GearDoorFrontLeft','GearDoorUpLeft','GearDoorBackLeft'):
        c,a,g=H[n]; M[n]=about(axis(a,g*(d['back'] if 'Back' in n else d['front'])),np.array(c))
    return M
N0=np.array([0,-.26,3.09]); NC=np.array([0,-1.11,3.13]); NA,NB=np.array([-.058,-.215,3.32]),np.array([-.058,-.527,3.21])
SA,SB=np.array([-.058,-.802,3.247]),np.array([-.058,-.938,3.278]); FA,FB=np.array([-.0575,-.913,3.077]),np.array([-.0575,-1.089,2.8])      # the shock absorber's and the mudguard stay's ends on leg and arm
def nose(p,comp=0.):
    l=ease(win(p,.17,.80)); L=about(axis((-1,0,0),-100*l),N0); C=L@about(axis((1,0,0),lift(comp,NC,NW)),NC); b=pt(L,NB); I=np.eye(4)
    o=soft(win(p,0,.20))*(1-soft(win(p,.80,1))); f=1-soft(win(p,.80,1))
    M={'noseLeg':L,'noseArm':C,'noseWheel':C,'noseRodTop':aim(NA,NB,NA,b),'noseRodLow':aim(NA,NB,NA,b,at='b'),'noseShock':aim(SA,SB,pt(L,SA),pt(C,SB),stretch=True),'noseStay':aim(FA,FB,pt(L,FA),pt(C,FB),stretch=True),'static':I}
    for n,g in(('GearDoorNoseBack',o),('GearDoorNoseFront',f)):
        c,a,k=H[n]; M[n]=about(axis(a,k*g),np.array(c))
    return M
def ram(out,add):
    """the mod's ram is one tube that can't get shorter: its two ends stay, with a tube and a polished rod of our own between them"""
    add('ramBody','StrutUpFrontLeft'); x=out.pop(); top=np.array([-.806,-.056,-.168]); r=[]
    def fr(a,b): z=(b-a)/np.linalg.norm(b-a); y=np.cross(z,(1,0,0)); y/=np.linalg.norm(y); return np.stack([z,np.cross(y,z),y])            # a lathe's axis is x
    old,F=fr(top,RB),fr(RA,RB); s=(x['v']-top)@old[0]; turn=old.T@F
    for part,name,keep,a0,o,prof in(('ramBody','RamTube',s<.137,top,RA,[(.10,.030,1),(.105,.050,1),(.355,.050,1),(.36,.056,1),(.395,.056,1),(.40,.050,1),(.40,.024,1)]),
                                    ('ramRod','RamRod',s>.665,RB,RB,[(-.415,0,1),(-.415,.024,1),(-.085,.024,1),(-.08,.036,1),(-.02,.036,1),(-.012,.028,1)])):
        p,n,u,t=wheels.lathe(prof,20,True); w=keep[x['t']].all(1); k=len(x['v'])
        i=np.concatenate([x['t'][w],t+k]); v=np.concatenate([(x['v']-a0)@turn+o,p@F+o]); nn=np.concatenate([x['n']@turn,n@F]); q=np.unique(i); m=np.zeros(len(v),int); m[q]=np.arange(len(q))
        r.append(dict(part=part,name=name,v=v[q],n=nn[q],uv=np.zeros((len(q),2)),t=m[i],mat=x['mat']))
    return r
# ---- which of the mod's pieces belongs to which moving part
def pieces():
    X=lambda n:[x for x in O if x['path'].startswith('/Su25/') and x['path'].split('/')[-1]==n][0]
    P0,P1=pose(0.),pose(1.); out=[]
    def add(part,n,ids=None,P=P1,d=(0,0,0)):
        x=X(n); v,t,l=comps(x); m=P[x['path']]; v=x['v']@m[:3,:3].T+m[:3,3]+d; nn=x['n']@np.linalg.inv(m[:3,:3]); nn/=np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-9)
        t=t if ids is None else t[np.isin(l[t[:,0]],ids)]; u=np.unique(t); r=-np.ones(len(v),int); r[u]=np.arange(len(u)); out.append(dict(part=part,name=n,v=v[u],n=nn[u],uv=x['uv'][u],t=r[t],mat=x['mats'][0]))
    # the nose rod's lower end sits a little higher than in the mod, where it cut through the edge of the belly
    lug=[0,.08,0]
    add('leg','StrutUpLeft',[2,4,5,6,7]); add('static','StrutUpLeft',[0,1,3,8]); add('static','LeverUpLeft')
    out+=ram(out,add); add('arm','StrutDownLeft'); add('damperTube','StrutDown1Left'); add('damperRod','StrutDown2Left'); add('arm','WheelShaftLeft')
    add('jack','StrutFrontLeft'); add('link1','StrutMiddle1Left'); add('link2','StrutMiddle2Left')
    for s in('Left','Right'):
        for n in('GearDoorFront','GearDoorUp','GearDoorBack'): add(n+s,n+s,P=P0)
    add('noseLeg','NoseStrutMain',[0,1,2,3,4,7,8]); add('noseLeg','NoseStrutMain',[5,6],d=lug)
    add('noseRodTop','NoseStrutUp1'); add('noseRodLow','NoseStrutUp2',d=lug); add('noseLeg','NoseStrutDown'); add('noseShock','WheelShaftStrut'); add('noseStay','FenderCarrier')
    for n in('Fender','WheelShaft'): add('noseArm',n)
    for n in('GearDoorNoseBack','GearDoorNoseFront'): add(n,n,P=P0)
    P,N_,U,T=wheels.whole(wheels.tyre(.449,.392,.235)); out.append(dict(part='wheel',name='WheelLeft',v=P+WC,n=N_,uv=U,t=T,mat='tyre'))
    P,N_,U,T=wheels.whole(wheels.tyre(.320,.19,.165)); out.append(dict(part='noseWheel',name='WheelNose',v=P+NW,n=N_,uv=U,t=T,mat='tyre'))
    P,N_,U,T=wheels.whole(wheels.main_hub()); out.append(dict(part='wheel',name='HubLeft',v=P+WC,n=N_,uv=U,t=T,mat='hub'))
    P,N_,U,T=wheels.whole(wheels.nose_hub()); out.append(dict(part='noseWheel',name='HubNose',v=P+NW,n=N_,uv=U,t=T,mat='hub'))
    out+=[bays.main_bay(),bays.nose_bay()]
    return out
S=np.diag([-1.,1,1,1])
_pc=None
def moved(p,comp=0.,right=True):
    """list of (piece, world points, triangles, side)"""
    global _pc
    _pc=_pc or pieces(); A,B=main_left(p,comp),nose(p,comp); r=[]
    for x in _pc:
        n=x['part']; m=B.get(n) if n in B and n!='static' else None
        if n.endswith('Right'):
            if right: r.append((x,x['v']@(S@A[n[:-5]+'Left']@S)[:3,:3].T+(S@A[n[:-5]+'Left']@S)[:3,3],x['t'],1))
        elif m is not None: r.append((x,x['v']@m[:3,:3].T+m[:3,3],x['t'],0))
        else:
            q=x['v']@A[n][:3,:3].T+A[n][:3,3]; r.append((x,q,x['t'],-1))
            if right and x['name']!='BayNose' and not n.endswith('Left'): r.append((x,q*[-1,1,1],x['t'][:,::-1],1))
    return r
def items(p,comp=0.):
    out=[x for x in O if x['path'].startswith('/Su25/') and x['active'] and x['enabled'] and 'Su25GearVisuals' not in x['path'] and 'LeverUp' not in x['path'] and 'GearBox' not in x['path']]
    for x,v,t,s in moved(p,comp): out.append(dict(path='/Su25GearNew/'+x['name'],v=v,uv=x['uv'],tris=[t],m=np.eye(4),mats=[x['mat']],n=None))
    return out
