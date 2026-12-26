"""Paints on the aircraft itself, in metres, instead of on the sheet: so lines run on from part to part."""
import os,sys,re
import numpy as np
WORK=os.environ['P220_WORK']
from PIL import Image,ImageDraw,ImageFont
from scipy import ndimage as nd
S=4096
def step(a,b,x):
    t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(a,b,t): return a+(b-a)*t[:,None]
def rgb(h): return np.array([int(h[i:i+2],16) for i in (0,2,4)],'f4')/255
FD='/usr/share/fonts'
import subprocess
def font(name,style,size):
    f=subprocess.run(['fc-match','-f','%{file}|%{index}',f'{name}:style={style}'],capture_output=True,text=True).stdout.split('|'); 
    F=ImageFont.truetype(f[0],size,index=int(f[1])&0xffff)
    try: F.set_variation_by_name(style)
    except Exception: pass
    return F
class Sheet:
    def __init__(s):
        d=np.load(WORK+'/map.npz'); part=d['part']; s.names=[str(n) for n in d['names']]
        # carry the edge of every island outwards so the smaller mips stay clean
        far,(r,c)=nd.distance_transform_edt(part==0,return_indices=True); s.near=(r.astype('i2'),c.astype('i2')); s.use=far<10; s.r,s.c=r[s.use],c[s.use]
        p=d['pos'][s.r,s.c]; n=d['nor'][s.r,s.c].astype('f4'); s.part=np.abs(part[s.r,s.c])
        s.x,s.y,s.z=p.T; s.nx,s.ny,s.nz=n.T; s.side=np.where(s.x<0,-1,1).astype('i1')
        G=lambda rx: np.array([bool(re.search(rx,k)) for k in s.names])[s.part]
        s.engine=G('^engine_\\d|everserDoor'); s.fin=G('vstab|rudder|fintip'); s.stab=G('hstab|elev'); s.tip=G('^wingtip'); s.pylon=G('Pylon')
        s.wing=G('^wing\\d|^flap|aileron|slat|spoiler'); s.slat=G('slat'); s.gear=G('^gear_|wheel|axle'); s.radome=G('Radome|globaleye'); s.laser=G('laser')
        s.hull=~(s.engine|s.fin|s.stab|s.tip|s.pylon|s.wing|s.gear|s.radome|s.laser); s.belly=G('^belly')
        s.t=np.arctan2(s.y-.15,np.abs(s.x)); s.arc=.15+1.87*s.t; k=step(14.2,17.2,s.z)*s.hull; s.arc=s.arc*(1-k)+s.y*k          # height along the skin instead of straight up
        s.outer=np.where(s.hull,(s.nx*s.side>-.2),True)
        ao=np.asarray(Image.open(WORK+'/P220_skin_ao.png').convert('L').resize((S,S),Image.BICUBIC),'f4')/255
        line=np.clip(nd.uniform_filter(ao,41)-ao,0,1); s.seam=np.clip(line[s.r,s.c]*3.2,0,1); s.seam[s.radome]=0; s.ao=ao[s.r,s.c]
        s.n1=s.noise(.9,1); s.n2=s.noise(.22,2); s.streak=s.noise3(s.z*9,s.arc*.8,s.side*3.,3)
    def noise(s,scale,seed): return s.noise3(s.x/scale,s.y/scale,s.z/scale,seed)
    def noise3(s,a,b,c,seed):
        g=np.random.default_rng(seed).random((64,64,64)).astype('f4')
        return nd.map_coordinates(g,[a%64,b%64,c%64],order=1,mode='grid-wrap')
    def image(s,v,fill=(0,0,0)):
        k=v.shape[1] if v.ndim>1 else 1; im=np.zeros((S,S,k),'f4'); im[:]=fill if k>1 else fill[0]; im[s.r,s.c]=v.reshape(-1,k); return im
def rows(d,every,w):  # distance to a repeating line
    return np.abs((d+every/2)%every-every/2)
FR=[16.15,11.19,9.85,8.95,6.71,5.85,4.48,2.24,0.,-2.65,-4.48,-6.72,-8.96,-11.13]
def rects(s):
    """doors and hatches: z back, z front, height low, high, side (0 both), corner"""
    return [(13.75,14.76,-.61,1.34,0,.12),(3.39,4.11,-.2,1.15,0,.1),(2.3,3.0,-.2,1.15,0,.1),(-5.31,-1.8,-.45,1.34,-1,.1),(-11.41,-10.4,-.61,1.27,0,.12),(10.3,11.8,-1.78,-.8,1,.1)]
