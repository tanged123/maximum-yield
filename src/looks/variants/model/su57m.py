"""The Su-57M's dark paint, and nozzles that turn up and down: python3 su57m.py <data/su57m>. Reads su57.pkl and its first livery, su57.png, from WORK.
su57m.bin has the housings, which begin round inside the engine's own rim and end flat; moving.bin the flaps, two to an engine, each around its own hinge."""
import sys,pickle
from shapes import *
from common import sheet as sheet_
S=2048; objects,materials=pickle.load(open(WORK+'su57.pkl','rb')); skin=['AC8_Livery_PP0021_su57_001']; out=sys.argv[1]
pos,nor,hit=maps([x for x in objects if x['active'] and 'nozzle_' not in x['path']],skin,S); old=sheet_('su57.png',S)
top,mid,low,edge=rgb(.125,.14,.16),rgb(.215,.235,.255),rgb(.30,.325,.345),rgb(.36,.38,.395)
def coat(pos,nor):
    up=nor[...,1]; n,fine=noise(pos,.55,6),noise(pos,2.6,9); c=mix(low,mix(mid,top,step(n,-.04,.04)),step(up,-.12,.05)); c=mix(c,edge,step(np.where(abs(pos[...,0])>2.2,abs(pos[...,0]),0),6.65,6.68)*.8); return np.where((pos[...,2]>8.6)[...,None],mid*1.12,c)*(1+fine*.014)[...,None]
c=coat(pos,nor)*wear('su57.png',S,.86,1.05,4); c[~hit]=old[~hit]; write(out,'dark',c)
CY,HINGE,WIDE,HIGH=-.11,-6.62,.585,.335; sheet=Sheet(1024); P=sheet.panel
def ring(z,x,w,h,e):
    """e: 1 is round, 0 a rectangle. The points stand where a rectangle's do, so that the corners grow out of the circle."""
    k=9; side=np.linspace(-1,1,k)[:-1]; q=np.concatenate([np.c_[side,np.full(k-1,1)],np.c_[np.full(k-1,1),-side],np.c_[-side,np.full(k-1,-1)],np.c_[np.full(k-1,-1),side]]); a=np.arctan2(q[:,1],q[:,0]); u=np.c_[np.cos(a),np.sin(a)]; p=u*e+q*(1-e); return np.c_[x+p[:,0]*w,CY+p[:,1]*h,np.full(len(p),z)]
smooth=lambda t:t*t*(3-2*t)
for s in(-1,1):
    x=s*1.415; rings=[ring(-5.3,x,.592,.592,1)]
    for t in np.linspace(0,1,9): rings.append(ring(-5.62+(HINGE+5.62)*t,x,.60+(WIDE-.60)*smooth(t),.60+(HIGH-.60)*smooth(t),1-.96*smooth(t)))
    P('housing',rings,closed=True); rim=rings[-1]; inner=ring(HINGE,x,WIDE-.05,HIGH-.045,.04); P('rim',[rim,inner],closed=True); P('throat',[inner,ring(HINGE+.3,x,WIDE-.07,HIGH-.02,.1),ring(-5.75,x,.50,.50,1)],closed=True,inward=True,paint='inside')
    hull('inside','end',list(ring(-5.75,x,.51,.51,1))+list(ring(-5.72,x,.51,.51,1)))
    tube('hot','turbine',(x,CY,-5.74),(x,CY,-5.78),.44,.44,24); tube('inside','cone',(x,CY,-5.77),(x,CY,-6.0),.15,.03,16)
    for e in(-1,1):                                                                                                         # the walls that the flaps turn between: part of the housing
        o=lambda y,z,d=0:(x+e*(WIDE-d),CY+y,z); H=HIGH; line=[[(H,HINGE),(0,HINGE),(-H,HINGE)],[(H*.97,-6.95),(0,-6.95),(-H*.97,-6.95)],[(H*.62,-7.22),(0,-7.30),(-H*.62,-7.22)]]
        a=[[o(*p) for p in r] for r in line]; b=[[o(*p,.05) for p in r] for r in line]; P('wall',a,face=(e,0,0)); P('wall in',b,face=(-e,0,0)); P('wall end',[a[2],b[2]],face=(0,0,-1))
        for j,u in((0,1),(2,-1)): P('wall edge',[[r[j] for r in a],[r[j] for r in b]],face=(0,u,-.3))
    for u in(-1,1):                                                                                                         # flaps, at rest a little closed, with three teeth
        n=25; w=WIDE-.062; xs=np.linspace(-1,1,n); hy=CY+u*(HIGH-.03); tip=CY+u*.215; teeth=1-abs(((xs+1)/2*3%1)*2-1); teeth[-1]=0
        bow=[np.c_[x+xs*w,np.full(n,hy+u*.03*np.sin(a)),np.full(n,HINGE-.03*np.cos(a)+.0)] for a in(-.2,.5,1.2)][::-1]
        outer=[np.c_[x+xs*w,np.full(n,hy+u*.03),np.full(n,HINGE-.01)],np.c_[x+xs*w,np.full(n,(hy+tip)/2+u*.045),np.full(n,-6.98)],np.c_[x+xs*w,tip-u*.03*teeth,-7.26-.20*teeth]]; under=[np.c_[x+xs*w,np.full(n,hy-u*.05),np.full(n,HINGE-.01)],np.c_[x+xs*w,np.full(n,(hy+tip)/2-u*.02),np.full(n,-6.98)],outer[2]-[0,u*.016,0]]
        P(f'flap {u}',outer,face=(0,u,0)); P(f'flap {u} under',under,face=(0,-u,0)); P(f'flap {u} teeth',[outer[2],under[2]],face=(0,0,-1)); P(f'flap {u} nose',[outer[0],under[0]],face=(0,0,1))
        for j,e in((0,-1),(-1,1)): P(f'flap {u} side',[[r[j] for r in outer],[r[j] for r in under]],face=(e,0,0))
