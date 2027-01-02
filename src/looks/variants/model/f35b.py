"""The F-35B's grey paint, the lift fan under its real doors, the second intake, the vanes in the belly and the nozzle that turns down: python3 f35b.py <data/f35b>.
Reads f35a.pkl and the F-35A's paint, f35a.png, from WORK. The back is raised, and opened along FAN and INTAKE, in the game, by Looks; cut() does the same here. The doors are the very pieces of skin that are cut out there."""
import sys,pickle
from shapes import *
from common import sheet as sheet_
S=4096; objects,materials=pickle.load(open(WORK+'f35a.pkl','rb')); out=sys.argv[1]; os.makedirs(out,exist_ok=True)
for x in objects:                                                                                                   # some faces lie on a repeat of the sheet
    if 1 in x['mats'] and len(x['tris'])==1: t=x['tris'][0].ravel(); u=x['uv'][t].reshape(-1,3,2); x.update(v=x['v'][t],n=x['n'][t],uv=(u-np.floor(u.mean(1,keepdims=True))).reshape(-1,2),tris=[np.arange(len(t)).reshape(-1,3)])
# The openings from above, x and z, with the corners in turn. The same in Looks' JumpJetLook. Both bulge outward everywhere.
FAN=np.array([(0,3.80),(.57,3.60),(.57,2.26),(.47,2.13),(-.47,2.13),(-.57,2.26),(-.57,3.60)]); INTAKE=np.array([(0,1.96),(.45,1.85),(.45,1.03),(0,.92),(-.45,1.03),(-.45,1.85)]); AFT=2.13
def edges(line):
    """each side as a*x+b*z<=c inside"""
    a=line; b=np.roll(line,-1,0); d=b-a; n=np.stack([-d[:,1],d[:,0]],1); n/=np.linalg.norm(n,axis=1,keepdims=True); m=line.mean(0); n*=np.sign(((a-m)*n).sum(1))[:,None]; return n,(a*n).sum(1)
smooth=lambda v,a,b:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1)); lift=lambda w:.15*smooth(w[...,2],.2,2.2)*(1-smooth(w[...,2],3.75,4.35))*smooth(w[...,1],.45,.8)*(1-smooth(abs(w[...,0]),.45,1.05))
pos,nor,hit=maps([x for x in objects if x['active']],[1],S); old=sheet_('f35a.png',S); X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; lum,tint=old.mean(2),old.max(2)-old.min(2); fine=noise(pos,2.6,9)
mid=float(np.median(lum[hit&(up>.8)&(abs(X)>2.5)])); skin=hit&(tint<.13)&((abs(X)>1.55)|(up>.3)|(Y<-.45)|(Z>6.5)|(abs(nor[...,0])>.6))&(lum>mid*.6)&(lum<1)
c=np.where(skin[...,None],mix(rgb(.335,.35,.365),rgb(.375,.39,.405),step(fine,-.3,.3))*np.clip(lum/mid,.74,1.)[...,None],old); top=(up>.35)&(Y>.55)&skin; L=.006; seam=np.zeros(hit.shape,bool)
for line in(FAN,INTAKE): n,e=edges(line); seam|=abs(np.max([X*a+Z*b-q for (a,b),q in zip(n,e)],0))<L
inner_=np.ones(hit.shape,bool)
for (a,b),q in zip(*edges(FAN)): inner_&=X*a+Z*b<q+.03
c=np.where(((up>.2)&(Y>.55)&inner_&hit)[...,None],rgb(.35,.365,.38)*(1+fine*.05)[...,None],c); seam|=(abs(X)<L)&(Z>.92)&(Z<1.96); c=np.where((top&seam)[...,None],c*.55,c); write(out,'dark',c)

# the skin in the openings, piece by piece
def cut(tri,line):
    """splits triangles, rows of 3 corners with 8 numbers, along the outline: what is inside, and what is outside"""
    inside,outside=[],[]; n,e=edges(line)
    for t in tri:
        rest=list(t)
        for (a,b),q in zip(n,e):
            d=[p[0]*a+p[2]*b-q for p in rest]; inn,outn=[],[]
            for i in range(len(rest)):
                p,r,dp,dr=rest[i],rest[(i+1)%len(rest)],d[i],d[(i+1)%len(rest)]
                (inn if dp<=0 else outn).append(p)
                if (dp<=0)!=(dr<=0): m=p+(r-p)*(dp/(dp-dr)); inn.append(m); outn.append(m)
            outside+=[(outn[0],outn[i],outn[i+1]) for i in range(1,len(outn)-1)]; rest=inn
            if len(rest)<3: break
        else: inside+=[(rest[0],rest[i],rest[i+1]) for i in range(1,len(rest)-1)]
    return np.array(inside).reshape(-1,3,8),np.array(outside).reshape(-1,3,8)
