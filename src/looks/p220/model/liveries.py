"""The four liveries, and the relief and gloss under them.

    python liveries.py prep                       measures the aircraft once
    python liveries.py maps,plink,civil,pala,royal   paints; also one by one, side by side
"""
from paint import *
import wheels
def patch(im,v):
    a=v.shape[0]//2; r,c=round(wheels.HUB[1]*S),round(wheels.HUB[0]*S); im[r-a-8:r+a+8,c-a-8:c+a+8]=np.pad(v,((8,8),(8,8)),'edge')[...,None] if im.ndim==3 else np.pad(v,((8,8),(8,8)),'edge')
def curve(z,pts):
    from scipy.interpolate import PchipInterpolator
    p=np.array(sorted(pts),'f8'); return PchipInterpolator(p[:,0],p[:,1],extrapolate=True)(z).astype('f4')
W=.012
def fincrest(s,col,color,zc,yc,w,alpha=1.): stamp(col,s,s.fin&(np.abs(s.nx)>.3),along(s,zc),s.y-yc,crest(),w,rgb(color),alpha)
def fintext(s,col,t,color,zc,yc,h,alpha=1.,**k):
    im=text(t,**k); stamp(col,s,s.fin&(np.abs(s.nx)>.3),along(s,zc),s.y-yc,im,h*im.width/im.height,rgb(color),alpha)
def base(s,c): return np.repeat(rgb(c)[None],len(s.x),0).astype('f4')

def demonstrator(s,D):
    """P-LINK's own aircraft: pearl over deep navy, with a primrose yellow line that climbs onto the fin"""
    navy,yellow,pearl=rgb('16263f'),rgb('f2c230'),rgb('e9ebec')
    col=base(s,'e9ebec'); body=s.hull|s.fin
    # one curve from the chin to the top of the fin; on the fin it leans with the leading edge
    c=curve(s.z,[(20,-.9),(16,-.72),(10,-.55),(4,-.32),(-2,.0),(-6,.42),(-9,1.05),(-11.5,2.0),(-13.5,3.4),(-15.5,5.2),(-18,8.)])
    h=np.where(s.y>1.2,np.where(s.hull,np.minimum(s.arc,9),s.y),s.arc); d=h-c
    col=mix(col,yellow,(step(-W,W,d)*(1-step(.17-W,.17+W,d)))*body)
    col=mix(col,yellow,(step(.27-W,.27+W,d)*(1-step(.315-W,.315+W,d)))*body)
    col=mix(col,navy,(1-step(-W,W,d))*body)
    e=s.engine; col=np.where(e[:,None],navy,col); col=mix(col,yellow,line(s.z-3.88,.07)*e)
    col=mix(col,navy,s.tip*step(.32-W,.32+W,s.y)); col=mix(col,yellow,s.tip*line(s.y-.27,.09))
    label(col,s,'PRIMROSE',11.0,1.36,.62,'16263f',style='SemiBold',track=.10)
    label(col,s,'P220 DEMONSTRATOR',-6.9,1.52,.17,'16263f',style='Medium',track=.08)
    label(col,s,'PL-0001',16.55,-.30,.13,'16263f',style='SemiBold',track=.04)
    fintext(s,col,'P220','f4f5f5',-15.15,3.05,.62,style='SemiBold',track=.02)
    col=np.where(s.radome[:,None],pearl,col)
    col=marks(s,D,col,'3a4657','','8b939c','c8402f'); return dress(s,D,col,.35,.012)

def civil(s,D):
    """Primeva Link Service: white aircraft, teal tail sweeping down the rear fuselage in three bands"""
    a,b,c3,white=rgb('0c5a63'),rgb('2f8f93'),rgb('9fcfcb'),rgb('eff0ee')
    col=base(s,'eff0ee'); body=s.hull|s.fin
    v=s.z+.62*(np.where(s.fin,s.y,s.arc)-0.)      # slanted with the fin
    v=v+.10*np.clip(s.arc,-3,2)**2
    for off,cc in((1.75,c3),(.95,b),(.15,a)): col=mix(col,cc,(1-step(-8.6+off-W,-8.6+off+W,v))*body)
    for off in(.95,.15): col=mix(col,white,line(v+8.6-off,.05)*body)
    e=s.engine; col=np.where(e[:,None],a,col); col=mix(col,c3,line(s.z-3.9,.06)*e); col=mix(col,white,line(s.z-3.80,.03)*e)
    col=mix(col,a,s.tip*step(.30-W,.30+W,s.y)); col=mix(col,b,s.tip*line(s.y-.25,.08))
    col=mix(col,rgb('c9cdce'),(1-step(-1.02-W,-1.02+W,s.arc))*s.hull*(s.z>-6.6-.0)); col=mix(col,a,line(s.arc+1.0,.035)*s.hull*(s.z>-6.9))
    label(col,s,'primeva link',10.6,1.36,.74,'0c5a63',style='SemiBold')
    label(col,s,'P220-300ER',-4.1,-.78,.13,'5b6a6d',style='Medium',track=.05)
    label(col,s,'PV-LNK',-9.35,-.25,.24,'eff0ee',style='SemiBold',track=.04)
    fintext(s,col,'P','eff0ee',-15.6,4.75,1.5,style='Bold')
    col=marks(s,D,col,'59666a','','a9b1b3','c8402f'); return dress(s,D,col,.45,.010)

