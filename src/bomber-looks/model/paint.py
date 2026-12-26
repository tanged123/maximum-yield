"""Paints an aircraft in metres on its own skin: python paint.py <aircraft> <maps|gray|green|black|desert>..."""
import os
WORK=os.environ['LOOKS_WORK']
import sys,re,numpy as np,numba as nb
from PIL import Image,ImageDraw,ImageFont
from scipy import ndimage as nd
import subprocess
S=4096
STAGES={'centurion':{1:(10.895,-.492,-2.919),2:(21.79,-.985,-5.838)},'praetor':{1:(18.819,-.822,-5.042),2:(37.638,-1.644,-10.084),3:(56.457,-2.466,-15.126)}}
@nb.njit(parallel=True,fastmath=True,cache=True)
def _step(a,b,x):
    o=np.empty(len(x),np.float32)
    for i in nb.prange(len(x)):
        t=min(max((x[i]-a)/(b-a),0.),1.); o[i]=t*t*(3-2*t)
    return o
@nb.njit(parallel=True,fastmath=True,cache=True)
def _rows(d,e):
    o=np.empty(len(d),np.float32)
    for i in nb.prange(len(d)): q=(d[i]+e/2)/e; o[i]=abs((q-np.floor(q))*e-e/2)
    return o
def step(a,b,x):
    if np.ndim(a)==0 and np.ndim(b)==0 and np.ndim(x)==1: return _step(float(a),float(b),np.asarray(x,'f4'))
    t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def rgb(h): return np.array([int(h[i:i+2],16) for i in(0,2,4)],'f4')/255
@nb.njit(parallel=True,fastmath=True,cache=True)
def _n(g,a,b,c):
    o=np.empty(len(a),np.float32); m=g.shape[0]-1
    for i in nb.prange(len(a)):
        fa=np.floor(a[i]);fb=np.floor(b[i]);fc=np.floor(c[i]);ia=int(fa);ib=int(fb);ic=int(fc);u=a[i]-fa;v=b[i]-fb;w=c[i]-fc
        u=u*u*u*(u*(u*6-15)+10);v=v*v*v*(v*(v*6-15)+10);w=w*w*w*(w*(w*6-15)+10); s=0.
        for x in range(2):
            for y in range(2):
                for z in range(2):
                    q=g[(ia+x)&m,(ib+y)&m,(ic+z)&m]; s+=(u if x else 1-u)*(v if y else 1-v)*(w if z else 1-w)*(q[0]*(u0(a[i],fa)-x)+q[1]*(u0(b[i],fb)-y)+q[2]*(u0(c[i],fc)-z))
        o[i]=s
    return o
@nb.njit(fastmath=True,inline='always')
def u0(a,f): return a-f
def noise(a,b,c,seed):
    g=np.random.default_rng(seed).normal(size=(64,64,64,3)).astype('f4'); g/=np.linalg.norm(g,axis=3,keepdims=True); f=lambda q:np.asarray(q,'f4'); return _n(g,f(a),f(b),f(c))
def rows(d,every): return _rows(np.asarray(d,'f4'),float(every))
def line(d,w,soft=.007): return 1-step(w/2-soft,w/2+soft,np.abs(d))
def mix(a,b,t): return a+(b-a)*t[:,None]
def font(name,style,size):
    f=subprocess.run(['fc-match','-f','%{file}|%{index}',f'{name}:style={style}'],capture_output=True,text=True).stdout.split('|'); F=ImageFont.truetype(f[0],size,index=int(f[1])&0xffff)
    try:F.set_variation_by_name(style)
    except Exception:pass
    return F
def text(t,size=260,track=.06,name='DejaVu Sans Condensed',style='Bold'):
    f=font(name,style,size); im=Image.new('L',(int(sum(f.getlength(c)+track*size for c in t)+size),int(size*1.5))); dr=ImageDraw.Draw(im); x=size*.3
    for c in t: dr.text((x,size*.1),c,fill=255,font=f); x+=f.getlength(c)+track*size
    b=im.getbbox(); return im.crop((b[0]-6,b[1]-6,b[2]+6,b[3]+6))