def corners(x):
    w=at(x); w=w+np.stack([0*w[:,0],lift(w),0*w[:,0]],1); return np.concatenate([w,x['n']@np.linalg.inv(x['m'][:3,:3]),x['uv']],1)[x['tris'][0]]
OVER=lambda q:(q[:,:,1].min(1)>.35)&(abs(q[:,:,0]).min(1)<.6)&(q[:,:,2].max(1)>.9)&(q[:,:,2].min(1)<3.82)
pieces={'fan':[],'intake':[]}; shown=[]
for x in objects:
    if not(x['active'] and len(x['tris'])==1 and x['uv'] is not None): continue
    q=corners(x); k=OVER(q); body=q[~k]; take=q[k]; painted=x['mats']==[1]
    if not(painted or k.any()): continue                                                                            # the F-35A's lamp there goes too
    for key,line in(('fan',FAN),('intake',INTAKE)):
        if len(take): i,take=cut(take,line); painted and pieces[key].append(i[i[:,:,4].mean(1)>.25])
    if k.any() or os.environ.get('SHOW'): q=np.concatenate([body,take]).reshape(-1,8); shown.append(dict(x,path=x['path'],m=np.eye(4),v=q[:,:3],n=q[:,3:6],uv=q[:,6:],tris=[np.arange(len(q)).reshape(-1,3)]))
pieces={k:np.concatenate(v) for k,v in pieces.items()}; roof=np.concatenate(list(pieces.values()))[:,:,:3]
def height(px,pz):
    """the skin there, over the openings"""
    a,b,c3=[roof[:,i][:,[0,2]] for i in range(3)]; p=np.array([px,pz]); cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; d=cr(b-a,c3-a); d=np.where(abs(d)<1e-9,np.nan,d); u=cr(p-a,c3-a)/d; v=cr(b-a,p-a)/d; k=(u>=-.002)&(v>=-.002)&(u+v<=1.002)
    return (roof[k,0,1]+u[k]*(roof[k,1,1]-roof[k,0,1])+v[k]*(roof[k,2,1]-roof[k,0,1])).max() if k.any() else height(px*.985,(pz-pz0(pz))*.985+pz0(pz))
pz0=lambda z:2.95 if z>2 else 1.44
def rim(line,step_=.07,close=True):
    """points along an outline, on the skin"""
    p=[]; ends=np.roll(line,-1,0) if close else line[1:]
    for a,b in zip(line,ends): k=max(1,int(round(np.linalg.norm(b-a)/step_))); p+=[a+(b-a)*i/k for i in range(k)]
    p=np.array(p if close else p+[line[-1]]); return np.array([(x,height(x,z),z) for x,z in p])
def whole(r): return np.concatenate([r,r[:1]])
def shrink(r,by,down=0.,centre=None):
    """the same ring, drawn in to its middle by so many metres, and lower"""
    m=np.array([0,0,r[:,2].mean()]) if centre is None else np.array(centre); d=(r-m)*[1,0,1]; s=np.linalg.norm(d,axis=1,keepdims=True); q=r-d/s*by; q[:,1]-=down; return q

sheet=Sheet(1024); P=sheet.panel; ZC=2.94; RF=.52; YF=.70
# The F-35A has a hump there that ends in an open hole. The F-35B's door is a smooth ramp instead, which meets the skin all around.
def ramp(x,z):
    t=np.clip((z-2.25)/1.3,0,1); flat=height(x,2.25)*(1-t)+height(x,3.55)*t if 2.25<z<3.55 else height(x,z); k=smooth(abs(x),.42,.55); return flat*(1-k)+height(x,z)*k
