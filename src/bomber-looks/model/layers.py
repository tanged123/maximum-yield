"""Takes the mod's own paint sheets apart: what is paint, the lines drawn in it, and the roundels."""
import os
WORK=os.environ['LOOKS_WORK']
import sys,numpy as np
from PIL import Image
from scipy import ndimage as nd
d=sys.argv[1]; p={'centurion':'centurion','praetor':'mrb150'}[d]; S=4096
R=lambda n: np.asarray(Image.open(f'{WORK}/{d}/{p}_{n}.png').convert('RGB'),'f4')
B,G,A,D,K=R('b'),R('livery_bdf_forest_green'),R('livery_bdf_matte_gray'),R('livery_pala_desert_camo'),R('livery_pala_matte_black')
used=np.load(f'{WORK}/{d}/map.npz')['part']!=0
diff=np.abs(A-B).max(2); diffK=np.abs(D-K).max(2)
ring=nd.binary_opening(diff>30,iterations=3); lab,n=nd.label(nd.binary_dilation(ring,iterations=10)); print('roundels',n)
reg=np.zeros((S,S),bool)
for i,s in enumerate(nd.find_objects(lab)):
    m=lab[s]==i+1
    if m.sum()>1500: reg[s]|=m; print(s[0].start,s[1].start,s[0].stop-s[0].start,s[1].stop-s[1].start)
rel=(B[...,2]-G[...,2])/np.maximum(B[...,2],8); 
inv=nd.uniform_filter((np.abs(D-B).max(2)),3)
paint=np.clip((np.abs(D-B).max(2)+np.abs(G-B).max(2)+np.abs(K-B).max(2))/(B.max(2)+22)/.5,0,1)
paint[reg]=1; lum=B.mean(2)
w=(used&(paint>.6)).astype('f4'); loc=nd.uniform_filter(lum*w,101)/np.maximum(nd.uniform_filter(w,101),1e-3)
det=np.where(w>0,lum/np.maximum(loc,1),1).astype('f4')
med=np.median(lum[w>0]); dark=(w>0)&(lum<.62*med); det[dark]=lum[dark]/med
bdf=np.where(reg&(np.abs(A-G).max(2)<14)&(diff>12),1,0).astype('f4'); pala=np.where(reg&(diffK<14),1,0).astype('f4')
for q in(bdf,pala): q[:]=nd.gaussian_filter(q,.5)
np.savez(f'{WORK}/{d}/layers.npz',paint=paint.astype('f2'),det=det.astype('f2'),bdf=bdf.astype('f2'),pala=pala.astype('f2'),bdfc=A.astype('u1'),palac=K.astype('u1'),base=B.astype('u1'))
print('paint',paint[used].mean(),np.percentile(det[w>0],[1,5,25,50,75,95,99]))
o=np.concatenate([paint*255,np.clip(det*128,0,255),(bdf+pala)*127],1)[::4,::4]; Image.fromarray(o.astype('u1')).save(f'{WORK}/{d}/layers.jpg')
