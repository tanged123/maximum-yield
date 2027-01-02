"""The light carrier's own shapes: the ski-jump over the starboard bow, the markings on the deck and the island to port.
Metres, in the Cursor's own places: x to starboard, y up, z forward, sea level about -6. Nothing here comes from the game."""
import os, sys
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../tank-pack/model"))
import numpy as np
from kit import *
L,R=-1,1
# what a piece is painted with: names of the game's materials, and our own for the windows
PLATE,DECK,GLASS,BLACK="ship_plating","ship_deck","glass","Matte_black"
STRUCT,MARK="ship_plating ","ship_deck "   # the same, without the seams' own shift of each piece
HULL=(.47,.49,.50); WHITE=HULL
DK=(.055,.06,.066); LINE=(.72,.72,.70); YEL=(.95,.60,.08); GREY=(.20,.215,.23); DARK=(.02,.022,.025)
OURS=[]
def add(p,mat=PLATE,col=WHITE): OURS.append((p,mat,col)); return p
def fr(x0,x1,z0,z1,y0,y1,i=(0,0,0,0),**k):
    """a block whose top is drawn in by: left, right, rear, front"""
    return hull([(x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1),(x0+i[0],y1,z0+i[2]),(x1-i[1],y1,z0+i[2]),(x1-i[1],y1,z1-i[3]),(x0+i[0],y1,z1-i[3])],**k)
Y=4.08
# the ski-jump
RX0,RX1,RZ0,RZ1,ANG=.6,11.4,14.0,47.2,13.0
RAD=(RZ1-RZ0)/np.sin(np.radians(ANG))
up=lambda z: RAD-np.sqrt(RAD**2-np.clip(z-RZ0,0,None)**2)
def ramp():
    zs=np.linspace(RZ0,RZ1,22)
    for a,b in zip(zs[:-1],zs[1:]):
        add(hull([(x,Y+.02+up(z)-d,z) for x in(RX0,RX1) for z in(a,b) for d in(0,.35)]),DECK,DK)
        for x0,x1 in((RX0-.18,RX0+.28),(RX1-.28,RX1+.18)):
            add(hull([(x,y,z) for x in(x0,x1) for z in(a,b) for y in(Y-.6,Y+.16+up(z))]))
    for s,x in((-1,RX0-.18),(1,RX1+.18)):    # ribs and doors on the side walls
        for z in np.arange(RZ0+12,RZ1,3.1): add(hull([(x+q*s,y,z+k) for k in(-.12,.12) for q,y in((0,Y),(.45,Y),(.12,Y+up(z)-.05),(0,Y+up(z)-.05))]))
        add(box(min(x,x+.05*s),max(x,x+.05*s),Y+.1,Y+1.9,40.0,40.9),STRUCT,GREY)
    h=Y+up(RZ1)
    add(hull([(x,y,z) for x in(RX0-.18,RX1+.18) for y,z in((Y-.3,RZ1-.05),(Y-.3,RZ1+.9),(h-.55,RZ1+.35),(h+.14,RZ1+.18),(h+.14,RZ1-.05))]))
    for x in np.linspace(RX0+1.1,RX1-1.1,5): add(hull([(x+q,y,z) for q in(-.72,.72) for y,z in((Y+.55,RZ1+.5),(Y+.55,RZ1+.83),(h-1.0,RZ1+.3),(h-1.0,RZ1+.47))]),STRUCT,DARK)
# strips of paint on the deck
def strip(x0,z0,x1,z1,w=.25,col=LINE,dash=None,lift=.05):
    a,b=np.array([x0,z0],float),np.array([x1,z1],float); n=np.hypot(*(b-a)); d=(b-a)/n; s=np.array([d[1],-d[0]])*w/2
    on,off=dash or (min(3.,n),0.)
    t=0
    while t<n-.05:
        e=min(t+on,n); m=max(1,int((e-t)/1.5)); q=np.linspace(t,e,m+1)
        V=[];F=[]
        for u in q:
            for k in(s,-s):
                p=a+d*u+k; V.append((p[0],Y+lift+(up(p[1]) if RX0<=p[0]<=RX1 else 0),p[1]))
        F=[[2*i,2*i+1,2*i+3,2*i+2] for i in range(m)]
        V=np.array(V); 
        if newell(V[F[0]])[1]<0: F=[f[::-1] for f in F]
        p=Piece(V,F); newell(p.v[p.f[0]])[1]<0 and p.flip(); add(p,MARK,col); t=e+off
