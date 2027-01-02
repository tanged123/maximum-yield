"""The MiG-29K's navy paint: python3 mig29k.py <data/mig29k>. Reads mig29smt.pkl and its skin, mig29smt.png, from WORK."""
import sys,pickle
from common import *
S=2048; objects,materials=pickle.load(open(WORK+'mig29smt.pkl','rb')); skin=[i for i,m in materials.items() if m['name']=='MiG29_skin']
pos,nor,hit=maps([x for x in objects if x['active'] and x['path'].startswith('/MiG29SMT') and 'lodskin' not in x['path'] and '_LOD' not in x['path']],skin,S); old=sheet('mig29smt.png',S)
X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,1.1,5),noise(pos,3.5,8); top,low,radome=rgb(.315,.375,.425),rgb(.56,.615,.645),rgb(.66,.68,.68)
body=mix(low,top,step(Y-np.interp(Z,[-7,-2,3,6,9.3],[-.45,-.42,-.25,-.28,-.35])+fine*.03,-.02,.02)); c=np.where(((abs(X)>1.6)&(Y<.02))[...,None],mix(low,top,step(up,-.05,.05)),body)
fin=(Y>.5)&(Z<-3.6)&(abs(X)>1.5); c=np.where(fin[...,None],top,c); c=mix(c,c*.86,step(n,.12,.2)*step(up,.05,.3)*.55)       # a second, soft grey on top
c=np.where((Z>6.35)[...,None],radome,c); c=np.where((fin&(Y>2.12))[...,None],radome*.92,c)                                     # what radio goes through
engine=(Z<-4.75)&(abs(X)<1.55)&(abs(X)>.12)&(Y<0); c=np.where(engine[...,None],old*.9,c)
c=c*(1+fine*.018)[...,None]*lines('mig29smt.png',S); c[~hit]=old[~hit]; write(sys.argv[1],'navy',c)