# 1. The well of the fan: a lip under the skin, a mouth that runs from the outline into the round duct, and the duct.
f=rim(FAN); ang=np.arctan2(f[:,2]-ZC,f[:,0]); circle=lambda r,y:np.stack([r*np.cos(ang),np.full(len(ang),y),ZC+r*np.sin(ang)],1); blend=lambda a,b,t:a*(1-t)+b*t
lip=shrink(f,.022,.006); low=shrink(f,.026,.055); P('lip',[f,lip,low],closed=True,inward=True)
P('mouth',[low]+[blend(low,circle(RF,YF+.10),1-(1-t)**1.7) for t in(.25,.5,.75,1.)]+[circle(RF-.012,YF+.03)],closed=True,inward=True); P('duct',[circle(RF-.012,YF+.03),circle(RF-.012,YF-.28)],closed=True,inward=True,paint='hole')
P('bottom',[whole(circle(RF-.012,YF-.28)),whole(circle(.01,YF-.28))],face=(0,1,0),paint='hole')
for i in range(3): a=np.pi/6+i*2*np.pi/3; d=np.array([np.cos(a),0,np.sin(a)]); tube('hub','strut',np.array([0,YF-.12,ZC])+d*.10,np.array([0,YF-.12,ZC])+d*(RF-.004),.022,.022,10)
# 2. The fan, which turns: a spinner and twisted blades that reach the duct.
spin=[(.17,-.06),(.17,.02),(.155,.07),(.115,.125),(.06,.16),(.004,.172)]; t=np.linspace(0,2*np.pi,25)[:-1]; P('spinner',[np.stack([r*np.cos(t),np.full(24,YF+h),ZC+r*np.sin(t)],1) for r,h in spin],closed=True,paint='hub')
for i in range(22):
    a=2*np.pi*i/22; u=np.array([np.cos(a),0,np.sin(a)]); p=np.array([-u[2],0,u[0]]); rows=[]
    for r in np.linspace(.16,RF-.022,5): w=.052+.035*(r/.5); tilt=np.radians(38+(r-.16)*75); d=p*np.sin(tilt)+np.array([0,-np.cos(tilt),0]); bow=u*0+np.cross(u,d)*.008; c0=np.array([0,YF,ZC])+u*r; rows.append([c0-d*w*.5,c0+bow,c0+d*w*.5])
    for side in(1,-1): P('blade',[[q+np.cross(u,rows[j][2]-rows[j][0])/np.linalg.norm(rows[j][2]-rows[j][0])*.003*side for q in row] for j,row in enumerate(rows)],face=np.cross(u,rows[2][2]-rows[2][0])*side,paint='blade')
# 3. The second intake behind it: a duct that runs down and back to the engine, with a splitter down the middle and two vanes.
g=rim(INTAKE); lip=shrink(g,.02,.006); low=shrink(g,.024,.05); P('lip',[g,lip,low],closed=True,inward=True); down=lambda d,b,k:(lambda q:np.stack([q[:,0]*k,np.full(len(q),low[:,1].mean()-d)*1.+(q[:,1]-low[:,1].mean())*(1-min(1,d*3)),(q[:,2]-1.44)*k+1.44-b],1))(low)
P('intake',[low,down(.12,.02,.97),down(.26,.08,.90)],closed=True,inward=True); P('deep',[down(.26,.08,.90),down(.50,.24,.82)],closed=True,inward=True,paint='hole'); m=down(.50,.24,.82); P('back',[whole(m),whole(m*0+m.mean(0))],face=(0,1,0),paint='hole')
y0=low[:,1].mean(); hull('hub','splitter',[(e*.012,y0-.03-d,z-d*.3) for e in(-1,1) for d in(0,.34) for z in(1.02,1.84)])
for z in(1.28,1.56): hull('hub','vane',[(x*.43,y0-.10-d-abs(x)*.03,z+e*.008-d*.35) for x in(-1,0,1) for e in(-1,1) for d in(0,.16)])
# 4. The doors: the skin itself, a rim, and an inner side with ribs. They hang on arms that reach into the well.
def door(name,tri,ring,thick,ribs,height=height):
    v=tri.reshape(-1,8) if tri is not None else None; tri is not None and made.append(('skin',name,v[:,:3],v[:,3:6]/np.linalg.norm(v[:,3:6],axis=1,keepdims=True),np.arange(len(v)).reshape(-1,3),v[:,6:]))
    o=shrink(ring,.004,.0,(ring[:,0].mean(),0,ring[:,2].mean())); i=shrink(o,.012,thick,(ring[:,0].mean(),0,ring[:,2].mean())); P(name+' edge',[o,i],closed=True); mid=i.mean(0); rows=[i]
    for q in(.10,.14,.55): k=i+(mid-i)*q; rows.append(np.stack([k[:,0],[height(a,b)-thick+(.0 if q==.10 else .016) for a,_,b in k],k[:,2]],1))
    m=rows[-1]*0+mid; m[:,1]=height(mid[0],mid[2])-thick+.016; P(name+' inside',[whole(r) for r in rows+[m]],face=(0,-1,0)); 
    for a,b in ribs: pts=[np.array(a)+(np.array(b)-np.array(a))*q for q in np.linspace(0,1,7)]; \
        [hull('white',name+' rib',[(p[0]+u,height(p[0],p[1])-h,p[1]+w) for p in(pts[j],pts[j+1]) for u,w in((e*.014*(a[0]==b[0]),e*.014*(a[0]!=b[0])) for e in(-1,1)) for h in(thick-.02,thick+.008)]) for j in range(6)]
