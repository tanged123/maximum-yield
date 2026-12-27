"""The skin sheet: relief, wear and gloss on what lines.py laid out. Writes skin_b.png, skin_n.png and skin_m.png."""
import numpy as np,time
from lines import *
from PIL import ImageDraw,ImageFont
allsk=sk|own; g=lambda a,s_:gaussian_filter(a.astype('f4'),s_)
P=lambda a,b,c:pos*np.array([a,b,c],'f4')+40
n_big=noise(P(1.1,1.1,1.1),1); n_mid=noise(P(6,6,6),2); n_fine=noise(P(42,42,42),3); n_flow=noise(P(17,17,1.0),4); n_flow2=noise(P(38,38,2.6),5); say('noise')
rv=np.zeros((S,S),'f4'); q=np.floor(R).astype(int); fr=R-q
for a in(0,1):
    for b in(0,1): np.add.at(rv,(np.clip(q[:,0]+a,0,S-1),np.clip(q[:,1]+b,0,S-1)),(fr[:,0] if a else 1-fr[:,0])*(fr[:,1] if b else 1-fr[:,1]))
line1=g(allsk,.95)*2.45; line_soft=g(allsk,6)*12; rv1=g(rv,.95)*5.6; rv_soft=g(rv,5)*40
# ---- relief, heights in points of the sheet
lowf=noise(P(3.2,3.2,2.2),6)
h=-1.05*np.clip(line1,0,1)+.62*rv1-.20*np.clip(rv_soft,0,1.5)+5.0*lowf+.10*n_fine
seam=cov&~binary_erosion(cov,iterations=2)
h=np.where(cov,h,0); hy,hx=np.gradient(h); hx,hy=[np.where(binary_erosion(cov,iterations=2),a,0) for a in(hx,hy)]
nrm=np.dstack([-hx,hy,np.ones_like(hx)]); nrm/=np.linalg.norm(nrm,axis=2,keepdims=True); say('relief')
# ---- colour
body=~part('Turbine','EngineNozzle','EngineExhaust','Intake','Cockpit','LightBox','Chaffs')
metalpart=part('EngineNozzle','EngineExhaust')
c=col.copy(); cell=(np.floor((z+20)/1.24)*7+np.floor((y+5)/.5)*13+np.floor((x+9)/1.2)*29+pid*3).astype(int)%97; tone=np.random.default_rng(5).random(97).astype('f4')[cell]
c*=(1+.075*(tone-.5)+.20*(n_big-.5)+.09*(n_mid-.5)+.05*(n_fine-.5))[...,None]
fade=np.clip(ny,0,1)*np.clip(n_big*1.4-.35,0,1)*.17*body; c=mix(c,c*.8+.09,fade)                         # sun from above
streak=np.clip((n_flow-.52)*2.6,0,1)*(.45+.55*n_mid); fromline=np.clip(line_soft,0,1)
low=np.clip(.35-ny,0,1.2)/1.2                                                                             # sides and belly are dirtier
grime=np.clip(.20*streak*(.4+low)+.30*fromline*(.35+.9*n_flow)+.10*np.clip((n_mid-.5)*2,0,1)*low,0,.6)*body
c=mix(c,c*.42+lin('2c261e')*.35,grime)
c=mix(c,c*.22,np.clip(line1,0,1)*.62*body); c=mix(c,c*.55,np.clip(g(rv,1.7)*9,0,1)*.36*body)
# leaks: dark runs under the engines and behind the gun, soot by the nozzles
oil=np.clip((n_flow2-.60)*5,0,1)*eng*np.clip((-.15-y)*2.2,0,1)*np.clip((1.2-z)*.8,0,1); c=mix(c,lin('1d1914'),oil*.42)
soot=np.clip((-2.7-z)/1.5,0,1)*eng*np.clip(.35+.9*n_flow,0,1)+np.clip((-3.4-z)/1.2,0,1)*np.clip((z+7.2)/2.2,0,1)*(fus|part('Tail'))*np.clip((np.abs(x)-.28)*5,0,1)*np.clip(1-np.abs(y-.15)/.75,0,1)*(.4+.8*n_flow)
c=mix(c,lin('26221d'),np.clip(soot,0,1)*.55)
gx,gy,gz=[float(np.median(a[part('Gun')])) if part('Gun').any() else v for a,v in((x,-.25),(y,-.75),(z,4.6))]
gun=fus*np.exp(-((x-gx)/.20)**2)*np.clip((gz+.5-z)/.3,0,1)*np.clip((z-gz+2.6)/2.3,0,1)*(y<gy+.35)*(.3+n_flow); c=mix(c,lin('1b1815'),np.clip(gun,0,1)*.6)
# worn metal: front edges, and chips along the lines where people work
front=np.clip((nz-.72)*6,0,1)*(wing|slat|tail|stab|eng|pyl); chips=np.clip(front*np.clip((n_fine*.55+n_mid*.6-.60)*9,0,1)+fromline*np.clip((n_fine*.5+n_mid*.7-.80)*12,0,1)*.8*(ny>-.4)*(z<5.2),0,1)*body
c=mix(c,lin('9b9d9c'),chips*.85)
# burnt steel
heat=np.clip(n_flow*.8+n_mid*.4,0,1); c=np.where(metalpart[...,None],mix(np.broadcast_to(lin('6b625a'),c.shape),np.broadcast_to(lin('3a3431'),c.shape),heat),c).astype('f4')
tb=part('Turbine'); c=np.where(tb[...,None],lin('55585c'),c); ik=part('Intake'); c=np.where(ik[...,None],lin('8f979b')*(.75+.4*n_mid)[...,None],c).astype('f4')
# ---- small stencils
F=lambda k:ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',k); T_=Image.new('L',(S*1,S*1),0); dr=ImageDraw.Draw(T_); T2=Image.new('L',(S,S),0); d2=ImageDraw.Draw(T2)
def text(u,v,t,k=11,red=False): (d2 if red else dr).text((u*4096/1932,v*4096/1932),t,font=F(k),fill=230,anchor='mm')
for u in(700,560,350,230): text(u,1277,'НЕ СТУПАТЬ',13)
for u in(1000,1150,1380,1500): text(u,1277,'НЕ СТУПАТЬ',13)
for u,v,t in((545,222,'ЗЕМЛЯ'),(465,232,'28 В'),(357,232,'115 В  400 Гц'),(1000,140,'ТОПЛИВО'),(1300,120,'МАСЛО'),(1700,185,'ДОМКРАТ'),(1545,488,'115 В  400 Гц'),(1430,488,'28 В'),(840,320,'ТОПЛИВО'),(300,345,'МАСЛО'),(200,430,'ДОМКРАТ'),(560,850,'ОСМОТР'),(300,900,'ДРЕНАЖ'),(1180,850,'ОСМОТР'),(1430,900,'ДРЕНАЖ')): text(u,v,t,11)
for u,v in((560,70),(1390,330)): text(u,v,'ОПАСНО  КАТАПУЛЬТА',11,True)
for u,v in((800,790),(925,790)): text(u,v,'ОПАСНО  ВОЗДУХОЗАБОРНИК',12,True)
A1=np.asarray(T_).astype('f4')/255*(.55+.6*n_mid); A2=np.asarray(T2).astype('f4')/255*(.6+.5*n_mid); dark=np.array([.02,.02,.02],'f4'); lum=c.mean(2); ink=np.where((lum<.10)[...,None],np.array([.42,.42,.38],'f4'),dark); c=mix(c,ink,np.clip(A1,0,1)*.8*cov); c=mix(c,lin('a02418'),np.clip(A2,0,1)*.9*cov)
# ---- gloss and metal
gl=.36+.10*(n_mid-.5)+.05*(n_fine-.5)-.10*fade*4-.16*grime/.6-.10*np.clip(soot,0,1)+.22*chips+.10*oil-.12*np.clip(line1,0,1); me=.85*chips
gl=np.where(metalpart,.44+.12*(n_mid-.5),gl); me=np.where(metalpart,.95,me); gl=np.where(tb,.5,gl); me=np.where(tb,.85,me); gl=np.where(k4>.5,gl+.04,gl)
# gaps between the pieces take the nearest colour, so smaller sizes don't bleed
ii=distance_transform_edt(~cov,return_distances=False,return_indices=True); near=lambda a:a[ii[0],ii[1]]
untouched=~binary_dilation(cov,iterations=24)      # what no part of ours uses stays as in the mod (cockpit and weapons may)
c=near(c); c[untouched]=(big**2.2).astype('f4')[untouched]; gl=near(gl.astype('f4')); me=near(me.astype('f4')); gl[untouched]=.3; me[untouched]=0
u8=lambda a:(np.clip(a,0,1)*255+.5).astype('u1')
Image.fromarray(u8(np.clip(c,0,1)**(1/2.2))).save(D+'skin_b.png',compress_level=1); Image.fromarray(u8(nrm*.5+.5)).save(D+'skin_n.png',compress_level=1)
m=np.zeros((S,S,4),'u1'); m[...,0]=m[...,1]=m[...,2]=u8(me); m[...,3]=u8(gl); Image.fromarray(m,'RGBA').resize((2048,2048),Image.BOX).save(D+'skin_m.png',compress_level=1); say('written')
