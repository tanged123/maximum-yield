"""Unpacks the B-1B's meshes and pictures."""
import os
WORK=os.environ['LOOKS_WORK']
import struct,gzip,zipfile,hashlib,json,pickle,io,os
import numpy as np
from PIL import Image
import texture2ddecoder
D=WORK+'/src/b1b/'; O=WORK+'/b1b/'; os.makedirs(O,exist_ok=True)
f=io.BytesIO(gzip.open(D+'B1B.Runtime.B1B.airframe.gz').read()); I=lambda:struct.unpack('<i',f.read(4))[0]; st=lambda:f.read(I()).decode(); A=lambda n,k,t='<f4':np.frombuffer(f.read(4*n*k),t).reshape(n,k).copy()
f.read(4); ver=0; acts={}
n=I() if True else 0
for _ in range(n):
    name=st(); piv=[]
    for i in range(I()): piv.append((st(),I(),A(1,3)[0],A(1,4)[0],A(1,3)[0]))
    parts=[]
    for i in range(I()):
        p=dict(name=st(),mat=st(),parent=I()); k=I(); p['v']=A(k,3);p['n']=A(k,3);p['uv']=A(k,2); t=I(); p['t']=np.frombuffer(f.read(4*t),'<i4').reshape(-1,3).copy()
        for b in range(I()):
            p.setdefault('blend',[]).append((st(),A(k,3),A(k,3) if f.read(1)[0] else None))
        parts.append(p)
    clips={}
    for i in range(I()):
        c=st(); bs=[]
        for j in range(I()):
            pv=I();kind=I();m=I(); bs.append((pv,kind,A(m,4 if kind==1 else 3)))
        clips[c]=bs
    acts[name]=dict(pivots=piv,parts=parts,clips=clips); print(name,len(piv),len(parts),sum(len(p['v']) for p in parts),{c:len(b) for c,b in clips.items()})
print('left',len(f.read()),'ver',ver); pickle.dump(acts,open(O+'acts.pkl','wb'))
