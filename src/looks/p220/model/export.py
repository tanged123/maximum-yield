"""Packs the pictures and shapes for the plugin: python export.py <folder of the .bin files>"""
import os,struct,sys
import numpy as np
from PIL import Image
sys.path.insert(1,os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../courier-fixes/model'))
import etcpak
import pack,shapes,wheels
def paint(image):
    """as pack.texture does, but BC7: the simpler format gives white paint pink and blue patches"""
    d=b''; w=image.width; image=image.transpose(Image.FLIP_TOP_BOTTOM)
    while w>=1:
        a=np.asarray(image if w==image.width else image.resize((w,w),Image.BOX)); a=a if w>=4 else np.tile(a[:1,:1],(4,4,1))
        d+=etcpak.compress_bc7(np.ascontiguousarray(a).tobytes(),max(w,4),max(w,4),None); w//=2
    return struct.pack('<BHI',7,image.width,len(d))+d
def models(made):
    d=struct.pack('<B',len(made))
    for n,(p,nn,u,parts) in made.items():
        d+=struct.pack('<B',len(n))+n.encode()+struct.pack('<H',len(p))+np.concatenate([p,nn,u],1).astype('<f4').tobytes()+struct.pack('<B',len(parts))
        for t in parts: d+=struct.pack('<i',t.size)+t.astype('<u2').tobytes()
    return d
def main(out,which):
    new=os.environ['P220_WORK']+'/new/'; os.makedirs(out,exist_ok=True); to=lambda n:os.path.join(out,n)
    for k in which:
        if k in('plink','civil','pala','royal'): pack.write(to(k+'.bin'),paint(Image.open(new+k+'.png').convert('RGBA')))
        if k=='relief': pack.write(to('relief.bin'),pack.relief(Image.open(new+'n.png')))
        if k=='gloss': pack.write(to('gloss.bin'),pack.texture(Image.open(new+'m.png'),3))
        if k=='wheels': pack.write(to('wheels.bin'),models({n:(p,nn,u,t) for n,(p,nn,u,*t) in ((n,wheels.axle(*a)) for n,a in wheels.WHEELS.items())}))
        if k=='shapes': pack.write(to('shapes.bin'),models(shapes.all_shapes()))
main(sys.argv[1],sys.argv[2].split(',') if len(sys.argv)>2 else ['plink','civil','pala','royal','relief','gloss','wheels','shapes'])
