"""Shapes that hang on an aircraft, and the file that Looks reads them from. Rings and points are in the aircraft's axes, in metres: x right, y up, z ahead."""
import struct
from scipy.spatial import ConvexHull
from common import *

made=[]
def add(paint,name,v,t,flat=False):
    v,t=np.array(v,float),np.array(t)
    if flat: v=v[t.ravel()]; t=np.arange(len(v)).reshape(-1,3); n=np.repeat(np.cross(v[1::3]-v[::3],v[2::3]-v[::3]),3,0)
    else:
        n=np.zeros_like(v); f=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]])
        for i in range(3): np.add.at(n,t[:,i],f)
    made.append((paint,name,v,n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9),t))
def loft(paint,name,rings,ends=True):
    """rings from front to back: z, x, y, half width, half height and, if it isn't round, how far from a rectangle it is (1 round, 0.3 nearly square)"""
    a=np.linspace(0,2*np.pi,29)[:-1]; c,s=np.cos(a),np.sin(a); v,t=[],[]
    for z,x,y,w,h,*e in rings: e=e[0] if e else 1.; v.append(np.stack([x+w*np.sign(c)*abs(c)**e,y+h*np.sign(s)*abs(s)**e,np.full(28,z)],1))
    for i in range(len(rings)-1):
        for j in range(28): p,q=i*28+j,i*28+(j+1)%28; t+=[(p,p+28,q),(q,p+28,q+28)]
    if ends:
        for i,last in((0,False),(len(rings)-1,True)): t+=[(i*28,i*28+j,i*28+j+1) if last else (i*28+j+1,i*28+j,i*28) for j in range(1,27)]
    add(paint,name,np.concatenate(v),t)
def hull(paint,name,points):
    p=np.array(points,float); h=ConvexHull(p); add(paint,name,p,[s if np.dot(np.cross(p[s[1]]-p[s[0]],p[s[2]]-p[s[0]]),e[:3])>0 else s[::-1] for s,e in zip(h.simplices,h.equations)],flat=True)
def slab(paint,name,outline,x0,x1): hull(paint,name,[(x,y,z) for x in(x0,x1) for z,y in outline])

def relief(name,S,depth):
    """the seams out of a relief map, so that no old lettering shines through"""
    from scipy.ndimage import gaussian_filter as soft
    q=np.asarray(Image.open(WORK+name).convert('RGB').resize((S,S))).astype('f4'); e=np.abs(q-np.stack([soft(q[...,i],6) for i in range(3)],2)).max(2); return (1-np.clip(e/60,0,1)*depth)[...,None]
def wear(name,S,low,high,blur):
    """a sheet against its own blur: what its author drew of lines and dirt"""
    a=Image.open(WORK+name).convert('L').resize((S,S),Image.LANCZOS); b=np.asarray(a.filter(ImageFilter.GaussianBlur(blur))).astype('f4'); return np.clip((np.asarray(a).astype('f4')+12)/(b+12),low,high)[...,None]
def tube(paint,name,a,b,r0,r1,n=18):
    """a straight one between any two points, closed at both ends"""
    a,b=np.array(a,float),np.array(b,float); d=(b-a)/np.linalg.norm(b-a); u=np.cross(d,[1.,0,0] if abs(d[0])<.9 else [0,1.,0]); u/=np.linalg.norm(u); w=np.cross(d,u); q=np.linspace(0,2*np.pi,n+1)[:-1]
    ring=np.cos(q)[:,None]*u+np.sin(q)[:,None]*w; hull(paint,name,np.concatenate([a+ring*r0,b+ring*r1]))
def save(path,objects,hanger,before=''):
    """One mesh per paint and hanger, in the hanger's own axes. Without objects the hangers are parts of the game, and the meshes stay in the aircraft's axes. hanger takes the middle of a shape and returns the end of an object's path; the shape hangs on that object, which the mod calls by the same name with `before` in front."""
    groups={}
    for paint,name,v,n,t in made: groups.setdefault((paint,hanger(name,v.mean(0))),[]).append((v,n,t))
    d=struct.pack('<B',len(groups))
    for (paint,end),parts in groups.items():
        x={'m':np.eye(4)} if objects is None else [x for x in objects if x['active'] and x['path'].split('/')[-1]==end][0]; to=np.linalg.inv(x['m'])
        v=np.concatenate([q[0] for q in parts])@to[:3,:3].T+to[:3,3]; n=np.concatenate([q[1] for q in parts])@x['m'][:3,:3]; n/=np.linalg.norm(n,axis=1,keepdims=True).clip(1e-9)
        first=np.cumsum([0]+[len(q[0]) for q in parts]); t=np.concatenate([q[2]+f for q,f in zip(parts,first)])
        if np.linalg.det(x['m'][:3,:3])<0: t=t[:,::-1]
        d+=b''.join(struct.pack('<B',len(q))+q.encode() for q in(f'{paint}|{end}',before+end))+struct.pack('<?H',False,len(v))+np.concatenate([v,n,np.zeros((len(v),2))],1).astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
        print(paint,'on',end,len(t),'faces')
    pack.write(path,d)