class Sheet:
    def __init__(s,d):
        s.d=d; m=np.load(f'{WORK}/{d}/map.npz'); L=np.load(f'{WORK}/{d}/layers.npz'); part=m['part']; s.names=[n.split('/')[-1] for n in m['names']]; s.paths=list(m['names'])
        far,(r,c)=nd.distance_transform_edt(part==0,return_indices=True); s.near=(r.astype('i2'),c.astype('i2')); use=far<9; s.use=use; s.r,s.c=r[use],c[use]
        s.pr,s.pc=np.nonzero(use); s.part=np.abs(part[s.r,s.c]).astype('i4'); p=m['pos'][s.r,s.c].copy(); n=m['nor'][s.r,s.c].astype('f4')
        for i,q in enumerate(s.names):
            k=re.search(r'tele(\d)_([LR])',s.paths[i])
            if k: o=np.array(STAGES[d][int(k[1])],'f4'); o[0]*=1 if k[2]=='R' else -1; p[s.part==i]+=o
        s.x,s.y,s.z=p.T; s.nx,s.ny,s.nz=n.T; both=nd.binary_dilation(m['cnt']>0,iterations=4)[s.r,s.c]; share=np.bincount(s.part,both,len(s.names))/np.maximum(np.bincount(s.part,minlength=len(s.names)),1); both|=share[s.part]>.4; flip=both&(s.x>0); s.x=np.where(flip,-s.x,s.x); s.nx=np.where(flip,-s.nx,s.nx);          # where both sides wear the same paint, the pattern must not tell them apart
        s.ax=np.abs(s.x); s.side=np.where(s.x<0,-1,1).astype('f4')
        G=lambda rx:np.array([bool(re.search(rx,k)) for k in s.names])[s.part]
        s.engine=G('nacelle|nozzle'); s.pylon=G('^pylon'); s.wing=G('^wing|^flap|aileron|spoiler')&~G('fairing'); s.move=G('flap_.._visible|aileron|spoiler|ruddervator'); s.tail=G('vtail|ruddervator'); s.strut=G('strut'); s.fair=G('fairing|sponson'); s.gear=G('gear_')&~G('geardoor')&(L['paint'][s.r,s.c]<.6)          # doors that are part of a leg are painted
        s.hull=~(s.engine|s.pylon|s.wing|s.tail|s.strut|s.fair|s.gear); s.stage=G('tele'); s.radome=G('radome'); s.tele1=G('tele1')
        g=lambda k:L[k][s.pr,s.pc].astype('f4'); f=lambda k:L[k][s.r,s.c].astype('f4'); s.paint=f('paint'); s.det=f('det'); s.bdf=g('bdf'); s.pala=g('pala'); s.bdfc=g('bdfc')/255; s.palac=g('palac')/255; s.base=f('base')/255; s.me=np.asarray(Image.open(f"{WORK}/{d}/{dict(centurion='centurion',praetor='mrb150')[d]}_m.png").getchannel(0),'f4')[s.r,s.c]/255
        s.k={'centurion':1.,'praetor':1.6}[d]
        if d=='praetor':          # the mod's own number on the fins, which reads mirrored on one side
            old=s.tail&~s.move&(np.abs(s.z+28.)<3.6)&(np.abs(s.y-3.9)<1.5); s.det=np.where(old,np.maximum(s.det,.97),s.det); s.paint=np.where(old,1,s.paint)
              # size of the aircraft's details
        s.span=np.where(s.tail,np.hypot(s.ax-1.5*s.k,s.y),s.ax)
        s.q=np.full(len(s.x),.5,'f4')          # place along the chord, 0 front, 1 back
        for sel in(s.wing&~s.move,s.tail&~s.move):
            for st in(True,False):
                w=np.where(sel&(s.stage==st))[0]
                if len(w)<100: continue
                b=(s.span[w]/.25).astype(int); hi=np.full(b.max()+1,-1e9);lo=np.full(b.max()+1,1e9); np.maximum.at(hi,b,s.z[w]);np.minimum.at(lo,b,s.z[w]); s.q[w]=(hi[b]-s.z[w])/np.maximum(hi[b]-lo[b],.3)
        s.t=np.arctan2(s.y,s.ax)          # around the hull
    def image(s,v,fill=0.):
        k=v.shape[1] if v.ndim>1 else 1; im=np.full((S,S,k),fill,'f4'); im[s.pr,s.pc]=v.reshape(-1,k); return im