def box(a,b,cx,cy,w,h,r):
    qx=np.abs(a-cx)-w/2+r; qy=np.abs(b-cy)-h/2+r; return np.hypot(np.maximum(qx,0),np.maximum(qy,0))+np.minimum(np.maximum(qx,qy),0)-r
def line(d,w,soft=.006): return 1-step(w/2-soft,w/2+soft,np.abs(d))
def stamp(col,s,mask,u,v,img,width,color=None,alpha=1.):
    """img: PIL RGBA (or L with a colour), centred at u=v=0, u to the right as the viewer sees it, v up"""
    a=np.asarray(img.convert('RGBA') if color is None else img.convert('L'),'f4')/255; h,w=a.shape[:2]; k=w/width
    i=np.where(mask&(np.abs(u)<width/2)&(np.abs(v)<h/k/2))[0]
    a=nd.gaussian_filter(a,(max(0,k*.004),max(0,k*.004))+((0,) if a.ndim==3 else ()))
    P=[h/2-v[i]*k-.5,w/2+u[i]*k-.5]
    if color is None:
        c=np.stack([nd.map_coordinates(a[...,q],P,order=1) for q in range(4)],1); m=c[:,3:]*alpha; col[i]=col[i]*(1-m)+c[:,:3]*m
    else:
        m=nd.map_coordinates(a,P,order=1)[:,None]*alpha; col[i]=col[i]*(1-m)+color*m
def text(t,name='Inter Display',style='SemiBold',size=300,track=0,slant=0.):
    f=font(name,style,size); w=sum(f.getlength(c)+track*size for c in t)-track*size
    im=Image.new('L',(int(w+size*.9),int(size*1.3))); d=ImageDraw.Draw(im); x=size*.4
    for c in t: d.text((x,size*.1),c,fill=255,font=f); x+=f.getlength(c)+track*size
    if slant: im=im.transform(im.size,Image.AFFINE,(1,slant,-slant*size*.8,0,1,0),Image.BICUBIC)
    b=im.getbbox(); return im.crop((b[0]-8,b[1]-8,b[2]+8,b[3]+8))
def along(s,z0): return (s.z-z0)*s.side      # what a viewer beside the aircraft sees as rightwards
def label(col,s,t,z0,h0,height,color,side=0,where=None,alpha=1.,**k):
    im=text(t,**k); W=height*im.width/im.height
    m=(s.hull if where is None else where)&s.outer&((s.side==side) if side else True)
    stamp(col,s,m,along(s,z0),s.arc-h0 if where is None else s.y-h0,im,W,rgb(color),alpha)
def crest():
    """the ring, triangle and stacked discs the country uses, drawn in one colour"""
    im=Image.new('L',(800,800)); d=ImageDraw.Draw(im); d.ellipse((40,40,760,760),fill=255); d.ellipse((105,105,695,695),fill=0)
    d.polygon([(400,660),(400-235,250),(400+235,250)],fill=255); 
    for row,n in enumerate((4,3,2,1)):
        for i in range(n): cx=400+(i-(n-1)/2)*82; cy=303+row*78; d.ellipse((cx-30,cy-30,cx+30,cy+30),fill=0)
    return im.resize((400,400),Image.LANCZOS)
