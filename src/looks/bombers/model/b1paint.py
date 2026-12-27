"""Paints the B-1B: python b1paint.py <maps|dyess|dark|euro|white>...
The mod's sheets are 1024 pixels; these are 4096, so its lines are redrawn sharp and the finer detail is painted in metres."""
import os
WORK=os.environ['LOOKS_WORK']
import sys,os,re,pickle,numpy as np,numba as nb
from PIL import Image
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from paint import S,step,rgb,noise,rows,line,mix,text,edge,stamp
P=WORK+'/b1b/'; Q=S//1024
LIV={'dyess':'01_Dyess_GunshipGray','dark':'02_Dark_StrategicCamo','euro':'03_SAC_EuroOne_Woodland','white':'04_Prototype_AntiFlashWhite'}
# the mod's own marks, on its 1024 sheet: x0 y0 x1 y1, to be drawn again
OLD=[(411,604,437,640),(438,618,454,655),(368,536,384,634),(349,655,375,692),(332,641,349,678),(404,662,418,762),(175,345,193,377),(720,701,737,731),(823,701,840,731),(42,765,51,789),(196,765,205,789),(208,716,231,727)]
def big(a,sharp=True,least=10):
    """a sheet four times larger, with the edges between its tones drawn sharp"""
    a=np.asarray(a,'f4'); ch=[a] if a.ndim==2 else [a[...,i] for i in range(a.shape[2])]; out=[]
    for c in ch:
        b=np.asarray(Image.fromarray(c).resize((S,S),Image.BICUBIC))
        if sharp:
            lo=nd.uniform_filter(nd.minimum_filter(b,5),3); hi=nd.uniform_filter(nd.maximum_filter(b,5),3); w=np.maximum(hi-lo,1e-3); t=np.clip((b-lo)/w,0,1); t=t*t*(3-2*t); t=t*t*(3-2*t); k=np.clip((w-least)/25,0,1); b=b*(1-k)+(lo+t*w)*k
        out.append(b.astype('f4'))
    return out[0] if a.ndim==2 else np.stack(out,2)
@nb.njit(parallel=True,cache=True)
def _along(a,tx,ty,k,n):
    h,w=a.shape; o=np.empty_like(a)
    for r in nb.prange(h):
        for c in range(w):
            if k[r,c]<.05: o[r,c]=a[r,c]; continue
            v=a[r,c]; m=1.
            for sg in(-1.,1.):
                y=float(r);x=float(c);dy=ty[r,c]*sg;dx=tx[r,c]*sg
                for i in range(n):
                    y+=dy;x+=dx; j=int(y+.5);q=int(x+.5)
                    if j<0 or q<0 or j>=h or q>=w: break
                    v+=a[j,q];m+=1; ny=ty[j,q];nx=tx[j,q]; f=1. if ny*dy+nx*dx>=0 else -1.; dy=ny*f;dx=nx*f
            o[r,c]=a[r,c]*(1-k[r,c])+v/m*k[r,c]
    return o
def drawn(a):
    """enlarges the mod's line drawing: each line is smoothed along its own direction, so that steps and dashes close up"""
    b=np.asarray(Image.fromarray(a.astype('f4')).resize((S,S),Image.BICUBIC)); g=nd.gaussian_filter(b,1.6); gy,gx=np.gradient(g); f=lambda v:nd.gaussian_filter(v,5.); xx,yy,xy=f(gx*gx),f(gy*gy),f(gx*gy)
    t=.5*np.arctan2(2*xy,xx-yy)+np.pi/2; k=np.sqrt((xx-yy)**2+4*xy**2)/(xx+yy+2e-5); k=np.clip((k-.25)/.4,0,1).astype('f4'); return _along(g,np.cos(t).astype('f4'),np.sin(t).astype('f4'),k,14)
