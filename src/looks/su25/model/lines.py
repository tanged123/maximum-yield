"""The skin sheet at 4096: the mod's own camouflage with clean edges, and panel lines, rivets, wear and gloss of our own.
The layout is the mod's, so every livery made for the Su-25 keeps fitting. This half finds the paints, lines and rivets."""
import numpy as np,os,time
from PIL import Image
from scipy.ndimage import gaussian_filter,distance_transform_edt,median_filter,binary_dilation,binary_erosion,grey_closing,zoom,binary_opening
from skimage.measure import find_contours,label,regionprops
from skimage.morphology import skeletonize
S=4096; WORK=os.environ['SU25_WORK']+'/'; D=WORK+'sheet/'; t0=time.time(); say=lambda *a:print(round(time.time()-t0),*a,flush=True)
pos,nor,pid=[np.load(D+n+'.npy') for n in('pos','nor','pid')]; names=open(D+'names.txt').read().split('\n'); cov=pid>0
def part(*k): return np.isin(pid,[i for i,n in enumerate(names) if n and any(n.startswith(a) for a in k)])
rng=np.random.default_rng(7)
def noise(p,seed=0):
    """smooth noise in space, so that it runs on across the cuts of the sheet"""
    g=np.random.default_rng(seed).random((32,32,32)).astype('f4'); out=np.zeros(p.shape[:2],'f4'); q=p[cov]; a=np.floor(q).astype('i4'); t=(q-a).astype('f4'); t=t*t*(3-2*t); r=np.zeros(len(q),'f4')
    for c in range(8): o=[(c>>k)&1 for k in range(3)]; r+=g[tuple((a[:,k]+o[k])%32 for k in range(3))]*np.prod([t[:,k] if o[k] else 1-t[:,k] for k in range(3)],axis=0)
    out[cov]=r; return out
lin=lambda h:np.array([(int(h[k:k+2],16)/255)**2.2 for k in(0,2,4)],'f4')
mix=lambda a,b,w:a+(b-a)*w[...,None]
# ---- the camouflage: which paint each point has, at twice the size with smooth edges
base=np.asarray(Image.open(WORK+'su_Default.png').convert('RGB')); f=base.astype('f4')
grey=f.mean(2); closed=grey_closing(grey,(5,5)); line=np.clip((closed-grey)/np.maximum(closed,20),0,1)          # thin dark lines
med=np.stack([median_filter(base[...,k],7) for k in range(3)],-1).astype('f4'); say('median')
PAL=np.array([(75,91,58),(81,53,49),(176,156,117),(211,234,249),(41,105,49),(190,0,0),(28,28,28),(160,167,173),(82,126,130),(84,84,84),(104,104,104),(56,56,56)],'f4')
chroma=lambda c:c/np.maximum(c.sum(-1,keepdims=True),1)*255
cls=np.argmin(np.stack([((chroma(med)-chroma(p[None,None]))**2).sum(-1)*3+((med.mean(-1)-p.mean())*.55)**2 for p in PAL],-1),-1).astype('u1')
up=np.zeros((S,S),'f4'); best=np.full((S,S),-1,'f4'); cl4=np.zeros((S,S),'u1')
for i in range(len(PAL)):
    m=np.asarray(Image.fromarray((gaussian_filter((cls==i).astype('f4'),1.1)*255).astype('u1')).resize((S,S),Image.BICUBIC)).astype('f4'); w=m>best; best[w]=m[w]; cl4[w]=i
