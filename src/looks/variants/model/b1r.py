"""The B-1R's dark paint and flat nozzles: python3 b1r.py <data/b1r>. Reads b1b.pkl, its first livery, b1b.png, and its relief map, b1b_relief.png, from WORK."""
import sys,pickle
from shapes import *
S=2048; objects,materials=pickle.load(open(WORK+'b1b.pkl','rb')); skin=['B1B_Exterior','B1B_Exterior_NoDamage']; out=sys.argv[1]
pos,nor,hit=maps([x for x in objects if x['active'] and '/nozzle_' not in x['path']],skin,S); old=sheet('b1b.png',S)
X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.22,6),noise(pos,1.4,9); top,mid,low,radome=rgb(.20,.215,.235),rgb(.275,.29,.305),rgb(.37,.385,.395),rgb(.16,.165,.175)
c=mix(low,mix(top,mid,step(n,-.03,.05)),step(up+fine*.03,-.25,-.1)); c=np.where(((Z>20.3)|((Z<-20.5)&(Y<4)))[...,None],radome,c)
c=np.where(((Z>15.0)&(Z<18.4)&(up>.55)&(abs(X)<.8))[...,None],radome*.7,c)                 # no glare in front of the windscreen
hot=(Z<-7.5)&(abs(X)>1.9)&(abs(X)<5.4)&(Y<.1); c=mix(c,rgb(.25,.235,.22),step(-Z,7.6,9.6)*hot[...,None])
c=c*(1+fine*.02)[...,None]*relief('b1b_relief.png',S,.28); c[~hit]=old[~hit]; write(out,'dark',c)
for s in(-1,1):
    for x0 in(2.85,4.55):
        x,y=s*x0,-1.1
        loft('hot','box',[(-9.3,x,y,.72,.70,1.),(-9.8,x,y,.72,.64,.7),(-10.3,x,y,.70,.52,.35)],ends=False); loft('inside','throat',[(-9.7,x,y,.4,.2,.5),(-10.35,x,y,.6,.33,.3)])
        for d in(-1,1):
            hull('hot','flap',[(x+a*.68,y+d*(.50-t),-10.25) for a in(-1,1) for t in(0,.07)]+[(x+a*.62,y+d*(.22-t),-11.35) for a in(-1,1) for t in(0,.03)]+[(x,y+d*(.20-t),-11.65) for t in(0,.02)])
            slab('seal','cheek',[(-10.0,y+.5),(-10.0,y-.5),(-11.0,y-.24),(-11.0,y+.24)],x+d*.67,x+d*.73)
save(os.path.join(out,'b1r.bin'),objects,lambda name,at:f"nozzle_{'L' if at[0]<0 else 'R'}_{'in' if abs(at[0])<3.7 else 'out'}")