def layers():
    R={k:np.asarray(Image.open(P+v+'.png').convert('RGB'),'f4') for k,v in LIV.items()}; W=R['white']
    paint=np.clip(np.abs(W-R['dyess']).max(2)/np.maximum(W.max(2),30)/.33,0,1); red=(W[...,0]-W[...,1:].max(2)>45); chroma=W.max(2)-W.min(2); blue=(chroma>28)
    decal=nd.binary_dilation(red|blue)&(nd.uniform_filter(paint,9)>.5); paint=np.maximum(paint,nd.binary_closing(decal,iterations=2)); decal=decal&(chroma>24); paint=nd.median_filter(paint,3); lines=(R['dyess'].min(2)>150)&(R['dyess'].max(2)-R['dyess'].min(2)<30); near=np.zeros_like(lines); near[530:700,40:190]=True; paint[lines&near]=0          # the refuelling marks on the nose
    lum=W.mean(2); med=np.median(lum[(paint>.9)&~decal]); det=lum/med
    for x0,y0,x1,y1 in OLD: det[y0:y1,x0:x1]=1; decal[y0:y1,x0:x1]=False; paint[y0:y1,x0:x1]=1
    det[decal]=1; fine=drawn(det); fine=1+(fine-1)*np.clip((np.abs(fine-1)-.03)/.07,0,1); solid=big(nd.median_filter(det,3)*180,least=30)/180; fine=np.where(paint.repeat(Q,0).repeat(Q,1)>.6,fine,solid)
    gy=R['dyess']; all4=decal&nd.binary_dilation((gy.max(2)-gy.min(2))>24,iterations=3)          # the red panels under the tail and belly are the white prototype's alone
    np.savez(P+'layers.npz',decal4=(big(all4*255.)/255).astype('f2'),paint=np.clip(big(paint*255)/255,0,1).astype('f2'),det=fine.astype('f2'),decal=(big(decal*255.)/255).astype('f2'),decalc=big(W).clip(0,255).astype('u1'),base=big(R['dyess']).clip(0,255).astype('u1'))
def rims():
    """points along the outer edges of the windows"""
    out=[]
    for x in pickle.load(open(P+'geo.pkl','rb')):
        if x['mats'][0]!='glass' or not re.search('Glass_3P_Fixed|hatch_eject',x['path']): continue
        w=(x['v']@x['m'][:3,:3].T+x['m'][:3,3]).round(4); u,i=np.unique(w,axis=0,return_inverse=True); i=i.reshape(-1); e=np.concatenate([i[t][:,k] for t in x['tris'] for k in([0,1],[1,2],[2,0])]); e.sort(1); e,n=np.unique(e,axis=0,return_counts=True)
        for a,b in e[n==1]: k=max(2,int(np.linalg.norm(u[a]-u[b])/.005)); out.append(u[a]+(u[b]-u[a])*np.linspace(0,1,k)[:,None])
    r=np.concatenate(out); r[:,0]=-np.abs(r[:,0]); return np.concatenate([r,r*[-1,1,1]])