def pala(s,D):
    """PALA: two greys with a soft wavy edge, dark radomes, low-visibility markings, and the wear of a working aircraft"""
    top,low,ink=rgb('636c72'),rgb('929ba0'),rgb('434a4f')
    col=base(s,'636c72')
    edge=-.25+.16*np.sin(s.z*.55+s.side*.6)+.10*np.sin(s.z*1.27+1.)+.05*(s.n1-.5)
    under=(1-step(edge-.07,edge+.07,s.arc))*s.hull; col=mix(col,low,under)
    flat=(s.wing|s.stab|s.pylon|s.tip)&(s.ny<0); col=np.where(flat[:,None],low,col)
    col=mix(col,low,s.engine*(1-step(-2.3-.25,-2.3+.25,s.y+.08*np.sin(s.z*2))))
    rad=rgb('3f464b'); col=mix(col,rad,s.hull*step(18.49-W,18.49+W,s.z)); col=np.where(s.radome[:,None],rgb('7b8489'),col)
    fa=line(s.y-7.12,.42)*s.fin; col=mix(col,rad,fa)
    label(col,s,'PALA AIR FORCE',10.6,1.33,.36,'3b4247',style='Bold',track=.10)
    im=crest(); stamp(col,s,s.hull&s.outer,along(s,-7.9),s.arc-.55,im,1.15,rgb('3b4247'),.9)
    fincrest(s,col,'3b4247',-15.75,4.9,1.0,.9)
    fintext(s,col,'24-0220','3b4247',-14.95,3.3,.34,.95,style='Bold',track=.04)
    label(col,s,'220',16.75,-.42,.26,'3b4247',style='Bold',track=.04)
    # roundel on top of the left wing and under the right
    for sd,up in((-1,1),(1,-1)):
        m=s.wing&(s.side==sd)&(s.ny*up>.3); stamp(col,s,m,(s.x-sd*9.6)*(1 if up>0 else -1),s.z+.55,im,1.5,rgb('3b4247'),.8)
    col=marks(s,D,col,'3b4247','','4b5358','4b5358'); return dress(s,D,col,.75,.026)

def crown(s,D):
    """The royal flight: ivory over deep burgundy, parted by a gold double line, with a gold crest on a burgundy fin"""
    red,gold,ivory=rgb('5a0f1d'),rgb('c79a3f'),rgb('f1ede2')
    col=base(s,'f1ede2'); body=s.hull|s.fin
    c=curve(s.z,[(20,-.62),(18,-.42),(15,-.12),(12,-.08),(4,-.08),(-4,-.06),(-8,.12),(-10.5,.62),(-12.2,1.35),(-13.4,1.9)])
    d=np.where(s.fin,-1,s.arc-c); d=np.where(s.hull&(s.z<-13.4),-1,d)
    col=mix(col,red,(1-step(-W,W,d))*body); col=mix(col,gold,line(d-.05,.10)*s.hull*(s.z>-13.4)); col=mix(col,gold,line(d-.19,.03)*s.hull*(s.z>-13.4))
    e=s.engine; col=np.where(e[:,None],red,col); col=mix(col,gold,line(s.z-3.88,.07)*e); col=mix(col,gold,line(s.z-3.76,.02)*e)
    col=mix(col,red,s.tip*step(.32-W,.32+W,s.y)); col=mix(col,gold,s.tip*line(s.y-.29,.06))
    label(col,s,'PRIMEVAN CROWN',9.45,1.36,.42,'5a0f1d',name='Caladea',style='Bold',track=.13)
    label(col,s,'ROYAL FLIGHT',-7.9,1.33,.24,'5a0f1d',name='Caladea',style='Bold',track=.13)
    fincrest(s,col,'c79a3f',-15.65,4.75,1.6)
    col=mix(col,gold,(line(s.y-2.55,.05)+line(s.y-2.43,.02))*s.fin*(np.abs(s.nx)>.3))
    stamp(col,s,s.hull&s.outer,along(s,16.85),s.arc+.02-.25,crest(),.55,gold)
    for i in range(10): col=mix(col,gold,line(box(s.z,s.y,13.14-.5577*i,.545,.33,.46,.12),.025)*s.hull*s.outer)
    col=marks(s,D,col,'6b5a4a','','c79a3f','a8202c'); return dress(s,D,col,.25,.008)
