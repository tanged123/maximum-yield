"""The AC-48's night grey, and what makes the UC-48 a gunship: plated windows, two armoured housings with a hole for a gun, the mount in the open doorway, cameras, aerial and flare boxes: python3 ac48.py <data/ac48>.
Reads uc48.pkl, the UC-48's paint, uc48.png, and its relief map, uc48_relief.png, from WORK. The guns themselves are made in the game, by Plane Variants; GUNS says where."""
import sys,pickle
from shapes import *
from common import sheet as sheet_
S=2048; objects,materials=pickle.load(open(WORK+'uc48.pkl','rb')); out=sys.argv[1]; os.makedirs(out,exist_ok=True)
GUNS={'front':(-1.02,-.40,1.78),'middle':(-1.02,-.42,-.74),'door':(-.72,-.45,-1.75)}; SLIDE=(-.065,0,-1.16)      # the same in Plane Variants' Gunship and Looks' GunshipLook
top,low,dark=rgb(.235,.25,.265),rgb(.30,.315,.33),rgb(.085,.09,.095); ramp=lambda x,a,b:np.clip((x-a)/(b-a),0,1)
def coat(pos,nor):
    X,Y,Z=[pos[...,i] for i in range(3)]; n,fine=noise(pos,.7,4),noise(pos,2.8,7); c=mix(low,top,step(nor[...,1]+fine*.05,-.1,.15)); c=mix(c,c*.88,step(n,.1,.25)); c=np.where((Z>5.55)[...,None],dark*1.25,c)
    soot=np.zeros(Z.shape,'f4')                                                                                            # powder smoke trails back and down from each gun
    for x,y,z in GUNS.values(): d=-(Z-z); soot=np.maximum(soot,ramp(-X,.9,1.)*ramp(d,-.05,.5)*(1-ramp(d,.9,2.6))*(1-ramp(abs(Y-y+.08*d)/(.16+.14*d.clip(0)),.35,1.)))
    return mix(c,dark,np.clip(soot*.42*(1+fine*.5),0,.5)[...,None])*(1+fine*.025)[...,None]
pos,nor,hit=maps([x for x in objects if x['active']],[0],S); old=sheet_('uc48.png',S); c=coat(pos,nor); c=np.where((old.mean(2)<.17)[...,None],old*.9,c)*relief('uc48_relief.png',S,.35); c[~hit]=old[~hit]; write(out,'night',c)

sheet=Sheet(1024); P=sheet.panel
def oval(hz,hy,r,n=7):
    """an outline with round corners: z and y from its middle"""
    p=[]
    for i,(a,b) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for q in np.linspace(0,np.pi/2,n): t=q+i*np.pi/2; p.append((a*(hz-r)+r*np.cos(t),b*(hy-r)+r*np.sin(t)))
    return np.array(p+p[:1])
def at_side(line,x,z,y,s=-1): return np.c_[np.full(len(line),s*x),y+line[:,1],z+line[:,0]]
# 1. A plate in each window of the hold, with a rim, and screwed down. The frames stay around them.
windows=[(s,z,.0) for s in(-1,1) for z in(-.80,.98,1.78,2.58)]+[(1,-1.75,.0),(-1,-1.75,1)]
for s,z,slid in windows:
    if s<0 and z in(-.80,1.78): continue                                                                                   # the guns are there
    dx,_,dz=np.array(SLIDE)*(slid!=0); w=.17; g=lambda k,x:at_side(oval(w*k,.22*k,.14*k),x-dx,z+dz,-.14,s)
    P('plate',[g(1.06,1.000),g(1.03,1.018),g(.96,1.018),g(.94,1.012),g(.5,1.012),g(.02,1.012)],face=(s,0,0))
    P('plate',[g(1.06,1.000),g(.5,1.000),g(.02,1.000)],face=(-s,0,0),paint='grey')                                   # its back, which shows through the open door
