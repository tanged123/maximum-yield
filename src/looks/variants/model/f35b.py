"""The F-35B's grey paint with the seams of its fan doors, the doors, the fan and the nozzle that turns down: python3 f35b.py <data/f35b>. Reads f35a.pkl and the F-35A's paint, f35a.png, from WORK. The raised back is bent in the game, by Looks."""
import sys,pickle
from shapes import *
S=4096; objects,materials=pickle.load(open(WORK+'f35a.pkl','rb')); out=sys.argv[1]; os.makedirs(out,exist_ok=True)
for x in objects:                                                                                                   # some faces lie on a repeat of the sheet
    if 1 in x['mats'] and len(x['tris'])==1: t=x['tris'][0].ravel(); u=x['uv'][t].reshape(-1,3,2); x.update(v=x['v'][t],n=x['n'][t],uv=(u-np.floor(u.mean(1,keepdims=True))).reshape(-1,2),tris=[np.arange(len(t)).reshape(-1,3)])
pos,nor,hit=maps([x for x in objects if x['active']],[1],S); old=sheet('f35a.png',S); X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; lum,tint=old.mean(2),old.max(2)-old.min(2); fine=noise(pos,2.6,9)
mid=float(np.median(lum[hit&(up>.8)&(abs(X)>2.5)])); skin=hit&(tint<.13)&((abs(X)>1.55)|(up>.3)|(Y<-.45)|(Z>6.5)|(abs(nor[...,0])>.6))&(lum>mid*.6)&(lum<1)
c=np.where(skin[...,None],mix(rgb(.335,.35,.365),rgb(.375,.39,.405),step(fine,-.3,.3))*np.clip(lum/mid,.74,1.)[...,None],old)
# the fan's door and the two doors over the second intake, with the toothed edges of a stealth aircraft
tooth=lambda u:.06*abs(((u*5)%1)-.5)*2; top=(up>.35)&(Y>.55)&skin; L=.012
ring=lambda w,z0,z1:abs(np.minimum(w-abs(X),np.minimum(Z-z0-tooth(X),z1-Z-tooth(X))))<L
c=np.where((top&(ring(.60,2.1,3.72)|ring(.47,.95,1.9)|((abs(X)<L*.7)&(Z>.98)&(Z<1.88))))[...,None],c*.6,c); write(out,'dark',c)

# Each hangs on one of the joints that Plane Variants makes. This is where those are while the nozzle looks back and the doors are shut.
joints={'Lift nozzle 1':(0,-.08,-4.2),'Lift nozzle 2':(0,-.08,-4.35),'Lift nozzle 3':(0,-.08,-4.5),'Lift fan':(0,.25,2.92),'Lift fan door':(0,1.14,2.13),'Lift intake door L':(-.47,1.1,1.42),'Lift intake door R':(.47,1.1,1.42)}
def bend(name,paint,r0,r1,length):
    """a piece of pipe with a round end, which closes the gap to the one before while they stand at an angle"""
    x,y,z=joints[name]; loft(paint,name,[(z+r0*np.cos(a),x,y,max(r0*np.sin(a),.004),max(r0*np.sin(a),.004)) for a in np.linspace(0,np.pi/2,7)]+[(z-length,x,y,r1,r1)])
bend('Lift nozzle 1','grey',.62,.585,.5); bend('Lift nozzle 2','hot',.585,.55,.5); bend('Lift nozzle 3','grey',.55,.53,.12)
tube('hot','Lift nozzle 3',(0,-.08,-4.6),(0,-.08,-5.1),.52,.41,18); tube('inside','Lift nozzle 3',(0,-.08,-5.05),(0,-.08,-5.105),.34,.35)
y,z=1.13,2.92; tube('hole','Lift fan',(0,y-.02,z),(0,y+.045,z),.60,.60,40); tube('hub','Lift fan',(0,y,z),(0,y+.11,z),.15,.09)
for i in range(18):
    a=2*np.pi*i/18; u=np.array([np.cos(a),0,np.sin(a)]); p=np.array([-u[2],0,u[0]]); hull('blade','Lift fan',[np.array([0,y+.055,z])+u*r+p*e*.055+np.array([0,e*.018+f*.004,0]) for r in(.14,.57) for e in(-1,1) for f in(0,1)])
for e,paint in((0,'grey'),(-.022,'white')): hull(paint,'Lift fan door',[(a,1.14+e+d-.12*(a/.6)**2,2.13+b) for a in np.linspace(-.6,.6,9) for b in(0,1.58) for d in(0,.02)])
for s in(-1,1): hull('grey','Lift intake door '+'LR'[s>0],[(s*(.47-a),1.1+d+a*.05,z) for a in(0,.44) for d in(0,.02) for z in(1.0,1.84)])
at_rest=[dict(path=name,active=True,m=np.block([[np.eye(3),np.array(p,float)[:,None]],[np.zeros((1,3)),np.ones((1,1))]])) for name,p in joints.items()]
save(os.path.join(out,'f35b.bin'),at_rest,lambda name,middle:name)