sheet.lay(); pos,nor=sheet.pos,sheet.nor; X,Y,Z=[pos[...,i] for i in range(3)]; u=abs(X)-1.415; fine=noise(pos,6.,3)
tooth=lambda a,n,d:d*abs(((a*n)%1)*2-1)
a=np.arctan2(Y-CY,u); metal=mix(rgb(.205,.20,.195),rgb(.245,.235,.225),step(fine,-.3,.3)); metal=mix(metal,rgb(.20,.205,.225),step(np.sin(Z*9+fine),.2,.9)*.35); c=mix(coat(pos,nor),metal,((Z+tooth(a/np.pi,6,.10))<-5.86)[...,None]*1.)
c=mix(c,rgb(.13,.125,.12),step(-Z,7.0,7.5)*.6); inside=((Y-CY)*nor[...,1]<-.02)&(Z<HINGE); c=np.where(inside[...,None],rgb(.085,.08,.075)*(1+.1*fine[...,None]),c)
groove=lambda f,w=.006:np.clip(1-abs(f)/w,0,1); g=groove(Z+5.86-0+tooth(a/np.pi,6,.10)); g=np.maximum(g,groove(Z+6.30,.005)*(abs(nor[...,2])<.9)); plate=(abs(nor[...,1])>.5)&(Z<-6.30)&(Z>HINGE); g=np.maximum(g,plate*groove(abs(u)-.2,.005)); flap=(abs(nor[...,1])>.5)&(Z<HINGE-.05)&~inside; g=np.maximum(g,flap*np.maximum(groove(abs(u)-.18,.005),groove(Z+7.0,.005)))
c=c*(1-.4*g[...,None]); c[~sheet.hit]=rgb(.2,.2,.2); write(out,'sheet',c); dents=bumps(-g*.006,1024,sheet.px*1.6); dents.save(WORK+'su57m_bumps.png'); pack.write(os.path.join(out,'bumps.bin'),pack.relief(dents))
moving=lambda name:name.startswith('flap')
save(os.path.join(out,'su57m.bin'),objects,lambda name,at:'engine_L' if at[0]<0 else 'engine_R',only=lambda n:not moving(n))
joints={f'Nozzle flap {"LR"[s>0]} {"upper" if u>0 else "lower"}':(s*1.415,CY+u*(HIGH-.03),HINGE) for s in(-1,1) for u in(-1,1)}
at_rest=[dict(path=name,active=True,m=np.block([[np.eye(3),np.array(p,float)[:,None]],[np.zeros((1,3)),np.ones((1,1))]])) for name,p in joints.items()]
save(os.path.join(out,'moving.bin'),at_rest,lambda name,at:f'Nozzle flap {"LR"[int(at[0]>0)]} {"upper" if name.startswith("flap 1") else "lower"}',only=moving)
if os.environ.get('SHOW'): pickle.dump(([],made),open(WORK+'su57m_show.pkl','wb'))