# 2. Two armoured housings over the wall, each around the hole that its gun looks out of.
for name in('front','middle'):
    x,y,z=GUNS[name]; cy=-.34; o=lambda hz,hy,r,x:at_side(oval(hz,hy,r),x,z,cy); i=lambda hz,hy,r,x:at_side(oval(hz,hy,r),x,z,y)
    P('housing',[o(.47,.57,.15,.985),o(.465,.565,.15,1.022),o(.42,.52,.13,1.024),o(.33,.43,.10,1.155),o(.31,.41,.09,1.165),i(.215,.215,.10,1.165),i(.205,.205,.10,1.155)],face=(-1,0,0))
    P('hole',[i(.205,.205,.10,1.155),i(.19,.19,.09,1.03)],closed=True,inward=True); P('floor',[i(.19,.19,.09,1.03),i(.10,.10,.05,1.022),i(.01,.01,.005,1.022)],face=(-1,0,0),paint='port')
    for a,b in[(u,v*.543) for u in(-.24,0,.24) for v in(-1,1)]+[(u*.443,v) for u in(-1,1) for v in(-.34,0,.34)]: tube('black','bolt',(-1.018,cy+b,z+a),(-1.036,cy+b,z+a),.014,.011,8)
# 3. The doorway: the door stands open behind it on its rails. A sill and a hood of armour, and the howitzer's mount on the floor.
x,y,z=GUNS['door']; z0,z1=-2.27,-1.23
def bar(name,y0,y1,x0,x1,zz=(z0,z1),paint='sheet',soft=.02):
    """a beam with its edges broken"""
    a=[(x0,y0+soft),(x0,y1-soft),(x0+soft,y1),(x1-soft,y1),(x1,y1-soft),(x1,y0+soft),(x1-soft,y0),(x0+soft,y0)]; r=lambda q:np.array([(u,v,q) for u,v in a]); P(name,[r(zz[0]),r(zz[1])],closed=True,paint=paint)
    for q,f in((zz[0],-1),(zz[1],1)): P(name+' end',[r(q)[:4],r(q)[:3:-1]],face=(0,0,f),paint=paint)
bar('sill',-1.13,-.86,-1.045,-.97); bar('hood',.06,.32,-1.045,-.97)
for q in(z0,z1): bar('post',-.88,.08,-1.04,-.98,(q-.03,q+.03)) 
hull('steel','base',[(x+a*.26*k,-1.17+h,z+b*.28*k) for k,h in((1,0),(1,.05),(.55,.16)) for a in(-1,1) for b in(-1,1)]); tube('steel','column',(x,-1.05,z),(x,y-.30,z),.13,.10,20); tube('black','ring',(x,y-.33,z),(x,y-.28,z),.20,.20,24)
# 4. Two cameras, each in a collar that grows out of the belly, a flat aerial on the back and flare boxes sunk in frames.
skin=np.concatenate([at(q)[t] for q in objects if q['active'] and q['mats'][0]==0 and q['path'].split('/')[1] in('$','fuselage','cockpit_F','cockpit_R') for t in q['tris'][:1]])
def under(X,Z):
    """the height of the belly there: the lowest triangle that covers the place"""
    a,b,c=[skin[:,i][:,[0,2]] for i in range(3)]; p=np.array([X,Z]); cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; d=cr(b-a,c-a); d=np.where(abs(d)<1e-9,np.nan,d); u=cr(p-a,c-a)/d; v=cr(b-a,p-a)/d; k=(u>=0)&(v>=0)&(u+v<=1)
    return (skin[k,0,1]+u[k]*(skin[k,1,1]-skin[k,0,1])+v[k]*(skin[k,2,1]-skin[k,0,1])).min()
