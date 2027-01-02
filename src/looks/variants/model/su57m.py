"""The Su-57M's dark paint and flat nozzles: python3 su57m.py <data/su57m>. Reads su57.pkl and its first livery, su57.png, from WORK."""
import sys,pickle
from shapes import *
S=2048; objects,materials=pickle.load(open(WORK+'su57.pkl','rb')); skin=['AC8_Livery_PP0021_su57_001']; out=sys.argv[1]
pos,nor,hit=maps([x for x in objects if x['active'] and 'nozzle_' not in x['path']],skin,S); old=sheet('su57.png',S)
X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.55,6),noise(pos,2.6,9); top,mid,low,edge=rgb(.125,.14,.16),rgb(.215,.235,.255),rgb(.30,.325,.345),rgb(.36,.38,.395)
c=mix(low,mix(mid,top,step(n,-.04,.04)),step(up,-.12,.05)); c=mix(c,edge,step(np.where(abs(X)>2.2,abs(X),0),6.65,6.68)*.8); c=np.where((Z>8.6)[...,None],mid*1.12,c)
c=c*(1+fine*.014)[...,None]*wear('su57.png',S,.86,1.05,4); c[~hit]=old[~hit]; write(out,'dark',c)
# from the round engine to a flat slot, then an upper and a lower flap with a toothed edge
for s in(-1,1):
    x,y=s*1.4,-.1
    loft('hot','box',[(-5.2,x,y,.60,.58,1.),(-5.6,x,y,.60,.54,.75),(-6.05,x,y,.60,.46,.45),(-6.45,x,y,.60,.38,.25)],ends=False)
    loft('inside','throat',[(-5.7,x,y,.45,.2,.4),(-6.0,x,y,.5,.22,.3),(-6.5,x,y,.52,.26,.25)])
    for d in(-1,1):
        y0,y1=y+d*.37,y+d*.17; hull('hot','flap',[(x+a*.60,y0+t,-6.42) for a in(-1,1) for t in(0,-d*.06)]+[(x+a*.582,y1+t,-7.2) for a in(-1,1) for t in(0,-d*.03)])
        for i in range(3):
            a,b=x-.582+.388*i,x-.194+.388*i; hull('tooth','tooth',[(u,y1+t,-7.19) for u in(a,b) for t in(0,-d*.03)]+[((a+b)/2,y1-d*.05+t,-7.48) for t in(0,-d*.015)])
        slab('side','cheek',[(-6.3,y+.36),(-6.3,y-.36),(-7.05,y-.2),(-7.05,y+.2)],x+d*.585,x+d*.635)
save(os.path.join(out,'su57m.bin'),objects,lambda name,at:'nozzle_L' if at[0]<0 else 'nozzle_R')
