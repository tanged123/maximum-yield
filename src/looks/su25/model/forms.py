"""How the plugin's .bin files hold pictures and shapes; ModelFile.cs and ../../core/Sheet.cs read them."""
import os,struct,sys
import numpy as np
from PIL import Image
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../courier-fixes/model'))
import etcpak
import pack
def picture(image):
    """as pack.texture does, but BC7, which keeps smooth paint free of coloured blocks"""
    d=b''; w=image.width; image=image.transpose(Image.FLIP_TOP_BOTTOM)
    while w>=1:
        a=np.asarray(image if w==image.width else image.resize((w,w),Image.BOX)); a=a if w>=4 else np.tile(a[:1,:1],(4,4,1))
        d+=etcpak.compress_bc7(np.ascontiguousarray(a).tobytes(),max(w,4),max(w,4),None); w//=2
    return struct.pack('<BHI',7,image.width,len(d))+d
def text(s):
    assert len(s)<128,s      # C# reads a longer length differently
    return struct.pack('<B',len(s))+s.encode()
def models(made):
    d=struct.pack('<B',len(made))
    for name,part,skin,v,n,uv,t in made:
        q,first,i=np.unique(np.round(np.concatenate([v,n,uv],1),6),axis=0,return_index=True,return_inverse=True); q=np.concatenate([v,n,uv],1)[first]; t=i.ravel()[t]; assert len(q)<65536,name
        bad=(t[:,0]==t[:,1])|(t[:,1]==t[:,2])|(t[:,0]==t[:,2]); t=t[~bad]
        d+=text(name)+text(part)+struct.pack('<?H',skin,len(q))+q.astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
    return d
