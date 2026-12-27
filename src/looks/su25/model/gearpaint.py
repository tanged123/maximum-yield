"""Paints the landing gear's sheet from what gearsheet.py measured. Writes gear_b.png (colour) and gear_m.png (red metal, alpha gloss)."""
import numpy as np,os,pickle
from PIL import Image,ImageDraw
from scipy.ndimage import distance_transform_edt,gaussian_filter,zoom
D=os.environ['SU25_WORK']+'/sheet/'; z=np.load(D+'gear_bake.npz'); ao,edge,pos,cov=[z[k] for k in('ao','edge','pos','cov')]; S=ao.shape[0]
K=['strut','chrome','tyre','hub','bay','fender']; im=Image.new('L',(S,S),0); d=ImageDraw.Draw(im)
for x in pickle.load(open(D+'gear_pc.pkl','rb')):
    n=len(x['luv'])//x['turn']
    for q in x['luv'][:n]: d.polygon([(a*S,(1-b)*S) for a,b in q],fill=K.index(x['kind'])+1,outline=K.index(x['kind'])+1)
kind=np.asarray(im)
# everything between the pieces takes the nearest piece's values, so the smaller sizes don't bleed
i,j=distance_transform_edt(~(cov&(kind>0)),return_distances=False,return_indices=True); ao,edge,kind,pos=ao[i,j],edge[i,j],kind[i,j],pos[i,j]
ao=gaussian_filter(ao,.8)
rng=np.random.default_rng(3)
def noise(f):                       # smooth noise in space, so it runs on across the cuts of the sheet
    g=rng.random((24,24,24)).astype('f4'); p=(pos*f)%24; a=np.floor(p).astype(int); t=p-a; t=t*t*(3-2*t); r=0
    for c in range(8): o=[(c>>k)&1 for k in range(3)]; r=r+g[tuple((a[...,k]+o[k])%24 for k in range(3))]*np.prod([t[...,k] if o[k] else 1-t[...,k] for k in range(3)],axis=0)
    return r
n1,n2,n3=noise(14),noise(47),noise(160); fine=.5*n2+.5*n3
lin=lambda h:np.array([(int(h[k:k+2],16)/255)**2.2 for k in(0,2,4)],'f4')
B={'strut':('8d979c',.0,.46),'chrome':('c9ccd0',1.,.80),'tyre':('1d1d1e',0.,.16),'hub':('41673f',0.,.42),'bay':('8c958c',0.,.30),'fender':('456348',0.,.38)}
col=np.zeros((S,S,3),'f4'); me=np.zeros((S,S),'f4'); gl=np.zeros((S,S),'f4')
for k,(h,m,g) in B.items(): w=kind==K.index(k)+1; col[w]=lin(h); me[w]=m; gl[w]=g
mix=lambda a,b,w:a+(b-a)*w[...,None]
paint=np.isin(kind,[1,4,5,6]); tyre=kind==3; chrome=kind==2
# grime where air and rain don't reach, uneven colour everywhere
col*= (1+.16*(n1-.5)+.10*(n2-.5))[...,None]
dirt=np.clip((.75-ao)*1.1+.55*(n1-.45),0,1)*(paint*.55+chrome*.35); col=mix(col,lin('3b352c'),dirt); gl*=1-.45*dirt
streak=np.clip((n2-.63)*5,0,1)*np.clip(1.1-ao,0,1)*paint*.5; col=mix(col,lin('24211d'),streak)
# bare metal on the edges and in a few chips
wear=np.clip(((1-edge)-.10)*7,0,1)*np.clip((fine-.40)*6,0,1); chip=np.clip((n3-.80)*14,0,1)*np.clip((n1-.5)*5,0,1); w=np.maximum(wear,chip)*paint*(kind!=5)*.85
col=mix(col,lin('a8a9a8'),w); me=np.maximum(me,w*.9); gl=gl+(.62-gl)*w
# rubber: a scrubbed, dusty tread, and moulded rings and fine ribs on the side walls
nose=pos[...,2]>1; mid=np.where(nose[...,None],np.array([-.055,-1.434,2.874],'f4'),np.array([-1.248,-1.3,-.63],'f4')); q=pos-mid; r=np.hypot(q[...,1],q[...,2]); R=np.where(nose,.320,.449); rim=np.where(nose,.165,.235)
up=np.clip((r-rim)/(R-rim),0,1); turn=np.arctan2(q[...,1],q[...,2]); tread=np.clip((up-.86)*14,0,1); ring=lambda at,w:np.exp(-((up-at)/w)**2)
light=.9*ring(.10,.014)+.7*ring(.17,.010)+.9*ring(.47,.012)+.6*ring(.53,.010)+.8*ring(.80,.014); dark=ring(.135,.012)+ring(.50,.012)+.8*ring(.83,.012)
ribs=(.5+.5*np.cos(turn*8*np.where(nose,14,20)))*np.clip((up-.56)*20,0,1)*np.clip((.77-up)*20,0,1)
rubber=mix(col,lin('55514a'),np.clip(.10+.30*n1+.30*(n2-.3)+.15*(n3-.5)+.30*tread*(.6+.8*n3),0,.75)); rubber=mix(rubber,lin('77736b'),np.clip(.42*light+.16*ribs,0,.6)); rubber*=(1-.55*np.clip(dark,0,1))[...,None]
col=np.where(tyre[...,None],rubber,col); gl=np.where(tyre,.30-.14*tread+.10*light,gl)
col*=(.35+.65*np.clip(ao*1.25,0,1)**.8)[...,None]; gl*=.6+.4*np.clip(ao*1.5,0,1)
s=lambda a:(np.clip(a,0,1)*255+.5).astype('u1')
Image.fromarray(s(np.clip(col,0,1)**(1/2.2))).save(D+'gear_b.png',compress_level=1); q=np.zeros((S,S,4),'u1'); q[...,0]=q[...,1]=q[...,2]=s(me); q[...,3]=s(gl); Image.fromarray(q,'RGBA').save(D+'gear_m.png',compress_level=1)