def ring(x,z,r,w=.25,n=40,col=LINE):
    a=np.linspace(0,2*np.pi,n+1)
    for i in range(n): strip(x+np.cos(a[i])*r,z+np.sin(a[i])*r,x+np.cos(a[i+1])*r,z+np.sin(a[i+1])*r,w,col)
def deck():
    c=(RX0+RX1)/2
    for z in(RX0+.5,RX1-.5): strip(z,-44.5,z,RZ1-.4,.30,LINE)                   # the take-off lane
    strip(c,-43,c,RZ1-.6,.35,YEL,(3.2,2.2))
    for z in(-30,-12,6): strip(RX0+.5,z,RX1-.5,z,.30,LINE)
    for i in range(9): strip(RX0+1+i*1.13,RZ1-1.0,RX0+1.55+i*1.13,RZ1-1.0,.9,(.75,.12,.06))
    for z in(-18.5,-2.5,13.0):                                                  # landing spots
        ring(-6.4,z,3.5); strip(-6.4-2.1,z,-6.4+2.1,z); strip(-6.4,z-2.1,-6.4,z+2.1); strip(-12.3,z+6.2,-.8,z+6.2,.18,LINE,(1.2,.9))
    x0,x1,z0,z1=-12.7,-.5,-44.6,-27.4                                           # the lift
    for a in((x0,z1,x1,z1),(x1,z0,x1,z1),(x0,z0,x0,z1)): strip(*a,.35,YEL,(.8,.5))
    strip(-.15,-26,-.15,32,.22,(.75,.12,.06),(2.4,1.2))