m=np.array([0,0,2.94]); P('fan door skin',[whole(f)]+[whole(np.array([(x,ramp(x,z),z) for x,_,z in m+(f-m)*q])) for q in(.97,.9,.78,.64,.5,.36,.22,.1,.02)],face=(0,1,0)); door('fan door',None,f,.032,[((-.46,z),(.46,z)) for z in(2.55,3.0,3.42)]+[((x,2.24),(x,3.52)) for x in(-.24,.24)],ramp)
split=lambda s:cut(pieces['intake'],np.array([(0,2.1),(s*2,2.1),(s*2,.8),(0,.8)]))[0]
for s in(-1,1): line=np.array([(0,1.96),(s*.45,1.85),(s*.45,1.03),(0,.92)]); door('intake door '+'LR'[s>0],split(s),rim(line),.024,[((s*.05,z),(s*.40,z)) for z in(1.2,1.44,1.68)])
HF=(0,height(0,AFT+.004)-.03,AFT-.004); HI=height(.44,1.44)-.012
for x in(-.32,.32):
    hull('hub','fan door arm',[(x+e*.018,height(x,AFT+.03)-h,z) for e in(-1,1) for h,z in((.03,AFT+.30),(.05,AFT+.30),(.03,AFT+.05),(.085,AFT+.05))]); tube('hub','fan door arm',(x-.03,HF[1],HF[2]),(x+.03,HF[1],HF[2]),.022,.022,14); hull('hub','fan door arm',[(x+e*.018,y,z) for e in(-1,1) for y,z in((HF[1]-.018,AFT),(HF[1]+.006,AFT),(height(x,AFT+.06)-.03,AFT+.07),(height(x,AFT+.06)-.08,AFT+.07))])
    for e in(-1,1): hull('grey','bracket',[(x+e*.036+u,y,z) for u in(-.006,.006) for y,z in((HF[1]-.05,AFT+.02),(HF[1]+.012,AFT-.014),(HF[1]+.012,AFT+.014),(HF[1]-.07,AFT+.01))])
    a=np.array([x*1.28,height(x,2.5)-.30,2.36]); b=np.array([x*1.28,height(x*1.28,2.62)-.035,2.62]); made_rod=(a,b)
for s in(-1,1):
    for z in(1.16,1.72): hull('hub','intake door arm '+'LR'[s>0],[(s*x,height(x,z)-h,z+e*.014) for e in(-1,1) for x,h in((.445,.004),(.445,.05),(.30,.024),(.30,.05))])
# 5. The belly: a box of vanes under the fan, flush between the bays, which turn the air straight down.
belly=np.concatenate([q[:,:,:3] for q in (corners(x) for x in objects if x['active'] and x['mats']==[1]) for q in [q[(q[:,:,4].mean(1)<-.3)&(q[:,:,1].max(1)<-.3)]]])
def under(px,pz):
    a,b,c3=[belly[:,i][:,[0,2]] for i in range(3)]; p=np.array([px,pz]); cr=lambda u,v:u[:,0]*v[:,1]-u[:,1]*v[:,0]; d=cr(b-a,c3-a); d=np.where(abs(d)<1e-9,np.nan,d); u=cr(p-a,c3-a)/d; v=cr(b-a,p-a)/d; k=(u>=0)&(v>=0)&(u+v<=1); return (belly[k,0,1]+u[k]*(belly[k,1,1]-belly[k,0,1])+v[k]*(belly[k,2,1]-belly[k,0,1])).min() if k.any() else np.nan