class Sheet:
    def __init__(s):
        m=np.load(P+'map.npz'); L=np.load(P+'layers.npz'); part=m['part']; s.names=[n.split('/')[-1] for n in m['names']]
        far,(r,c)=nd.distance_transform_edt(part==0,return_indices=True); s.use=far<9; s.r,s.c=r[s.use],c[s.use]; s.pr,s.pc=np.nonzero(s.use); s.part=np.abs(part[s.r,s.c]).astype('i4')
        p=m['pos'][s.r,s.c].copy(); n=m['nor'][s.r,s.c].astype('f4'); s.x,s.y,s.z=p.T; s.nx,s.ny,s.nz=n.T; s.shared=nd.binary_dilation(m['cnt']>0,iterations=4)[s.r,s.c]; sh=np.bincount(s.part,s.shared,len(s.names))/np.maximum(np.bincount(s.part,minlength=len(s.names)),1); s.shared|=sh[s.part]>.4
        f=s.shared&(s.x>0); s.x=np.where(f,-s.x,s.x); s.nx=np.where(f,-s.nx,s.nx); s.ax=np.abs(s.x); s.side=np.where(s.x<0,-1,1).astype('f4')
        G=lambda rx:np.array([bool(re.search(rx,k)) for k in s.names])[s.part]
        s.engine=G('^engines|^intake'); s.move=G('flap|slat|aileron|rudder_R'); s.fin=G('rudder'); s.glove=G('^wingroot|GloveSeal'); s.stab=G('elevator'); s.outer=G('^wing[12t]|slat|flap|aileron'); s.gear=G('Strut|Oleo|Axle|_Well|gearbay|Pilot|liner|Divider|BayFwd_spwc0[34]|nozzle')
        s.air=s.fin|s.glove|s.stab|s.outer; s.hull=~(s.engine|s.air|s.gear); s.radome=G('^nose$')
        g=lambda k:L[k][s.pr,s.pc].astype('f4'); s.paint=g('paint'); s.det=g('det'); s.decal=g('decal'); s.decal4=g('decal4'); s.decalc=g('decalc')/255; s.base=g('base')/255
        # the mod's frames around the cockpit's windows are a blur: plain paint, with a line of sealant along the glass
        box=(s.pr>618*Q)&(s.pr<708*Q)&(s.pc>64*Q)&(s.pc<184*Q)&G('^cockpit|hatch_eject'); s.det[box]=1; s.paint[box]=1; s.decal[box]=0; s.rim=np.zeros(len(s.x),'f4'); w=np.where(G('^cockpit|hatch_eject')&(s.z>13)&(s.y>.9))[0]; s.rim[w]=1-step(.026,.032,cKDTree(rims()).query(np.c_[s.x,s.y,s.z][w])[0])
        s.span=np.where(s.fin,s.y,s.ax); s.q=np.full(len(s.x),.5,'f4'); s.ch=np.ones(len(s.x),'f4')
        for sel in(s.fin&~s.move,s.glove,s.stab,s.outer):
            for up in(True,False):
                w=np.where(sel&((s.ny>0)==up))[0]
                if len(w)<100: continue
                b=(s.span[w]/.25).astype(int); b-=b.min(); hi=np.full(b.max()+1,-1e9);lo=np.full(b.max()+1,1e9); np.maximum.at(hi,b,s.z[w]);np.minimum.at(lo,b,s.z[w]); u=(s.span[w]-s.span[w].min())/.25; j=np.arange(len(hi))+.5; Hh=np.interp(u,j,hi);Ll=np.interp(u,j,lo); s.ch[w]=np.maximum(Hh-Ll,.3); s.q[w]=(Hh-s.z[w])/s.ch[w]
        cx=np.where(s.engine,3.75,0); cy=np.where(s.engine,-1.1,.7); a=np.where(s.engine,s.ax-cx,s.ax); b=s.y-cy; s.t=np.arctan2(b,a).astype('f4'); s.rad=np.hypot(a,b).astype('f4'); s.arc=s.t*s.rad
    def image(s,v,fill=0.):
        k=v.shape[1] if v.ndim>1 else 1; im=np.full((S,S,k),fill,'f4'); im[s.pr,s.pc]=v.reshape(-1,k); return im