# the island
def island():
    X0,X1=-16.0,-9.0
    add(hull([(x,y,z) for x,z in((X0,19),(X1,19),(X1,35.5),(-10.2,40.5),(-13.2,40.5),(X0,35.0)) for y in(Y-.3,)]+[(x,8.6,z) for x,z in((X0+.7,19.8),(X1-.7,19.8),(X1-.7,34.8),(-10.8,38.6),(-13.0,38.6),(X0+.7,34.4))]))
    add(hull([(x,y,z) for x,z,y in((X0+.2,21.5,8.6),(X1-.2,21.5,8.6),(X1-.2,34.6,8.6),(-10.6,38.4,8.6),(-13.3,38.4,8.6),(X0+.2,34.2,8.6))]+[(x,11.6,z) for x,z in((X0+.9,22.2),(X1-.9,22.2),(X1-.9,33.8),(-10.9,36.9),(-13.1,36.9),(X0+.9,33.5))]))
    # windows: a band all round the front, and the flight deck officer's at the rear
    ring_=lambda y,g:[(X1-.2-.7*(y-8.6)/3+g,28.0),(X1-.2-.7*(y-8.6)/3+g,34.6-.8*(y-8.6)/3),(-10.6-.3*(y-8.6)/3+g*.6,38.4-1.5*(y-8.6)/3+g),(-13.3+.2*(y-8.6)/3-g*.6,38.4-1.5*(y-8.6)/3+g),(X0+.2+.7*(y-8.6)/3-g,34.2-.7*(y-8.6)/3),(X0+.2+.7*(y-8.6)/3-g,28.0)]
    lo,hi=ring_(9.75,.03),ring_(10.75,.03)
    for i in range(5):
        n=max(1,int(np.hypot(lo[i+1][0]-lo[i][0],lo[i+1][1]-lo[i][1])/1.15))
        for k in range(n):
            u,v=(k+.08)/n,(k+.92)/n; m=lambda A,t:np.array(A[i])*(1-t)+np.array(A[i+1])*t
            V=np.array([(m(lo,u)[0],9.75,m(lo,u)[1]),(m(lo,v)[0],9.75,m(lo,v)[1]),(m(hi,v)[0],10.75,m(hi,v)[1]),(m(hi,u)[0],10.75,m(hi,u)[1])])
            f=[0,1,2,3]; out=V.mean(0)-[(-12.5),10,30]
            if newell(V)@out<0: f=f[::-1]
            p=Piece(V,[f]); newell(p.v[p.f[0]])@out<0 and p.flip(); add(p,GLASS)
    add(fr(-10.4,-7.6,22.4,27.0,8.9,11.3,(.3,-.25,.3,.3)))                       # flying control, hangs over the deck
    for z in np.arange(22.9,26.4,.95): add(box(-7.52,-7.38,10.0,10.9,z,z+.8),GLASS)
    add(box(-10.4,-7.5,8.55,8.9,22.2,27.2))
    # the tower with four flat radars
    c=(-12.5,28.6)
    add(hull([(c[0]+x,y,c[1]+z) for y,r,q in((11.5,2.7,1.5),(17.2,1.75,.9)) for x,z in((r,q),(q,r),(-q,r),(-r,q),(-r,-q),(-q,-r),(q,-r),(r,-q))]))
    for a in(45,135,225,315):
        m=lambda p:p.moved((c[0],14.5,c[1]),rot('y',a)@rot('x',-9))
        add(m(hull([(x,y,z) for z,k in((1.55,1.28),(2.12,1.2)) for x,y in((k,k*.6),(k*.6,k),(-k*.6,k),(-k,k*.6),(-k,-k*.6),(-k*.6,-k),(k*.6,-k),(k,-k*.6))])))
        add(m(hull([(x,y,z) for z in(2.10,2.16) for x,y in((1.02,.62),(.62,1.02),(-.62,1.02),(-1.02,.62),(-1.02,-.62),(-.62,-1.02),(.62,-1.02),(1.02,-.62))])),STRUCT,DARK)
    add(turned([(17.1,1.75),(17.35,1.95),(17.5,1.95),(17.5,0)],8,'y',(c[0],0,c[1])))
    add(turned([(17.4,1.05),(17.9,1.05),(18.3,1.25),(19.0,1.35),(19.8,1.1),(20.3,.6),(20.45,0)],18,'y',(c[0],0,c[1]),smooth=50),PLATE,(.86,.86,.84))
    for s in(L,R):
        add(box(c[0]-.1,c[0]+.1,16.3,16.5,c[1]+1.2*s,c[1]+4.1*s),STRUCT,GREY)
        for k in(2.3,3.1,3.9): add(turned([(15.6 if k<3.5 else 16.5,.05),(16.35 if k<3.5 else 18.9,.05)],6,'y',(c[0],0,c[1]+k*s)),BLACK,DARK)
    # the thin mast behind it
    add(turned([(11.4,.55),(16.0,.35),(22.0,.18),(22.0,0)],8,'y',(-12.5,0,24.0)))
    for y,w in((16.5,1.9),(18.4,1.4),(20.2,.9)):
        add(box(-12.5-w,-12.5+w,y,y+.16,23.9,24.1),STRUCT,GREY)
        for s in(L,R): add(turned([(y+.1,.09),(y+.55,.16),(y+.8,.1),(y+.85,0)],8,'y',(-12.5+w*.9*s,0,24.0)),PLATE,(.8,.8,.78))
    add(box(-13.9,-11.1,14.3,14.9,23.3,24.0),STRUCT,GREY); add(box(-13.8,-11.2,14.35,14.85,24.0,24.06),BLACK,DARK)
    # the funnel
    add(fr(-15.4,-10.2,19.6,22.6,8.5,12.6,(.5,.5,1.0,.1)))
    for x in(-14.0,-12.8,-11.6): add(box(x-.45,x+.45,12.45,12.85,20.9,22.2),STRUCT,DARK)
    for i in range(6): add(box(-10.55-.07*i,-10.25-.07*i,9.2+i*.42,9.42+i*.42,20.3+.1*i,22.2),STRUCT,DARK)
    # domes, lockers, rafts, doors
    for x,z,r,y in((-14.4,33.0,.75,11.55),(-10.7,33.4,.55,11.55),(-14.6,20.6,.6,12.5)):
        add(turned([(y,r*.7),(y+r*.5,r*.7),(y+r*.6,r),(y+r*1.4,r),(y+r*2.0,r*.7),(y+r*2.3,r*.25),(y+r*2.33,0)],14,'y',(x,0,z),smooth=50),PLATE,(.86,.86,.84))
    for i in range(5): add(turned([(0,.0),(0,.3),(1.15,.3),(1.15,0)],10,'z',(-8.75,8.95-4.0+.1,28.0+i*1.35)),PLATE,(.84,.84,.82))
    for z in(20.6,27.4,34.2): add(box(-9.35,-8.98,Y,Y+1.95,z,z+.85),STRUCT,GREY)
    for x0,z0,x1,z1,y in((X1-.75,20.0,X1-.75,34.6,8.6),(X1-.95,22.4,X1-.95,33.7,11.6),(X0+.95,22.4,X0+.95,33.3,11.6),(X0+.95,22.3,X1-.95,22.3,11.6)):
        for h in(.55,1.05): add(pipe([(x0,y+h,z0),(x1,y+h,z1)],.03,4),STRUCT,(.5,.5,.5))
        n=int(np.hypot(x1-x0,z1-z0)/1.6)
        for k in range(n+1): t=k/n; add(pipe([(x0+(x1-x0)*t,y,z0+(z1-z0)*t),(x0+(x1-x0)*t,y+1.05,z0+(z1-z0)*t)],.03,4),STRUCT,(.5,.5,.5))