V0,V1,VW=2.74,3.74,.24; print('belly',[round(float(under(x,z)),3) for z in(3.0,3.3,3.6,3.9,4.2,4.4) for x in(0,.27)])
r=[(x,z) for x,z in((-VW,V0),(VW,V0),(VW,V1),(-VW,V1),(-VW,V0))]; ringb=lambda k,h:np.array([(x*k,under(x*k,(z-3.24)*k+3.24)-h,(z-3.24)*k+3.24) for x,z in r]); P('vane box',[ringb(1.04,-.004),ringb(1.03,.014),ringb(.94,.014),ringb(.94,.007)],face=(0,-1,0)); P('vane bed',[ringb(.94,.007),ringb(.6,.007),ringb(.3,.007),ringb(.01,.007)],face=(0,-1,0),paint='hole')
for z in np.linspace(V0+.08,V1-.08,9): y=under(0,z); hull('grey','vanes',[(x,y-h,z+w) for x in(-VW*.94,VW*.94) for h,w in((.001,-.005),(.001,.005),(.013,.045),(.013,.036))])
for x in(-.08,.08): hull('grey','vanes',[(x+e*.006,under(x,z)-h,z) for e in(-1,1) for h in(.0,.014) for z in(V0+.03,V1-.03)])
sheet.lay(); xs,zs=np.linspace(-.6,.6,49),np.linspace(2.05,3.85,73); G=np.array([[ramp(x,z) if (np.max([x*a+z*b-q for (a,b),q in zip(*edges(FAN))])<.0) else np.nan for x in xs] for z in zs]); from scipy.ndimage import map_coordinates as sample,distance_transform_edt as near_; G=G[tuple(near_(np.isnan(G),return_indices=True)[1])]; OUT=sample(G,[(sheet.pos[...,2]-2.05)/1.8*72,(sheet.pos[...,0]+.6)/1.2*48],order=1,cval=9)-.05; json_like=dict(HF=HF,HI=HI,FAN=(0,YF,ZC)); print({k:np.round(v,3).tolist() for k,v in json_like.items()})
pos,nor=sheet.pos,sheet.nor; c=np.where((pos[...,1]>.5)[...,None],rgb(.60,.62,.60),rgb(.36,.375,.39))*(1+noise(pos,2.2,5)*.05)[...,None]; outer=(pos[...,1]>.85)&(nor[...,1]>.3)&(pos[...,2]>2.1)&(np.max([pos[...,0]*a+pos[...,2]*b-q for (a,b),q in zip(*edges(FAN))],0)<.02)&(pos[...,1]>OUT); d=-np.max([pos[...,0]*a+pos[...,2]*b-q for (a,b),q in zip(*edges(FAN))],0); c=c*(1-.25*np.clip((.95-pos[...,1])/.3,0,1))[...,None]; g=(d<.007)|(abs(d-.075)<.003)|((abs(pos[...,2]-2.55)<.003)&(d>.075)); grey_=mix(rgb(.335,.35,.365),rgb(.375,.39,.405),step(noise(pos,2.6,9),-.3,.3))*.97*(1-.4*g[...,None]); c=np.where(outer[...,None],grey_,c); c[~sheet.hit]=rgb(.5,.5,.5); write(out,'sheet',c); dents=bumps(np.zeros(pos.shape[:2],'f4'),1024,1.); dents.save(WORK+'f35b_bumps.png')

# 6. The nozzle: three pieces of pipe, each with a round end that fills the gap to the one before while they stand at an angle, and petals around the mouth.
joints={'Lift nozzle 1':(0,-.08,-4.2),'Lift nozzle 2':(0,-.08,-4.35),'Lift nozzle 3':(0,-.08,-4.5),'Lift fan':(0,.25,ZC),'Lift frame':(0,0,0),'Lift vanes':(0,0,0),'Lift fan door':HF,'Lift intake door L':(-.45,HI,1.44),'Lift intake door R':(.45,HI,1.44)}
def ring(name,rows,paint,inward=False): t=np.linspace(0,2*np.pi,49)[:-1]; x,y,z=joints.get(name,(0,-.08,-4.2)); N=Sheet(64,50.); N.panel(name,[np.stack([x+r*np.cos(t),y+r*np.sin(t),np.full(48,z+d)],1) for r,d in rows],closed=True,inward=inward,paint=paint); v=np.array(N.panels[0][2]); v2,n,w,q=creased(v,N.panels[0][3],50.); made.append((paint,name,v2,n,q))
def pipe(name,r0,r1,long): arc=[(max(r0*np.sin(a),.01),r0*np.cos(a)) for a in np.linspace(.9,np.pi/2,7)]; ring(name,arc+[(r0,-.03),(r0+.012,-.035),(r0+.012,-.075),(r0,-.08),(r1,-long),(r1-.02,-long)],'grey' if name[-1]!='2' else 'hot'); ring(name,[(r0-.03,.10),(r1-.03,-long)],'inside',True)
pipe('Lift nozzle 1',.62,.60,.47); pipe('Lift nozzle 2',.595,.575,.47); pipe('Lift nozzle 3',.57,.555,.16); x,y,z=joints['Lift nozzle 3']; N=15
ring('tunnel',[(.705,-.11),(.69,-.09),(.625,.06),(.60,.10)],'inside',True)                                                     # closes the gap between the tail's opening and the round end of the first pipe
for i in range(N):
    a0,a1=[2*np.pi*(i+q)/N for q in(.02,.98)]; am=(a0+a1)/2; p=lambda r,a,d:(x+r*np.cos(a),y+r*np.sin(a),z-d)
    for r,e in((0,1),(.02,-1)): P2=[p(.56-r,a0,.15),p(.56-r,am,.15),p(.56-r,a1,.15),p(.47-r,a1,.52),p(.44-r,am,.63),p(.47-r,a0,.52)]; made_t=np.array([(0,1,5),(1,4,5),(1,2,3),(1,3,4)]); v=np.array(P2); n0=np.cross(v[1]-v[0],v[5]-v[0]); out_=np.array([np.cos(am),np.sin(am),0]); made_t=made_t if (n0@out_>0)==(e>0) else made_t[:,::-1]; add('hot' if e>0 else 'inside','Lift nozzle 3',v,made_t)
    hull('hot','Lift nozzle 3',[p(r,a1+q,d) for q in(-.03,.07) for r,d in((.545,.16),(.572,.16),(.462,.50),(.478,.50))])
