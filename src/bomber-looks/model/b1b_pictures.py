import os
WORK=os.environ['LOOKS_WORK']
import struct,gzip,zipfile,hashlib,io
import texture2ddecoder
from PIL import Image
D=WORK+'/src/b1b/'; b=open(D+'MAE.BC7','rb').read(); f=io.BytesIO(b); f.read(4); n=struct.unpack('<H',f.read(2))[0]; f.read(f.read(1)[0]); ix={}
for i in range(n):
    h=f.read(32); l=f.read(1)[0]; o,c=struct.unpack('<ii',f.read(8)); f.read(32); w,hh=struct.unpack('<HH',f.read(4)); ix[h]=(l,o,c,w,hh)
z=zipfile.ZipFile(D+'B1B.Runtime.B1B.liveries.zip')
print(z.read('liveries.json').decode())
for i in z.namelist():
    r=z.read(i); k=ix.get(r[8:40])
    if not k: print(i,'no',r[:40]); continue
    d=gzip.decompress(b[k[1]:k[1]+k[2]])[20:]; w,h=k[3],k[4]; im=Image.frombytes('RGBA',(w,h),texture2ddecoder.decode_bc7(d,w,h),'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM); im.save(WORK+'/b1b/'+i,compress_level=1); print(i,w,h,'linear' if k[0] else '')