def detail(s):
    k=s.k; H=np.zeros(len(s.x),'f4'); hull=s.hull|s.fair; dk=np.clip((.93-s.det)*5,0,1)*(s.paint>.6); H-=.004*dk
    riv=np.zeros_like(H); seam=np.zeros_like(H); arc=s.t*np.hypot(s.ax,s.y)          # metres around the hull
    pit=.14 if k>1 else .11; w=.024
    dot=lambda along: rows(along,pit)<.0125
    for z0,every,str_ in((.35,1.55*k,1.),(1.1,1.55*k,.55)):
        dz=rows(s.z-z0,every); near=np.abs(dz-.05)
        riv=np.maximum(riv,str_*line(near,w)*dot(arc)*hull)
        if str_==1: seam=np.maximum(seam,line(dz,.012)*hull)
    bay=np.floor((s.z-.35)/(1.55*k)+.5)*3+np.floor((s.t+.12)/(np.pi/9))*7+s.side*101; pick=np.random.default_rng(21).random(997)[bay.astype(int)%997]<.55
    st=rows(s.t+.12,np.pi/9)*np.hypot(s.ax,s.y); seam=np.maximum(seam,.8*line(st,.02)*hull*pick*(np.abs(s.t)<1.45)); riv=np.maximum(riv,line(np.abs(st)-.05,w)*dot(s.z)*hull*pick*(np.abs(s.t)<1.45))
    air=(s.wing|s.tail)&~s.move; rib=rows(s.span+.3,1.45*k)
    seam=np.maximum(seam,line(rib,.012)*air); riv=np.maximum(riv,line(np.abs(rib)-.05,w)*dot(s.z)*air)
    rib2=rows(s.span+.3+.72*k,1.45*k); riv=np.maximum(riv,.5*line(rib2,w)*dot(s.z)*air)
    lo=step(.02,.05,s.q)
    ch={'wing':5.5*k,'tail':3.6*k}
    for sel,c in((s.wing&~s.move,ch['wing']),(s.tail&~s.move,ch['tail'])):
        for f in(.14,.38,.64):
            dd=(s.q-f)*c; seam=np.maximum(seam,line(dd,.024)*sel); riv=np.maximum(riv,line(np.abs(dd)-.055,w)*dot(s.span)*sel)
    # hatches
    rng=np.random.default_rng(7); hat=np.zeros_like(H); zs=s.z[s.hull]; z0,z1=zs.min()+5*k,zs.max()-6*k
    for i in range(34):
        z=rng.uniform(z0,z1); t=rng.choice([-.75,-.42,-.1,.3,.7,.95]); sd=rng.choice([-1,1]); W,Hh=rng.choice([.45,.7,1.0])*k,rng.choice([.32,.5])*k; r=.07*k
        qx=np.abs(s.z-z)-W/2+r; qy=np.abs((s.t-t)*np.hypot(s.ax,s.y))-Hh/2+r; b=np.hypot(np.maximum(qx,0),np.maximum(qy,0))+np.minimum(np.maximum(qx,qy),0)-r
        m=s.hull&(s.side==sd); hat=np.maximum(hat,line(b,.02)*m); riv=np.maximum(riv,line(b+.055,w)*(dot(s.z)|dot(arc))*m)
        riv=np.where((b<-.075)&m,riv*.2,riv)
    cz=rows(s.span+.2,1.45*k/2); under=(s.wing&~s.move)&(s.ny<0)
    for f in(.26,.51): hat=np.maximum(hat,line(np.hypot(cz,(s.q-f)*5.5*k*.7)-.2*k,.016)*under)
    # leave the mod's glass frames, openings and non-paint alone
    ok=(s.paint>.6)*(1-np.clip(dk*1.5,0,1)); ok=np.where(s.radome,0,ok); seam=seam*ok; riv=riv*ok; hat=hat*ok
    pan_w=.004*noise(s.x/1.3/k,s.y/1.3/k,s.z/1.3/k,40)*(hull|air|s.engine)      # the slight oil-canning of thin skin
    H=H-.0032*seam-.0026*hat+.0011*riv+.5*pan_w
    return dict(H=H,seam=np.maximum(seam,.9*hat),riv=riv,dk=dk,arc=arc)