def detail(s):
    H=np.zeros(len(s.x),'f4'); dk=np.clip((.9-s.det)*5,0,1)*(s.paint>.6); seam=H.copy(); riv=H.copy(); w=.02; pit=.085; dot=lambda a:rows(a,pit)<.0105; body=s.hull|s.engine
    for z0,ev,k in((.35,1.35,1.),(1.,1.35,.5)):
        d=rows(s.z-z0,ev); riv=np.maximum(riv,k*line(d-.04,w)*dot(s.arc)*body)
        if k==1: seam=np.maximum(seam,line(d,.011)*body)
    n=np.where(s.engine,8,9).astype('f4'); f=(s.t+.12)/(np.pi/n); st=(np.abs((f+.5)-np.floor(f+.5)-.5))*np.pi/n*s.rad
    bay=(np.floor((s.z-.35)/1.35+.5)*3+np.floor(f)*7+s.side*101+s.engine*31).astype(int); pick=np.random.default_rng(21).random(997)[bay%997]<.4; ok=pick*body*(np.abs(s.t)<1.45)
    seam=np.maximum(seam,.8*line(st,.017)*ok); riv=np.maximum(riv,line(st-.04,w)*dot(s.z)*ok)
    air=s.air&~s.move; rib=rows(s.span+.3,1.25); fine=~s.glove
    seam=np.maximum(seam,line(rib,.011)*air*np.where(s.glove,.8,1)); riv=np.maximum(riv,line(np.abs(rib)-.04,w)*dot(s.z)*air); riv=np.maximum(riv,.5*line(rows(s.span+.92,1.25),w)*dot(s.z)*air)
    for q in(.13,.36,.62): dd=(s.q-q)*s.ch; seam=np.maximum(seam,line(dd,.018)*air*(s.ch<16)); riv=np.maximum(riv,line(np.abs(dd)-.045,w)*dot(s.span)*air*(s.ch<16))
    mv=s.move; riv=np.maximum(riv,.8*line(rows(s.span,.62),w)*dot(s.z)*mv)
    rng=np.random.default_rng(7); hat=H.copy()
    for i in range(46):
        z=rng.uniform(-13,18); t=rng.choice([-.62,-.35,-.05,.3,.62,.9]); sd=rng.choice([-1,1]); W,h=rng.choice([.32,.5,.75]),rng.choice([.24,.38]); r=.05; qx=np.abs(s.z-z)-W/2+r; qy=np.abs((s.t-t)*s.rad)-h/2+r; b=np.hypot(np.maximum(qx,0),np.maximum(qy,0))+np.minimum(np.maximum(qx,qy),0)-r
        m=s.hull&(s.side==sd)&(s.rad<2.6); hat=np.maximum(hat,line(b,.017)*m); riv=np.where((b<-.06)&m,riv*.2,riv); riv=np.maximum(riv,line(b+.045,w)*(dot(s.z)|dot(s.arc))*m)
    cz=rows(s.span+.2,.62); un=s.outer&~s.move&(s.ny<0)
    for q in(.25,.49): hat=np.maximum(hat,line(np.hypot(cz,(s.q-q)*s.ch)-.15,.014)*un)
    # the scuffed fans beside the wing roots, dark strips, openings and marks stay as they are
    ok=(s.paint>.6)*(1-np.clip(dk*1.5,0,1))*(1-np.clip(s.decal,0,1))*~s.gear; ok=np.where(s.radome,0,ok); ok=ok*(1-s.rim); seam,riv,hat=seam*ok,riv*ok,hat*ok
    H=-.0035*dk-.003*seam-.0024*hat+.001*riv+.0019*noise(s.x/1.1,s.y/1.1,s.z/1.1,40)*(body|air); return dict(H=H,seam=np.maximum(seam,.9*hat),riv=riv,dk=dk)
def panels(s):
    a=s.air; i=np.where(a,np.floor((s.span+.3)/1.25+.5)*11+np.digitize(s.q,[.13,.36,.62])*3+(s.ny>0)*5+s.side*2,np.floor((s.z-.35)/1.35+.5)*17+np.floor((s.t+.12)/(np.pi/9))+s.side*3).astype(int); r=np.random.default_rng(3).normal(size=8191).astype('f4'); return np.clip(r[i%8191],-1.7,1.7)
SCHEMES={'dyess':dict(dirt=.75,grime='26282b',ink='25282c',band='b8902c',low=.8),'dark':dict(dirt=.8,grime='1f2020',ink='17191b',band='7d7f80',low=.45),'euro':dict(dirt=.9,grime='20221c',ink='181b17',band='1d2023',low=.5),'white':dict(dirt=.5,grime='55585a',ink='2a2e33',band='28508c',low=1.)}
def camo(s,f,seed):
    # the wings share a sheet, the hull does not
    a=noise(s.x/f,s.y/f,s.z/(f*1.25),seed)+.2*noise(s.x/f*2.3,s.y/f*2.3,s.z/f*2.3,seed+1); return a+.012*noise(s.x/.4,s.y/.4,s.z/.4,seed+2)