def detail(s):
    """what every livery shares: relief (metres), dirt, and where bare metal shows"""
    H=-.0035*s.seam; riv=np.zeros(len(s.x),'f4'); fine=np.zeros_like(riv)
    hull=s.hull&s.outer
    # frames and stringers of the hull
    for z in FR:
        for o in(-.045,.045): fine=np.maximum(fine,line(s.z-z-o,.016)*(rows(s.arc,.075,0)<.011)*hull)
    for z0 in np.arange(-11,16,.56):
        if min(abs(z0-f) for f in FR)>.2: fine=np.maximum(fine,.6*line(s.z-z0,.014)*(rows(s.arc,.075,0)<.010)*hull)
    lap=np.minimum(np.abs(s.arc-1.75),np.minimum(np.abs(s.arc+.55),np.abs(s.arc+1.6)))
    barrel=hull&(s.z<15.5)&(s.z>-11.1)&~s.belly
    seam2=line(lap,.012)*barrel; H-=.002*seam2
    fine=np.maximum(fine,line(np.abs(lap)-.04,.016)*(rows(s.z,.075,0)<.011)*barrel)
    # wings and tail
    ax=np.abs(s.x); fr=4.17-.4815*(ax-2.5); re_=np.where(ax<5.5,1.4-.23*(ax-2.5),.71-.402*(ax-5.5))
    w=s.wing&~s.slat
    fine=np.maximum(fine,line(rows(ax-2.5,1.5,0)-.05,.022)*(rows(s.z,.1,0)<.014)*w)
    for f in(fr,re_): fine=np.maximum(fine,line(np.abs(s.z-f)-.05,.022)*(rows(ax,.1,0)<.014)*w)
    fine=np.maximum(fine,.6*line(rows(ax-1.75,.75,0),.02)*(rows(s.z,.1,0)<.013)*w)
    for q in(.33,.66): fine=np.maximum(fine,.5*line(s.z-(fr*(1-q)+re_*q),.02)*(rows(ax,.1,0)<.013)*w)
    H+=.0009*fine
    # doors
    door=np.zeros_like(riv)
    for a,b,lo,hi,side,r in rects(s):
        m=hull&((s.side==side) if side else True)&~s.belly; door=np.maximum(door,line(box(s.z,s.y,(a+b)/2,(lo+hi)/2,b-a,hi-lo,r),.022)*m)
    H-=.005*door
    # service hatches on the hull and access plates under the wing
    rng=np.random.default_rng(5); hatch=np.zeros_like(riv)
    for i in range(26):
        z=rng.uniform(-10,15); h=rng.choice([-.95,-1.2,-1.9,-2.2]) ; sd=rng.choice([-1,1]); W,Hh=rng.choice([.28,.4,.6]),rng.choice([.22,.3,.4])
        hatch=np.maximum(hatch,line(box(s.z,s.arc,z,h,W,Hh,.05),.016)*hull*(s.side==sd)*~s.belly)
    under=s.wing&~s.slat&(s.ny<0)
    c=(fr+re_)/2
    hatch=np.maximum(hatch,line(np.hypot(((ax-3.25+.375)%.75-.375),(s.z-c)*.75)-.17,.014)*under)
    H-=.0025*hatch
    ex,ey=np.abs(s.x)-5.35,s.y+2.25; er=np.hypot(ex,ey); ea=np.arctan2(ex,ey)
    en=np.zeros_like(riv)
    for z in(6.2,3.95): en=np.maximum(en,line(s.z-z,.014)*s.engine)
    en=np.maximum(en,line(np.minimum(np.abs(ea),np.abs(np.abs(ea)-np.pi))*er,.014)*s.engine*(s.z<6.2)*(s.z>3.95)); H-=.003*en
    for z in(6.14,4.01): fine=np.maximum(fine,line(s.z-z,.02)*(rows(ea*1.05,.09,0)<.013)*s.engine); 
    H+=.0009*fine*s.engine
    seams=np.clip(s.seam+.8*seam2+door+.7*hatch+.8*en,0,1)
    lip=step(6.2,6.206,s.z)*s.engine
    return dict(H=H,fine=fine,seams=seams,lip=lip,er=er,ea=ea,fr=fr,re=re_,door=door)
