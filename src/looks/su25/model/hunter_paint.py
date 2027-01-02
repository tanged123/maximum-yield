"""The Su-25's own sheet in the greys of the Su-39, without the number and the badge.
    python3 hunter_paint.py <folder of the .bin files>    reads skin_b.png from the work folder (skin.py), writes skin39.bin"""
import sys
import cv2
from forms import *
from model import WORK
# What the sheet shows of the number and the badge, on a sheet of 1400.
LETTERS=((236,78,334,146),(160,74,242,96),(155,90,222,144),(1068,258,1164,326))
# The camouflage's colours and what each becomes. Everything else keeps its colour: bare metal, soot, red covers.
GREENS=np.array([(82,56,38),(80,92,58),(160,142,104),(48,92,58),(168,188,202)],'f4'); GREYS=np.array([(66,76,86),(102,113,121),(141,151,157),(58,66,70),(170,182,190)],'f4')
def repaint(a):
    S=a.shape[0]; k=S/1400; m=np.zeros((S,S),'u1')
    for x0,y0,x1,y1 in LETTERS: m[int(y0*k):int(y1*k),int(x0*k):int(x1*k)]=255
    small=cv2.resize(a,(1024,1024),interpolation=cv2.INTER_AREA); hole=(cv2.resize(m,(1024,1024))>0).astype('u1')*255
    filled=cv2.resize(cv2.inpaint(small,hole,6,cv2.INPAINT_TELEA),(S,S),interpolation=cv2.INTER_CUBIC); a=np.where(m[...,None]>0,filled,a).astype('f4')
    soft=cv2.GaussianBlur(a,(0,0),3); w=np.exp(-((soft[:,:,None]-GREENS)**2).sum(3)/(2*24**2)); red=(a[...,0]>120)&(a[...,1]<80)&(a[...,2]<80); red=cv2.dilate(red.astype('u1'),np.ones((9,9)))>0
    t=w.sum(2); w/=np.maximum(t,1e-6)[...,None]; gain=(a+4)/((w@GREENS)+4); c=(w@GREYS)*np.clip(gain.mean(2,keepdims=True),.3,2.2); mix=np.clip(t*3,0,1)[...,None]*(~red)[...,None]
    return np.clip(a*(1-mix)+c*mix,0,255).astype('u1')
if __name__=='__main__':
    a=repaint(np.array(Image.open(WORK+'sheet/skin_b.png').convert('RGB'))); print(a.shape); pack.write(os.path.join(sys.argv[1],'skin39.bin'),picture(Image.fromarray(a).convert('RGBA')))