def panels(s):
    k=s.k; pz=np.floor((s.z-.35)/(1.55*k)+.5); pt=np.floor((s.t+.12)/(np.pi/9)+.5); pr=np.floor((s.span+.3)/(1.45*k)+.5); pq=np.digitize(s.q,[.14,.38,.64])
    a=(s.wing|s.tail); i=np.where(a,pr*11+pq*3+(s.ny>0)*5+s.side*2,pz*17+pt+s.side*3).astype(int)
    r=np.random.default_rng(3).normal(size=8191).astype('f4'); return np.clip(r[i%8191],-1.7,1.7)
def camo(s,scale,seed,warp=.2):
    f={'centurion':1.,'praetor':1.5}[s.d]*scale; X=s.ax; Z=s.z
    if s.d=='centurion': X=s.x+0.
    else:          # both wings and tails share one half of the sheet, so only the hull can differ from side to side
        Z=s.z+np.where(s.hull&(s.x>0),9*step(2.5,.2,s.y)*np.where(s.z<6,1,1),0)
        Z=np.where(s.hull&(s.x>0)&(s.z>12),s.z+9*step(12,16,s.z),Z)
    a=noise(X/f,s.y/f,Z/(f*1.25),seed)+warp*noise(X/f*2.3,s.y/f*2.3,Z/f*2.3,seed+1); return a+.02*noise(X/.5,s.y/.5,Z/.5,seed+2)
def edge(v,soft=.02): return step(-soft,soft,v)
def dress(s,D,col,dirt,grime,tint=.03):
    k=s.k; T=panels(s); hull=s.hull|s.fair; air=(s.wing|s.tail)
    n1=noise(s.x/1.1/k,s.y/1.1/k,s.z/2.2/k,11); n2=noise(s.x/.22,s.y/.22,s.z/.3,12); col=col*(1+tint*T*(s.hull|air|s.fair)+.10*dirt*n1+.07*dirt*n2)[:,None]
    fade=step(.2,.95,s.ny)*(hull|air); col=mix(col,np.array([.62,.62,.6],'f4'),.055*fade)          # sun-bleached on top
    g=rgb(grime); col=col*(np.clip(s.det,.12,1.12)*(s.paint>.5)+(s.paint<=.5))[:,None]; col=mix(col,g,np.clip(D['seam']*(.34+.16*dirt),0,.9)); col=mix(col,g,D['riv']*(.10+.13*dirt))
    # dirt drags backwards from seams and rivets, and gathers low on the hull
    run=step(.12,.5,noise(D['arc']*4/k,s.side*3,s.z/3.2/k,13)); col=mix(col,g,np.clip(dirt*.30*run*step(.6,-.9,s.t)*hull,0,1))
    back=step(.05,.45,noise(s.span*5/k,s.side*3+(s.ny>0)*7,s.q*1.1,14)); col=mix(col,g,dirt*.26*back*step(.1,.9,s.q)*air)
    col=mix(col,g,.32*dirt*step(-.7,-1.35,s.t)*s.hull)
    # soot behind each engine
    E={'centurion':[(7.2,-.6)],'praetor':[(10.6,.6),(16.6,.5),(22.6,.4)]}[s.d]
    for ex,ey in E: col=mix(col,g,.42*dirt*np.exp(-((s.ax-ex)/(1.0*k))**2)*((s.wing|s.pylon)&(s.ny<0)&(s.q>.5)))
    ze={'centurion':-.4,'praetor':5}[s.d]; col=mix(col,g,.45*s.engine*step(.35,1.,step(3*k,-1.*k,s.z-ze))*(.5+.5*dirt))
    # paint worn through on front edges
    nose=(air&(s.q<.03)); chip=step(.18,.34,noise(s.x/.16,s.y/.16,s.z/.16,15)+.25*n1); col=mix(col,np.array([.56,.57,.58],'f4'),.2*chip*nose*dirt)
    return np.clip(col,0,1),n1,n2,T