tube('inside','Lift nozzle 3',(x,y,z+.02),(x,y,z+.05),.53,.53,30); tube('hot','Lift nozzle 3',(x,y,z-.16),(x,y,z+.03),.05,.20,20)
at_rest=[dict(path=name,active=True,m=np.block([[np.eye(3),np.array(p,float)[:,None]],[np.zeros((1,3)),np.ones((1,1))]])) for name,p in joints.items()]
def hanger(name,_): return name if name in joints else 'Lift fan door' if name.startswith('fan door') else 'Lift intake door '+name[12] if name.startswith('intake door ') and 'arm' not in name else 'Lift intake door '+name[-1] if name.startswith('intake door arm') else 'Lift vanes' if name.startswith('vane ') or name=='vanes' else 'Lift fan' if name in('spinner','blade') else 'Lift frame'
save(os.path.join(out,'f35b.bin'),at_rest,hanger)
if os.environ.get('SHOW'):
    R=lambda ax,deg:(lambda c,s:np.array([[1,0,0],[0,c,-s],[0,s,c]]) if ax=='x' else np.array([[c,-s,0],[s,c,0],[0,0,1]]))(np.cos(np.radians(deg)),np.sin(np.radians(deg))); T=lambda p,r=np.eye(3):np.block([[r,np.array(p,float)[:,None]],[np.zeros((1,3)),np.ones((1,1))]])
    pose={k:T(p) for k,p in joints.items()}; pose['Lift fan door']=T(HF,R('x',-62)); pose['Lift intake door L']=T(joints['Lift intake door L'],R('z',106)); pose['Lift intake door R']=T(joints['Lift intake door R'],R('z',-106))
    pose['Lift nozzle 1']=T(joints['Lift nozzle 1'],R('x',-30)); pose['Lift nozzle 2']=pose['Lift nozzle 1']@T((0,0,-.45),R('x',-30)); pose['Lift nozzle 3']=pose['Lift nozzle 2']@T((0,0,-.45),R('x',-30)); end=[]
    for paint,name,v,n,t,*uv in made: j=hanger(name,0); M=pose[j]@np.linalg.inv(T(joints[j])); end.append((1 if paint=='skin' else paint,name,v@M[:3,:3].T+M[:3,3],n@M[:3,:3].T,t,*uv))
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    for x in shown:                                                                                                 # the round nozzle: the loose pieces that lie wholly in the tail's opening
        t=x['tris'][0]; q=x['v'][t].mean(1); tail=(q[:,2]<-4.24)&(q[:,0]**2+(q[:,1]+.1)**2<.55); k=np.unique(x['v'].round(4),axis=0,return_inverse=True)[1].ravel()[t]
        piece=connected_components(coo_matrix((np.ones(2*len(k)),(k[:,:2].T.ravel(),k[:,1:].T.ravel())),(k.max()+1,)*2),False)[1][k[:,0]]; x['tris']=[t[np.isin(piece,piece[~tail])]]
    pickle.dump((shown,end),open(WORK+'f35b_show.pkl','wb'))