def scheme(s,name):
    C=lambda h:np.broadcast_to(rgb(h),(len(s.x),3)).copy()
    if name=='dyess': col=C('565b62'); col=mix(col,rgb('5f656c'),.7*edge(camo(s,3.1,51)-.22,.05)); col=mix(col,rgb('4d5258'),.8*edge(camo(s,2.6,55)-.26,.05)); rd='474b51'
    if name=='dark': col=C('454b54'); col=mix(col,rgb('4b493f'),edge(camo(s,7.5,61)-.03,.05)); col=mix(col,rgb('33373b'),edge(camo(s,6.5,68)-.15,.05)); rd='2f3336'
    if name=='euro': col=C('4f5d3a'); col=mix(col,rgb('2f3d2c'),edge(camo(s,7.5,71)-.02,.012)); col=mix(col,rgb('3a3e42'),edge(camo(s,6.8,83)-.05,.012)); rd='33373a'
    if name=='white':
        col=C('d3d4cf'); low=s.y+.0*s.z; rd='3b3f44'; panel=s.hull&(s.ny>.75)&(s.z<20.9)&(s.z>17.9)&(s.ax<.62); col=mix(col,rgb('34383c'),panel*1.)          # dull black ahead of the windscreen
    return mix(col,rgb(rd),s.radome*1.)
def star():
    """the national star with bars, in line only, as on aircraft that keep a low profile"""
    from PIL import ImageDraw; import math
    k=256; im=Image.new('L',(k*4+40,k*2+40)); d=ImageDraw.Draw(im); cx,cy=im.width//2,im.height//2; w=26; d.rectangle((cx-2*k+8,cy-k//4-w//2,cx+2*k-8,cy+k//4+w//2),outline=255,width=w); d.ellipse((cx-k,cy-k,cx+k,cy+k),fill=255); d.ellipse((cx-k+w,cy-k+w,cx+k-w,cy+k-w),fill=0)
    d.polygon([(cx+(k-w-4)*r*math.sin(i*math.pi/5),cy-(k-w-4)*r*math.cos(i*math.pi/5)) for i in range(10) for r in [1 if i%2==0 else .382]],fill=255); return im
def marks(s,col,c):
    ink=rgb(c['ink']); fin=s.fin; q=np.abs(s.nx)>.5
    if True:
        band=((s.y>5.93)&(s.y<6.27)&fin); col=mix(col,rgb(c['band']),step(5.925,5.935,s.y)*step(6.275,6.265,s.y)*fin*.95); L=fin&q&~s.move
        stamp(s,col,L,(s.z+17.0)*s.side,s.y-4.46,text('DY',track=.04),1.05,ink,.93); stamp(s,col,L,(s.z+16.12)*s.side,s.y-3.72,text('108',track=.05),.72,ink,.93); stamp(s,col,L,(s.z+16.12+.56*s.side)*s.side,s.y-3.83,text('AF'),.23,ink,.93); stamp(s,col,L,(s.z+16.12+.56*s.side)*s.side,s.y-3.61,text('86'),.23,ink,.93)
    st=star(); n=s.hull&(s.ny>.2); stamp(s,col,n,(s.z+10.35)*s.side,(s.y-.84)*1.35,st,1.34,ink,.85); stamp(s,col,s.outer&(s.ny>0),(s.x+15.17),(s.z+2.8),st,1.36,ink,.85)
    arrow=text('RESCUE'); a=s.hull&q; red=rgb('9c2f28') 
    u=s.z-13.14; v=s.y-.72; body=step(.075,.069,np.abs(v))*step(.38,.374,np.abs(u-.09)); head=step(0,.006,.15-np.abs(v)-(-u-.29+.0)*0-np.maximum(0,(u-.42)*.9))*(u>.42)*(u<.585); m=np.clip(body+head,0,1)*a; col=mix(col,red,m*.9)
    stamp(s,col,a&(np.abs(u-.07)<.33),(u-.07)*s.side,v,arrow,.5,rgb('d9d6cd'),.85)
    return col