for x,z,r in((-.45,3.75,.22),(-.40,2.45,.17)):
    b=under(x,z); ring=lambda k,h:np.array([(x+k*np.cos(t),h,z+k*np.sin(t)*1.15) for t in np.linspace(0,2*np.pi,25)[:-1]]); y=b-r*.62
    P('collar',[ring(r*2.1,b+.07),ring(r*1.6,b+.0),ring(r*1.18,b-.05),ring(r*1.02,b-.11),ring(r*.5,b-.115)],closed=True); loft('black','ball',[(z+r*np.cos(a),x,y-.03,max(r*np.sin(a),.004),max(r*np.sin(a),.004)) for a in np.linspace(0,np.pi,13)])
    for dx,dy,k in((-.30,.05,.42),(-.30,-.42,.26)): d=np.array([-.62,dy*.9-.12,.72]); d/=np.linalg.norm(d); c0=np.array([x,y-.03+dy*r*.6,z]); tube('glass','lens',c0+d*r*.75,c0+d*r*1.03,r*k,r*k*.96,20)
loft('grey','aerial',[(-1.9,0,.80,.02,.02),(-2.3,0,.84,.28,.13),(-3.1,0,.82,.33,.16),(-3.8,0,.76,.25,.10),(-4.3,0,.70,.02,.02)])
for s in(-1,1):
    g=lambda hz,hy,x:at_side(oval(hz,hy,.02,2),x,-4.6,-.05,s); P('flares',[g(.36,.16,.93),g(.34,.145,1.03),g(.31,.115,1.03),g(.31,.115,1.0)],face=(s,0,0)); P('tray',[g(.31,.115,1.0),g(.01,.005,1.0)],face=(s,0,0),paint='port')
    for a in range(6):
        for b in range(2): tube('black','tube',(s*.995,-.05+(b-.5)*.11,-4.6+(a-2.5)*.098),(s*1.018,-.05+(b-.5)*.11,-4.6+(a-2.5)*.098),.036,.036,10)
sheet.lay(); pos,nor=sheet.pos,sheet.nor; X,Y,Z=[pos[...,i] for i in range(3)]; c=coat(pos,nor); groove=lambda f,w=.005:np.clip(1-abs(f)/w,0,1); g=np.zeros(Z.shape,'f4')
side=(abs(nor[...,0])>.8)&(abs(X)<1.1)
for s,z,slid in windows:
    if s<0 and z in(-.80,1.78): continue
    zz=z+SLIDE[2]*(slid!=0); u=np.hypot((Z-zz)/.17,(Y+.14)/.22); here=side&(np.sign(X)==s)&(u<1.6); a=np.arctan2((Y+.14)/.22,(Z-zz)/.17); rivet=(abs(np.hypot(((Z-zz)/.17),((Y+.14)/.22))-1.0)<.035)&(abs(((a/(2*np.pi)*14)%1)-.5)<.10); g=np.maximum(g,here*rivet*.9)
g=np.maximum(g,(abs(X)>1.1)*(X<0)*(Y>-.9)*(abs(Y+.34)>.34)*(abs(nor[...,0])>.9)*groove(abs(Y+.34)-.37,.004)); edge=(abs(nor[...,0])<.75)&(X<-1.0)&(Z>-1.3); c=np.where(edge[...,None],c*1.04,c)
c=np.where((((nor[...,0]*0+abs(Y+.41)<.20)&(X<-1.02)&(X>-1.154)&(abs(nor[...,0])<.5)))[...,None],c*.45,c)                    # inside the gun holes
c=c*(1-.35*g[...,None]); c[~sheet.hit]=rgb(.26,.27,.285); write(out,'sheet',c); dents=bumps(-g*.006,1024,sheet.px*1.6); dents.save(WORK+'ac48_bumps.png'); pack.write(os.path.join(out,'bumps.bin'),pack.relief(dents))
def part(name,at): return 'tailboom_'+'RL'[int(at[0]<0)] if name in('flares','tray','tube') else 'fuselage' if name=='aerial' else ('cockpit_F' if at[2]>3.2 else 'cockpit_R') if name in('collar','ball','lens') or at[2]>1.1 else 'pylon_L' if name=='plate' and at[0]<0 and at[2]<-2 else 'pylon_R' if name=='plate' and at[2]<-1.3 else 'fuselage'
save(os.path.join(out,'ac48.bin'),None,part)
if os.environ.get('SHOW'): pickle.dump(([],made),open(WORK+'ac48_show.pkl','wb'))
