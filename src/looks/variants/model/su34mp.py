"""The Su-34MP's two-tone grey, the jammer under its belly and its aerials: python3 su34mp.py <data/su34mp>. Reads su34.pkl, its grey livery, su34.png, and its relief map, su34_relief.png, from WORK."""
import sys,pickle
from shapes import *
S=4096; objects,materials=pickle.load(open(WORK+'su34.pkl','rb')); out=sys.argv[1]
pos,nor,hit=maps([x for x in objects if x['active'] and 'Canopy_Fake' not in x['path']],[0],S); old=sheet('su34.png',S)
X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n,fine=noise(pos,.8,4),noise(pos,3.2,7); top,mid,low,radome,dark=rgb(.235,.265,.29),rgb(.335,.365,.385),rgb(.50,.53,.545),rgb(.62,.63,.62),rgb(.10,.105,.11)
upper=mix(top,mid,step(n,-.02,.05)); side=np.interp(Z,[-12,-4,2,6,13],[.45,.35,.35,.2,-.05]); c=mix(low,upper,step(np.where(abs(X)>2.15,up*3,(Y-side)*4+fine*.15),-.1,.1))
fin=(abs(X)>1.75)&(Y>1.05)&(Z<-3.5); c=np.where(fin[...,None],upper,c); c=np.where((fin&(Y>3.5))[...,None],radome*.85,c); c=np.where(((Z>11.1)&(Y<1.2))[...,None],radome,c); c=np.where((Z<-10.9)[...,None],radome*.8,c)
c=np.where(((Z>8.5)&(Z<10.4)&(Y>.55+.05*fine)&(abs(X)<.55))[...,None],dark,c)            # no glare in front of the windscreen
hot=(Z<-5.9)&(abs(X)>.55)&(abs(X)<2.1)&(Y<.3)&(Y>-.8)&(up<.6); c=mix(c,rgb(.30,.285,.265),step(-Z,5.9,6.6)*hot[...,None])
g=np.where((fin|(abs(X)>2.3)|(Z>8.3))[...,None],relief('su34_relief.png',S,.4),wear('su34.png',S,.7,1.06,11)); c=c*(1+fine*.02)[...,None]*g; c[~hit]=old[~hit]; write(out,'grey',c)
y,r,q=-.62,.27,.62
loft('cream','nose',[(1.4,0,y,.01,.01),(1.32,0,y,r*.45,r*.45,q),(1.15,0,y,r*.8,r*.8,q),(.9,0,y,r,r,q)]); loft('pod','body',[(.9,0,y,r,r,q),(-3.3,0,y,r,r,q)]); loft('cream','tail',[(-3.3,0,y,r,r,q),(-3.6,0,y,r*.8,r*.8,q),(-3.8,0,y,r*.35,r*.35,q)])
slab('pod','pylon',[(.6,-.05),(-2.8,-.05),(-2.6,-.42),(.3,-.42)],-.06,.06)
for z,y0 in((.9,1.72),(-.6,1.5)): hull('pod','blade foot',[(x*k,y0+h,z-.21+e*.27*k) for k,h in((1,-.05),(1,.008),(.8,.02)) for x in(-.06,.06) for e in(-1,1)]); hull('pod','blade',[(x,y0,z+t) for x in(-.02,.02) for t in(0,-.42)]+[(x,y0+.26,z+t) for x in(-.008,.008) for t in(-.231,-.42)])
save(os.path.join(out,'su34mp.bin'),objects,lambda name,at:'Part_Forward__c09',before='Su34_')