ALL=dict(plink=demonstrator,civil=civil,pala=pala,royal=crown)
def srgb8(v): return (np.clip(v,0,1)*255+.5).astype('u1')
if __name__=='__main__':
    out=WORK+'/new/'; os.makedirs(out,exist_ok=True); which=sys.argv[1].split(',')
    import pickle; pk=WORK+'/sheet.pkl'
    if which==['prep']:
        s=Sheet(); D=detail(s)
        for q in (s.__dict__,D):
            for k,v in q.items():
                if isinstance(v,np.ndarray) and v.dtype==np.float64: q[k]=v.astype('f4')
        pickle.dump((s.__dict__,D),open(pk,'wb'),4); sys.exit()
    a,D=pickle.load(open(pk,'rb')); s=Sheet.__new__(Sheet); s.__dict__.update(a)
    if 'maps' in which:
        # relief: height in metres to a slope on the sheet
        H=s.image(D['H'])[...,0]; du=(np.roll(H,-1,1)-np.roll(H,1,1))/2; dv=(np.roll(H,-1,0)-np.roll(H,1,0))/2
        use=np.zeros((S,S),bool); use[s.r,s.c]=True; ok=use&np.roll(use,1,0)&np.roll(use,-1,0)&np.roll(use,1,1)&np.roll(use,-1,1); du*=ok; dv*=ok
        n=np.asarray(Image.open(WORK+'/P220_skin_n.png')); x=n[...,3]/127.5-1; y=n[...,1]/127.5-1
        k=95*.9; x=np.clip(x-du*k,-.8,.8); y=np.clip(y+dv*k,-.8,.8); z=np.sqrt(np.clip(1-x*x-y*y,0,1))
        patch(x,np.zeros((120,120))); patch(y,np.zeros((120,120))); patch(z,np.ones((120,120)))
        Image.fromarray(srgb8(np.dstack([x,y,z])*.5+.5)).save(out+'n.png',compress_level=1)
        sm=np.asarray(Image.open(WORK+'/P220_skin_m.png')); a=sm[...,3].astype('f4')/255
        g=.50+.10*(s.n1-.5)+.10*(s.n2-.5)-.22*D['seams']-.06*step(.55,.95,s.streak)*s.hull; g=np.where(D['lip']>.5,.74-.12*s.n2,g); g=np.where(s.engine&(s.z<3.0),.38,g); g=np.where(s.gear,.45,g)
        A=a.copy(); A[s.r,s.c]=g; R=sm[...,0].astype('f4')/255; R[s.r,s.c]=np.maximum(R[s.r,s.c],D['lip'])
        patch(R,wheels.art()[1]); patch(A,wheels.art()[2])
        Image.fromarray(srgb8(np.dstack([R,A]))[...,[0,0,0,1]].copy(),'RGBA').save(out+'m.png',compress_level=1); Image.fromarray(srgb8(1-A)).save(out+'r.png',compress_level=1); Image.fromarray(srgb8(R)).save(out+'metal.png',compress_level=1)
    for k in which:
        if k in ALL:
            col=ALL[k](s,D); col[s.laser]=rgb(dict(plink='16263f',civil='0c5a63',pala='929ba0',royal='5a0f1d')[k]); old=np.asarray(Image.open(WORK+'/P220_skin_'+('b' if k=='plink' else k+'_b')+'.png').convert('RGB').resize((S,S)),'f4')/255
            im=old.copy(); im[s.r,s.c]=col; im=im[s.near]; im[s.r,s.c]=col; patch(im,wheels.art()[0]); Image.fromarray(srgb8(im)).save(out+k+'.png',compress_level=1); print(k)