say('classes')
big=np.asarray(Image.fromarray(base).resize((S,S),Image.LANCZOS)).astype('f4')/255
# numbers, stars and the bird keep their own picture; so do the small black slots and anything else that the paints don't describe
flat=PAL[cl4]/255; soft=np.clip(gaussian_filter(big.mean(2),2)/np.maximum(flat.mean(2),.02),.75,1.12)
red=binary_dilation(cls==5,iterations=5); fus2=np.asarray(Image.fromarray(((pid>0)*255).astype('u1')).resize((2048,2048)))>0
box=binary_dilation(red,iterations=3)&fus2; box[118:215,235:350]=True          # the bird and its stars
box|=binary_dilation((cls==6)&fus2,iterations=5)          # vents and openings keep their corners
# behind the markings the camouflage goes on; what stands out from it there is the marking
camo=(cls<4)&~box&(binary_opening(cls<4,iterations=2)); ii=distance_transform_edt(~camo,return_distances=False,return_indices=True); bg=np.where(box,cls[ii[0],ii[1]],cls); bg4=np.asarray(Image.fromarray(bg.astype('u1')).resize((S,S),Image.NEAREST))
B4=np.asarray(Image.fromarray((gaussian_filter(box.astype('f4'),1.)*255).astype('u1')).resize((S,S),Image.BICUBIC)).astype('f4')/255
bs=np.stack([gaussian_filter(big[...,k],1.4) for k in range(3)],-1); k4=B4*np.clip((np.abs(bs-PAL[bg4]/255).max(2)-.19)/.09,0,1); keep=box
cl4=np.where(B4>.02,bg4,cl4)
NEW={0:'4e5a3a',1:'55402f',2:'9d8a66',3:'a9bcc6',4:'2f5a3a',9:'545454'}      # duller than the mod's, as weathered paint is
P2=np.stack([lin(NEW[i]) if i in NEW else (PAL[i]/255)**2.2 for i in range(len(PAL))]).astype('f4')
col=P2[cl4]; col=np.stack([gaussian_filter(col[...,k],1.3) for k in range(3)],-1); smooth_=col.copy(); col=mix(col,(np.clip(bs*1.12-.06,0,1)**2.2).astype('f4'),k4)
# the stars are drawn afresh from their five tips
from PIL import ImageDraw
from scipy.ndimage import binary_fill_holes
redraw=(f[...,0]>120)&(f[...,1]<70)&(f[...,2]<70); lr=label(binary_dilation(redraw,iterations=4))
for r in regionprops(lr):
    if not 3000<r.area<5000 or r.solidity>.75: continue
    m=binary_erosion(binary_fill_holes(lr==r.label),iterations=4); ys,xs=np.nonzero(m); cy,cx=ys.mean(),xs.mean(); rad=np.hypot(ys-cy,xs-cx); an=np.arctan2(ys-cy,xs-cx); w=rad>rad.max()*.84
    t=np.angle(np.exp(5j*an[w]).mean())/5; R0=rad.max()*2+2; ce=np.array([cx,cy])*2+1; print('star',ce.round(),round(R0),round(np.degrees(t)))
    k=8; q=int(R0+12); im=Image.new('RGBA',(2*q*k,2*q*k),(0,0,0,0)); dd=ImageDraw.Draw(im)
    for sc,colr in((1.,(176,20,18,255)),(.90,(236,236,230,255)),(.70,(176,20,18,255))):
        dd.polygon([(q*k+k*R0*sc*(1 if i%2==0 else .40)*np.cos(t+np.pi*i/5),q*k+k*R0*sc*(1 if i%2==0 else .40)*np.sin(t+np.pi*i/5)) for i in range(10)],fill=colr)
    im=np.asarray(im.resize((2*q,2*q),Image.LANCZOS)).astype('f4')/255; x0,y0=int(ce[0])-q,int(ce[1])-q; v=(slice(y0,y0+2*q),slice(x0,x0+2*q))
    col[v]=smooth_[v]; col[v]=mix(col[v],im[...,:3]**2.2,im[...,3]); k4[v]=im[...,3]; say('colour')
# ---- lines
L4=np.asarray(Image.fromarray((np.clip(gaussian_filter(line,.6)*6,0,1)*255).astype('u1')).resize((S,S),Image.BICUBIC)).astype('f4')/255
edge2=np.zeros((2048,2048),bool)                       # not the borders between paints
for ax in(0,1): d=cls!=np.roll(cls,1,ax); edge2|=d|np.roll(d,-1,ax)
E4=np.asarray(Image.fromarray(((binary_dilation(edge2,iterations=2)|keep|~fus2)*255).astype('u1')).resize((S,S)))>0
from skimage.morphology import disk,binary_closing as bclose
sk=skeletonize((L4>.42)&~E4&cov); sk=skeletonize(bclose(sk,disk(4)))&cov; lb=label(sk,connectivity=2); cnt=np.bincount(lb.ravel()); sk&=(cnt>45)[lb]; say('lines from the sheet',int(sk.sum()))
own=np.zeros((S,S),bool); rivet=[]
def grad(a): return np.gradient(a,axis=0),np.gradient(a,axis=1)
d0=np.linalg.norm(np.gradient(pos,axis=0),axis=2); d1=np.linalg.norm(np.gradient(pos,axis=1),axis=2); st=np.maximum(d0,d1); inner=binary_erosion(cov,iterations=5)
for ax in(0,1): inner&=(pid==np.roll(pid,3,ax))&(pid==np.roll(pid,-3,ax))
good=inner&(st<.0095)
def curves(field,levels,mask):
    ys,xs=np.nonzero(mask); 
    if not len(ys): return
    r0,r1,c0,c1=ys.min(),ys.max()+1,xs.min(),xs.max()+1; a=np.where(mask[r0:r1,c0:c1],field[r0:r1,c0:c1],np.nan)
    for l in levels:
        if np.nanmin(a)<l<np.nanmax(a):
            for c in find_contours(a,l): yield c+[r0,c0]
def groove(field,levels,mask,minlen=40):
    for c in curves(field,levels,mask&good):
        if len(c)>=minlen: q=np.round(c).astype(int); own[q[:,0],q[:,1]]=True