def main(todo):
    if 'layers' in todo or not os.path.exists(P+'layers.npz'): layers()
    s=Sheet(); D=detail(s); T=panels(s); os.makedirs(P+'new',exist_ok=True); body=s.hull|s.engine; n1=noise(s.x/.9,s.y/.9,s.z/1.8,11); n2=noise(s.x/.18,s.y/.18,s.z/.25,12); save=lambda im,n:Image.fromarray((im*255).round().clip(0,255).astype('u1')).save(P+f'new/{n}.png',compress_level=1)
    if 'maps' in todo:
        h=nd.gaussian_filter(s.image(D['H'])[...,0],.55); mpp=.0125; gx=np.zeros_like(h);gy=np.zeros_like(h); gx[:,1:-1]=(h[:,2:]-h[:,:-2])/2/mpp; gy[1:-1]=(h[2:]-h[:-2])/2/mpp; u=nd.binary_erosion(s.use,iterations=2); gx*=u;gy*=u
        o=big(np.asarray(Image.open(P+'p_b01b_nor.png').convert('RGB')),False)/127.5-1; nx,ny=o[...,0]-gx,o[...,1]+gy; nz=1/np.sqrt(1+nx**2+ny**2); save(np.stack([nx*nz,ny*nz,nz],2)*.5+.5,'n')
        o=big(np.asarray(Image.open(P+'p_b01b_met.png').convert('RGBA')),False)/255; me,sm=o[...,0][s.pr,s.pc],o[...,3][s.pr,s.pc]
        g=.34+.05*T*(body|s.air)+.09*n1+.07*n2-.15*D['seam']-.12*D['dk']+.06*D['riv']; pt=np.clip(s.paint,0,1); g=np.clip(g,.12,.58)*pt+sm*(1-pt); save(np.concatenate([np.repeat(s.image(me),3,2),s.image(g,.3)],2),'m')
    for name in todo:
        if name not in SCHEMES: continue
        c=SCHEMES[name]; g=rgb(c['grime']); dirt=c['dirt']; col=marks(s,scheme(s,name),c); a=np.clip((s.decal if name=='white' else s.decal4)*1.3-.15,0,1)[:,None]; dc=s.decalc; gr=dc.mean(1,keepdims=True); col=col*(1-a)+(dc*c['low']+(gr*.8)*(1-c['low']))*a
        col=col*(1+.028*T*(body|s.air)+.09*dirt*n1+.06*dirt*n2)[:,None]; col=mix(col,np.array([.62,.62,.6],'f4'),.05*step(.2,.95,s.ny)*(body|s.air)); col=col*(np.clip(s.det,.12,1.015)*(s.paint>.5)+(s.paint<=.5))[:,None]
        col=mix(col,g,np.clip(D['seam']*(.27+.16*dirt),0,.9)); col=mix(col,g,D['riv']*(.10+.12*dirt))
        run=step(.12,.5,noise(s.arc*4.5,s.side*3,s.z/2.6,13)); col=mix(col,g,dirt*.26*run*step(.5,-.8,s.t)*body); back=step(.05,.45,noise(s.span*5.5,s.side*3+(s.ny>0)*7,s.q*1.1,14)); col=mix(col,g,dirt*.25*back*step(.1,.9,s.q)*s.air); col=mix(col,g,.28*dirt*step(-.75,-1.3,s.t)*body)
        col=mix(col,g,.5*s.engine*step(-7.5,-10.2,s.z)*(.5+.5*dirt)); chip=step(.18,.34,noise(s.x/.13,s.y/.13,s.z/.13,15)+.25*n1); col=mix(col,np.array([.56,.57,.58],'f4'),.2*chip*(s.air&(s.q<.02))*dirt)
        col=mix(col,np.array([.07,.075,.08],'f4'),.85*s.rim)          # sealant around the windows
        pt=np.clip((s.paint-.15)/.7,0,1)[:,None]; col=np.clip(col,0,1)*pt+s.base*(1-pt); im=s.image(col); im[~s.use]=np.median(col[::997],0); save(im,name); print(name,flush=True)
if __name__=='__main__': main(sys.argv[1:])