def stamp(s,col,m,u,v,img,width,color,alpha=1.):
    a=np.asarray(img,'f4')/255; h,w=a.shape; k=w/width; i=np.where(m&(np.abs(u)<width/2)&(np.abs(v)<h/k/2))[0]
    a=nd.gaussian_filter(a,k*.006); q=nd.map_coordinates(a,[h/2-v[i]*k-.5,w/2+u[i]*k-.5],order=1)[:,None]*alpha; col[i]=col[i]*(1-q)+color*q
def words(s,col,t,z,h,height,color,m=None,alpha=1.):
    im=text(t); W=height*im.width/im.height; m=(s.hull if m is None else m)&(s.nx*s.side>-.1); stamp(s,col,m,(s.z-z)*s.side,s.arcs-h,im,W,color,alpha)
SCHEMES={
 'gray':dict(liv='bdf_matte_gray',emblem='bdf',dirt=.75,grime='2e2f31',ink='3b3f44',low=.55),
 'green':dict(liv='bdf_forest_green',emblem='bdf',dirt=.85,grime='23231f',ink='1f221e',low=.6),
 'black':dict(liv='pala_matte_black',emblem='pala',dirt=.55,grime='0e0f10',ink='7d2a26',low=.85),
 'navy':dict(liv='bdf_matte_gray',emblem='bdf',dirt=.7,grime='22272c',ink='27323d',low=.6),
 'arctic':dict(liv='pala_matte_black',emblem='pala',dirt=.6,grime='4a4e52',ink='46515c',low=.9),
 'desert':dict(liv='pala_desert_camo',emblem='pala',dirt=1.,grime='4a3a2b',ink='4a3527',low=.9)}
