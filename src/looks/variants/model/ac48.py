"""The AC-48's night grey, its gun ports, cameras, aerial and flare boxes: python3 ac48.py <data/ac48>. Reads uc48.pkl, the UC-48's paint, uc48.png, and its relief map, uc48_relief.png, from WORK. The guns are made in the game, by Plane Variants."""
import sys,pickle
from shapes import *
S=2048; objects,materials=pickle.load(open(WORK+'uc48.pkl','rb')); out=sys.argv[1]; os.makedirs(out,exist_ok=True)
pos,nor,hit=maps([x for x in objects if x['active']],[0],S); old=sheet('uc48.png',S); X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.7,4),noise(pos,2.8,7)
top,low,dark=rgb(.235,.25,.265),rgb(.30,.315,.33),rgb(.085,.09,.095)
c=mix(low,top,step(up+fine*.05,-.1,.15)); c=mix(c,c*.88,step(n,.1,.25)); c=np.where((old.mean(2)<.17)[...,None],old*.9,c); c=np.where((Z>5.55)[...,None],dark*1.25,c)          # windows and boots stay black, and so does the nose
ramp=lambda x,a,b:np.clip((x-a)/(b-a),0,1)
soot=ramp(-X,.9,1.02)*ramp(-Z,.6,1.6)*(1-ramp(-Z,4.2,5.6))*(1-ramp(Y,-.1,.45)); c=mix(c,dark,np.clip(soot*.45*(1+fine*.5),0,.6)[...,None])                                        # powder smoke behind the guns
c=c*(1+fine*.025)[...,None]*relief('uc48_relief.png',S,.35); c[~hit]=old[~hit]; write(out,'night',c)
for z,y,w,h in((-3.05,-.52,.50,.44),(-1.95,-.52,.36,.36),(1.55,-.62,.34,.32)): hull('port','port',[(-1.0-e*.085,y+a*h*k,z+b*w*k) for e,k in((0,1),(1,.86)) for a in(-1,1) for b in(-1,1)])
for x,y,z,r in((-.80,-1.10,3.95,.24),(-.55,-1.46,2.5,.19)):
    tube('grey','neck',(x,y+r*1.5,z),(x,y+r*.4,z),r*.8,r*.8); loft('black','ball',[(z+r*np.cos(a),x,y,max(r*np.sin(a),.004),max(r*np.sin(a),.004)) for a in np.linspace(0,np.pi,11)]); tube('glass','lens',(x-r*.55,y-.02,z+r*.55),(x-r*.8,y-.03,z+r*.8),r*.42,r*.38)
loft('grey','aerial',[(-1.9,0,.82,.02,.02),(-2.3,0,.86,.28,.13),(-3.1,0,.84,.33,.16),(-3.8,0,.78,.25,.10),(-4.2,0,.74,.02,.02)])
for s in(-1,1): hull('black','flares',[(s*(.99+e*.07),-.05+a*.14*k,-4.6+b*.34*k) for e,k in((0,1),(1,.85)) for a in(-1,1) for b in(-1,1)])
def part(name,at): return 'tailboom_'+'RL'[int(at[0]<0)] if name=='flares' else 'fuselage' if name in('port','aerial') else 'cockpit_F' if at[2]>3.2 else 'cockpit_R'
save(os.path.join(out,'ac48.bin'),None,part)