def faces():
    """every face as triangles: (material, colour, its piece, corners, normals, places on the picture, corners drawn in)"""
    OURS.clear(); ramp(); deck(); island()
    unit=lambda u:u/max(np.linalg.norm(u),1e-9)
    for p,m,c in OURS:
        mid=p.v.mean(0)
        for f in p.f:
            q=p.v[f]; n=unit(newell(q)); a=np.abs(n).argmax(); k=30 if m in(DECK,MARK) else 40
            uv=(q[:,[2,1]] if a==0 else q[:,[0,2]] if a==1 else q[:,[0,1]])/k+mid[[2,0]]*.013*(m==PLATE)
            ns=[unit((u-mid)*[1,.8,1]) for u in q] if p.smooth==50 and abs(n[1])<.99 else [n]*len(q)
            for i in range(1,len(f)-1): t=[0,i,i+1]; yield m.strip(),c,p,q[t],np.array(ns)[t],uv[t],q[t]*.65+q.mean(0)*.35
# what the wheels and shells meet: blocks without hollows
def solids():
    """(name of the part, corners) of each block"""
    zs=np.linspace(RZ0,RZ1,12)
    for a,b in zip(zs[:-1],zs[1:]): yield part_at((a+b)/2),[(x,y,z) for x in(RX0-.18,RX1+.18) for z in(a,b) for y in(Y-.8,Y+.02+up(z))]
    yield "bridge",[(x,y,z) for x,z in((-16,19),(-9,19),(-9,35.5),(-10.2,40.5),(-13.2,40.5),(-16,35)) for y in(Y-.3,8.6)]+[(x,11.6,z) for x,z in((-15.1,20.0),(-9.9,20.0),(-9.9,33.8),(-10.9,36.9),(-13.1,36.9),(-15.1,33.5))]
    yield "radar",[(-12.5+x,y,28.6+z) for y,r in((11.5,2.4),(17.4,1.6),(20.4,.8)) for x,z in((r,r*.5),(r*.5,r),(-r*.5,r),(-r,r*.5),(-r,-r*.5),(-r*.5,-r),(r*.5,-r),(r,-r*.5))]
def part_at(z): return "hull_R" if z<-12.5 else "" if z<12.5 else "hull_F" if z<33.8 else "bow"
def part_of(p,corners):
    """which part of the ship carries a face, so that it goes down with it"""
    x,y,z=corners.mean(0); lo=p.v.min(0)
    if x<-7.3 and z>18.9: return "radar" if lo[1]>11.35 and z<30.5 and z>23 else "bridge"
    if z<-27.5: return "elevator1" if x<0 else "hull_RRR"
    return part_at(z)