def scheme(s,name):
    n=len(s.x); C=lambda h: np.broadcast_to(rgb(h),(n,3)).copy(); under=step(.1,-.28,s.ny+.09*noise(s.x/2/s.k,s.y/2/s.k,s.z/2/s.k,31))
    if name=='gray':
        col=C('50565d'); col=mix(col,rgb('6b7279'),edge(camo(s,10,51)-.05,.012)); col=mix(col,rgb('3f454b'),edge(camo(s,9,61)-.15,.012))
        wave=s.y+.42*s.k*np.sin(s.z/(3.1*s.k)+1)+.2*s.k*np.sin(s.z/(1.3*s.k)); lowp=np.where(s.hull|s.fair,step(-.35*s.k,-.75*s.k,wave),under); col=mix(col,rgb('81878d'),lowp)
        rd='43474c'
    if name=='green':
        col=C('3d4a34'); col=mix(col,rgb('535d3e'),edge(camo(s,9.5,71)-.06,.011)); col=mix(col,rgb('34383a'),edge(camo(s,8.5,81 if s.d=='centurion' else 85)-.14,.011)); rd='30342f'
    if name=='black':
        col=C('2b2d31'); f=5.5*s.k; X=s.ax if s.d=='praetor' else s.x          # hard-edged dark splinters
        a=np.maximum(np.abs(((X*.8+s.z*.6+s.y*.5)/f)%2-1),np.abs(((X*-.5+s.z*.85+s.y*.4)/(f*1.3))%2-1)); col=mix(col,rgb('36393e'),edge(a-.72,.006)); col=mix(col,rgb('222427'),edge(.34-a,.006)); rd='1f2124'
    if name=='navy':          # two sea blues over a pale belly
        col=C('3f5568'); col=mix(col,rgb('2f4152'),edge(camo(s,9.5,111)-.05,.012)); col=mix(col,rgb('5d7384'),edge(camo(s,8.5,121)-.17,.012))
        wave=s.y+.38*s.k*np.sin(s.z/(2.9*s.k)+.5)+.2*s.k*np.sin(s.z/(1.2*s.k)); lowp=np.where(s.hull|s.fair,step(-.62*s.k,-.72*s.k,wave),under); col=mix(col,rgb('8e9aa2'),lowp); rd='2a333c'
    if name=='arctic':          # hard-edged splinters of white, ice grey and slate
        col=C('c3c8ca'); f=6.2*s.k; X=s.ax if s.d=='praetor' else s.x
        t=lambda a,b,c,w,o: np.abs(((X*a+s.z*b+s.y*c)/(f*w)+o)%2-1)
        col=mix(col,rgb('8b98a3'),edge(np.maximum(t(.8,.6,.5,1.,.3),t(-.5,.85,.4,1.3,0))-.74,.006)); col=mix(col,rgb('56636f'),edge(np.minimum(t(.7,-.7,.6,1.15,.6),t(-.35,.9,-.5,.9,.2))-.52,.006)); rd='4b545c'
    if name=='desert':
        col=C('b69a6d'); col=mix(col,rgb('95714a'),edge(camo(s,10,91)-.07,.014)); col=mix(col,rgb('665038'),edge(camo(s,8.5,101)-.18,.014))
        wave=s.y+.5*s.k*np.sin(s.z/(2.7*s.k)+2)+.2*s.k*np.sin(s.z/(1.1*s.k)); lowp=np.where(s.hull|s.fair,step(-.8*s.k,-.88*s.k,wave),under); col=mix(col,rgb('a9a79c'),lowp); rd='7a6a52'
    zn=s.z.max(); r=s.radome&(s.z>zn-{'centurion':3.1,'praetor':4.6}[s.d]); col=mix(col,rgb(rd),s.radome*step(-.03,.03,s.z-zn+{'centurion':3.1,'praetor':4.6}[s.d]))
    return col
def marks(s,col,name,cfg):
    k=s.k; ink=rgb(cfg['ink']); s.arcs=s.y; nation='BOSCALI AIR FORCE' if cfg['emblem']=='bdf' else 'PALA STRATEGIC AVIATION'
    if s.d=='centurion': words(s,col,nation,8.6,.55,.5,ink,alpha=.85); words(s,col,'CENTURION',11.9,-.6,.26,ink,alpha=.0)
    else: words(s,col,nation,18.6 if name in('navy','arctic') else 20.5,.75,.85,ink,alpha=.85); words(s,col,'PRAETOR',25.,-1.2,.4,ink,alpha=.0)
    # a dark band across the fins and the wing tips
    band=line(s.y-({'centurion':2.95,'praetor':5.75}[s.d]),.34*k,.01)*s.tail; col=mix(col,ink,band*.9)
    thin=line(s.y-({'centurion':2.62,'praetor':5.25}[s.d]),.07*k,.01)*s.tail; col=mix(col,ink,thin*.9)
    if s.d=='praetor':          # both fins share one spot, so the number reads the same mirrored
        im=text('I88I',track=.12); m=s.tail&~s.move;          # plain strokes for the ones
        stamp(s,col,m,(s.z+27.6)*1.,(s.y-4.1),im,1.9,ink,.9)
    return col