def dress(s,D,col,dirt,panel=.022):
    """panel tint, seams, rivets, streaks and soot over a paint scheme"""
    # every panel a touch lighter or darker
    pz=np.searchsorted(np.array(sorted(FR)),s.z); pa=np.digitize(s.arc,[-1.6,-.55,1.75]); ax=np.abs(s.x); pw=np.floor((ax-2.5)/1.5)+20
    pc=(s.z>D['re'])+2*(s.z>D['fr'])
    k=np.where(s.wing,pw*7+pc+40*(s.ny>0),pz*5+pa*3).astype(int)+s.side.astype(int)*200+500
    tint=np.random.default_rng(9).normal(0,1,4000)[k%4000]; tint=np.where(s.hull|s.wing,tint,0)
    f=1+panel*np.clip(tint,-1.6,1.6)+.05*dirt*(s.n1-.5)+.05*dirt*(s.n2-.5)
    col=col*f[:,None]
    grime=np.array([.17,.155,.135],'f4')
    col=mix(col,grime,np.clip(D['seams']*(.42+.25*dirt),0,1))
    col=mix(col,grime,D['fine']*(.10+.18*dirt))
    low=step(-.6,-1.7,s.y)*s.hull; run=step(.55,.95,s.streak)
    col=mix(col,grime,np.clip(dirt*(.16*low+.16*run*step(1.5,-.8,s.arc)*s.hull),0,1))
    up=s.wing&(s.ny>0); wrun=step(.6,.95,s.noise3(np.abs(s.x)*7,s.z*.5,s.side*2.,4))
    col=mix(col,grime,dirt*.18*wrun*up*step(D['fr'],D['re'],s.z)); 
    behind=(s.wing|s.pylon)&(s.ny<0)&(s.z<1.5); col=mix(col,grime,.45*dirt*behind*np.exp(-((np.abs(s.x)-5.35)/.75)**2))
    col=mix(col,grime,.5*s.engine*step(3.95,2.6,s.z)*(.35+.65*dirt))
    hot=s.hull&(s.z<-17.8); col=mix(col,np.array([.12,.12,.125],'f4'),hot*step(-17.8,-18.5,s.z)*1.)
    metal=np.array([.72,.73,.74],'f4')*(1-.06*s.n2)[:,None]
    m=D['lip'][:,None]; col=col*(1-m)+metal*m
    g=s.gear[:,None]; col=np.where(g,np.array([.62,.63,.63],'f4')*(.85+.15*s.n2)[:,None],col)
    return np.clip(col,0,1)
def marks(s,D,col,ink,edge,stripe,exitc='c33a32'):
    """small print and door frames"""
    for i,(a,b,lo,hi,side,r) in enumerate(rects(s)):
        m=s.hull&s.outer&((s.side==side) if side else True)&~s.belly; d=box(s.z,s.y,(a+b)/2,(lo+hi)/2,b-a+.12,hi-lo+.12,r+.05)
        if stripe: col=mix(col,rgb(stripe),line(d,.045)*m*(.9 if i!=3 and i!=5 else .0))
        zc=(a+b)/2
        if i in(0,4): label(col,s,'EXIT',zc,hi+.24,.09,exitc,side)
        if i in(1,2): label(col,s,'PUSH TO OPEN',zc,lo-.17,.05,ink,side,alpha=.8)
        if i==3: label(col,s,'CARGO DOOR   KEEP CLEAR',zc,lo-.17,.06,ink,side,alpha=.8)
    # engine warnings
    im=Image.new('L',(1500,300)); d=ImageDraw.Draw(im); d.polygon([(20,150),(210,30),(160,150),(210,270)],fill=255); t=text('DANGER','Inter Display','Bold',190); im.paste(t.resize((int(t.width*.95),int(t.height*.95))),(270,60))
    im=im.crop((0,0,300+t.width,300))
    for sg in(-1,1):          # the arrow points forward on both sides of the engine
        m=s.engine&(s.nx*sg>.3); u=(s.z-5.25)*sg; pic=im if sg<0 else None
        if sg>0:
            f=Image.new('L',im.size); f.paste(im.crop((270,0,im.width,300)),(0,0)); f.paste(im.crop((0,0,230,300)).transpose(Image.FLIP_LEFT_RIGHT),(im.width-235,0)); pic=f
        stamp(col,s,m,u,(s.y+2.15),pic,.95,rgb(exitc),.95)
    col=mix(col,rgb(exitc),line(s.z-5.93,.03)*s.engine*.95)
    # walkway on the wing roots, seen from above
    up=s.wing&(s.ny>.3); ax=np.abs(s.x)
    for q in(.12,.88): col=mix(col,rgb(ink),.6*line(s.z-(D['fr']*(1-q)+D['re']*q),.035)*up*(ax>2.6)*(ax<11.4))
    t=text('NO STEP','Inter Display','SemiBold',120)
    for a in(4.2,7.6,11.0,14.2):
        for f,o in((D['re'],-.22),(D['fr'],.17)): stamp(col,s,up,(ax-a)*s.side,(s.z-f-o)+.44*(ax-a),t,.5,rgb(ink),.7)
    return col