def rivets(field,levels,mask,gap=.042,minlen=25):
    for c in curves(field,levels,mask&good):
        if len(c)<minlen: continue
        q=np.round(c).astype(int); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pos[q[:,0],q[:,1]],axis=0),axis=1))]; t=np.arange(gap/2,s[-1],gap)
        if len(t): rivet.append(np.stack([np.interp(t,s,c[:,0]),np.interp(t,s,c[:,1])],1))
x,y,z=pos[...,0],pos[...,1],pos[...,2]; nx,ny,nz=[nor[...,k] for k in range(3)]
fus=part('Fuselage'); eng=part('EngineLeft','EngineRight'); wing=part('WingLeft','WingRight'); tail=part('Tail','Rudder'); slat=part('Slat'); flap=part('Flaps','Aileron'); stab=part('Horizontal','Elevator'); pyl=part('Pylon')
zs=np.arange(-7.6,7.,.62); side=np.abs(nx)>.35; top=ny>.6; bot=ny<-.6
groove(z,zs[::2]+.13,fus); rivets(z,np.r_[zs[::2]+.13-.03,zs[::2]+.13+.03],fus); rivets(z,zs[1::2]+.13,fus,.05)
rivets(y,[-.35,.02,.36,.68],fus&side,.05); groove(y,[.20],fus&side); rivets(np.abs(x),[.16,.33],fus&bot,.05)
groove(z,np.arange(-3.6,2.2,1.15),eng); rivets(z,np.r_[np.arange(-3.6,2.2,1.15)-.03,np.arange(-3.6,2.2,1.15)+.03],eng); rivets(z,np.arange(-3.02,2.2,1.15),eng,.05); rivets(y,[-.42,-.12,.22],eng&side,.05); groove(y,[.05],eng&side&(z<.9))
ax_=np.abs(x); groove(ax_,[1.75,2.95,4.1,5.35],wing); rivets(ax_,np.r_[np.array([1.75,2.95,4.1,5.35])-.03,np.array([1.75,2.95,4.1,5.35])+.03],wing); rivets(ax_,np.arange(1.45,7.2,.40),wing,.05)
sw=z+.25*ax_; rivets(sw,np.arange(-1.2,2.2,.42),wing,.055)
rivets(ax_,np.arange(1.2,7.4,.33),slat|flap,.05); rivets(y,np.arange(.9,4.,.36),tail&side,.05); groove(y,[1.62,2.70],tail&side); rivets(z+.75*y,np.arange(-6.6,-1.,.45),tail&side,.055); rivets(ax_,np.arange(.5,2.6,.30),stab,.05); rivets(z+.3*ax_,np.arange(-7.6,-4.,.35),stab,.055); rivets(z,np.arange(-2,2,.24),pyl,.045)
say('own lines',int(own.sum()),'rivets',sum(map(len,rivet)))
allsk=sk|own
# rivets along the sheet's own lines, a little to each side
dist=distance_transform_edt(~sk).astype('f4'); from_sheet=0
for i,n in enumerate(names):
    if not n or n.startswith(('Turbine','Cockpit','Engine_','EngineEx','EngineNo','Intake','LightBox','Chaffs')): continue
    m=(pid==i)&good&(dist<14)
    before=len(rivet)
    for c in curves(dist,[8.],m):
        if len(c)<30: continue
        q=np.round(c).astype(int); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(c,axis=0),axis=1))]; t=np.arange(5,s[-1],11.); rivet.append(np.stack([np.interp(t,s,c[:,0]),np.interp(t,s,c[:,1])],1))
# no rivet on a line, on another rivet, or on a door's edge
R=np.concatenate(rivet); da=distance_transform_edt(~allsk); q=np.round(R).astype(int); ok=(da[q[:,0],q[:,1]]>4.5)&good[q[:,0],q[:,1]]; R=R[ok]; cell={}; keepr=[]
for r in R:
    c=(int(r[0]//8),int(r[1]//8))
    if any((abs(o[0]-r[0])<6 and abs(o[1]-r[1])<6) for a in(-1,0,1) for b in(-1,0,1) for o in cell.get((c[0]+a,c[1]+b),())): continue
    cell.setdefault(c,[]).append(r); keepr.append(r)
R=np.array(keepr); say('rivets kept',len(R))
np.savez_compressed(D+'lines.npz',sk=allsk,own=own,R=R.astype('f4')); np.save(D+'col0.npy',col.astype('f2')); np.save(D+'keep4.npy',(k4*255).astype('u1')); np.save(D+'cl4.npy',cl4)
if __name__=='__main__': im=(np.clip(col,0,1)**(1/2.2)*255).astype('u1'); im[binary_dilation(allsk)]=(255,0,255); q=np.round(R).astype(int); im[q[:,0],q[:,1]]=(255,255,0); im[q[:,0]+1,q[:,1]]=(255,255,0); Image.fromarray(im).save(WORK+'out/lines.png',compress_level=1); say('done')