def patches(d,im,vals):
    import json; x,y,c=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'swatch.json')))[d]
    for i,v in enumerate(vals): im[y+i//4*c:y+i//4*c+c,x+i%4*c:x+i%4*c+c]=v
    im[y-6:y,x:x+4*c]=im[y,x:x+4*c]; im[y+2*c:y+2*c+6,x:x+4*c]=im[y+2*c-1,x:x+4*c]
def main(d,todo):
    s=Sheet(d); D=detail(s); new=f'{WORK}/{d}/new/'; import os; os.makedirs(new,exist_ok=True); notp=1-np.clip(s.paint*1.25,0,1); ring=np.zeros(len(s.x),'f4')
    if 'maps' in todo:
        h=s.image(D['H'])[...,0]; h=nd.gaussian_filter(h,.55); mpp=.0175; gx=np.zeros_like(h);gy=np.zeros_like(h); gx[:,1:-1]=(h[:,2:]-h[:,:-2])/2/mpp; gy[1:-1]=(h[2:]-h[:-2])/2/mpp; u=nd.binary_erosion(s.use,iterations=2); gx*=u;gy*=u
        p={'centurion':'centurion','praetor':'mrb150'}[d]; o=np.asarray(Image.open(f'{WORK}/{d}/{p}_n.png'),'f4'); ox=o[...,3]/127.5-1; oy=o[...,1]/127.5-1
        nx,ny=-gx*1.0+ox,gy*1.0+oy; nz=1/np.sqrt(1+nx**2+ny**2); Image.fromarray((np.stack([nx*nz,ny*nz,nz],2)*127.5+127.5).round().astype('u1')).save(new+'n.png',compress_level=1)
        o=np.asarray(Image.open(f'{WORK}/{d}/{p}_m.png'),'f4')/255; me,sm=o[...,0][s.pr,s.pc],o[...,3][s.pr,s.pc]; n1=noise(s.x/1.1,s.y/1.1,s.z/2.2,11); n2=noise(s.x/.3,s.y/.3,s.z/.5,17); T=panels(s)
        g=.34+.055*T*(s.hull|s.wing|s.tail)+.10*n1+.08*n2-.16*D['seam']-.12*D['dk']+.06*D['riv']-.1*step(-.6,-1.2,s.t)*s.hull; pt=np.clip(s.paint,0,1); g=np.clip(g,.12,.6)*pt+sm*(1-pt)
        mm=np.concatenate([np.repeat(s.image(me),3,2),s.image(g,.3)],2); patches(d,mm,[(0,0,0,.2),(.75,)*3+(.62,),(0,0,0,.3),(.0,0,0,.93),(0,0,0,.35),(.55,.55,.55,.93),(0,0,0,.4),(0,0,0,.34)])
        Image.fromarray((mm*255).round().clip(0,255).astype('u1')).save(new+'m.png',compress_level=1)
    for name in todo:
        if name=='maps': continue
        cfg=SCHEMES[name]; col=scheme(s,name); col=marks(s,col,name,cfg)
        a=s.bdf if cfg['emblem']=='bdf' else s.pala; c=s.bdfc if cfg['emblem']=='bdf' else s.palac; low=cfg['low']; g=c.mean(1,keepdims=True); c2=c*low+(g*.9+.03)*(1-low); col=col*(1-a[:,None])+c2*a[:,None]
        col,*_=dress(s,D,col,cfg['dirt'],cfg['grime'])
        pt=np.clip((s.paint-.15)/.7,0,1)*(~s.gear); base=s.base.copy(); white=(base.min(1)>.5)&(s.paint<.9)&(s.me<.25); base[white]=base[white]*np.array([.75,.86,.66]) # formation lights: pale green instead of white
        col=col*pt[:,None]+base*(1-pt[:,None]); im=s.image(col); mid=np.median(col[::997],0); im[~s.use]=mid; patches(d,im,[rgb('1b1c1d'),rgb('9a9c9e'),rgb('26282a'),rgb('0c1114'),rgb('8a2c25'),rgb('6b4a2a'),rgb('b9bbb8'),mid*.86]); Image.fromarray((im*255).round().clip(0,255).astype('u1')).save(new+name+'.png',compress_level=1); print(d,name,flush=True)
if __name__=='__main__': main(sys.argv[1],sys.argv[2:])
