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
def creased(v,t,sharp=38.):
    """Normals that are smooth over gentle bends and sharp at edges, across all pieces that touch. Returns points, normals and where each point came from, with points doubled at the edges, and the faces."""
    _,same=np.unique(np.round(v,3),axis=0,return_inverse=True); same=same.ravel(); f=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); size=np.linalg.norm(f,axis=1); f=f/np.maximum(size,1e-12)[:,None]
    near=[[] for _ in range(same.max()+1)]
    for i,q in enumerate(same[t]):
        if size[i]>1e-10: [near[j].append(i) for j in set(q)]
    c=np.cos(np.radians(sharp)); made_of,where,corner={},[],np.zeros_like(t); normals=[]
    for i in range(len(t)):
        for k in range(3):
            a=np.array(near[same[t[i,k]]]) if near[same[t[i,k]]] else np.array([i]); a=a[f[a]@f[i]>c] if len(a)>1 else a; n=(f[a]*size[a,None]).sum(0) if len(a) else f[i]; n=n/max(np.linalg.norm(n),1e-12); key=(t[i,k],*np.round(n,2))
            if key not in made_of: made_of[key]=len(where); where.append(t[i,k]); normals.append(n)
            corner[i,k]=made_of[key]
    return v[where],np.array(normals),np.array(where),corner

class Sheet:
    """Skin for shapes that have none: each panel gets its own place on a picture, as large as the panel is, which is then painted by where it lies on the aircraft."""
    def __init__(self,S,sharp=38.): self.S,self.sharp,self.panels=S,sharp,[]
    def panel(self,name,rows,closed=False,inward=False,face=None,paint='sheet'):
        """rows of points, all equally long. closed: each row is a ring. Otherwise `face` is the side it is seen from."""
        g=np.array(rows,float); g=np.concatenate([g,g[:,:1]],1) if closed else g; R,N=g.shape[:2]; i=np.arange(R*N).reshape(R,N); a,b,c,d=i[:-1,:-1],i[1:,:-1],i[:-1,1:],i[1:,1:]
        t=np.concatenate([np.stack([a,b,c],-1).reshape(-1,3),np.stack([c,b,d],-1).reshape(-1,3)]); v=g.reshape(-1,3); q=v[t]; n=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); keep=np.linalg.norm(n,axis=1)>1e-9; t,n,q=t[keep],n[keep],q[keep]
        middle=q.mean(1); out=(middle-g[:,:-1].mean(1)[np.clip((np.searchsorted(np.arange(R)*N,t.min(1),'right')-1),0,R-1)]) if closed else np.array(face,float)[None]
        if ((n*out).sum(1).sum()<0)!=inward: t=t[:,::-1]
        across=np.r_[0,np.linalg.norm(np.diff(g,axis=1),axis=2).max(0).cumsum()]; along=np.r_[0,np.linalg.norm(np.diff(g,axis=0),axis=2).max(1).cumsum()]
        self.panels.append([name,paint,v,t,np.stack([np.tile(across,R),np.repeat(along,N)],1)]); return g
    def lay(self):
        """finds the places, from the largest panel down, and the scale at which all fit"""
        size=[p[4].max(0) for p in self.panels]; turn=[s[0]<s[1] for s in size]
        for i,p in enumerate(self.panels):
            if turn[i]: p[4]=p[4][:,::-1]; size[i]=size[i][::-1]
        order=sorted(range(len(size)),key=lambda i:-size[i][1]); gap=6
        for px in np.geomspace(2000,20,300):
            x=y=gap; high=0; at=[None]*len(size); good=True
            for i in order:
                w,h=size[i]*px
                if w>self.S-2*gap: good=False; break
                if x+w>self.S-gap: x=gap; y+=high+gap; high=0
                at[i]=(x,y); x+=w+gap; high=max(high,h)
            if good and y+high<self.S-gap: break
        self.px=px; v=np.concatenate([p[2] for p in self.panels]); first=np.cumsum([0]+[len(p[2]) for p in self.panels]); t=np.concatenate([p[3]+f for p,f in zip(self.panels,first)]); uv=np.concatenate([p[4]*px+a for p,a in zip(self.panels,at)])/self.S; uv[:,1]=1-uv[:,1]
        v2,n,where,t2=creased(v,t,self.sharp); k=0; objects=[]
        for p,f,l in zip(self.panels,first,first[1:]):
            q=t2[k:k+len(p[3])]; k+=len(p[3]); used,q=np.unique(q,return_inverse=True); q=q.reshape(-1,3); made.append((p[1],p[0],v2[used],n[used],q,uv[where[used]])); objects.append(dict(path=p[0],m=np.eye(4),v=v2[used],n=n[used],uv=uv[where[used]],tris=[q],mats=['sheet']))
        print('sheet',self.S,'at',round(px),'pixels a metre'); self.pos,self.nor,self.hit=maps(objects,['sheet'],self.S); return self
def bumps(height,S,strength):
    """a normal map from heights, in metres times the strength"""
    dx=np.gradient(height,axis=1)*strength; dy=np.gradient(height,axis=0)*strength; n=np.stack([-dx,dy,np.ones_like(dx)],2); n/=np.linalg.norm(n,axis=2,keepdims=True); return Image.fromarray(((n*.5+.5)*255).round().astype('u1')).convert('RGBA')

def save(path,objects,hanger,before='',only=lambda name:True):
    """One mesh per paint and hanger, in the hanger's own axes. Without objects the hangers are parts of the game, and the meshes stay in the aircraft's axes. hanger takes the middle of a shape and returns the end of an object's path; the shape hangs on that object, which the mod calls by the same name with `before` in front."""
    groups={}
    for paint,name,v,n,t,*uv in made:
        if only(name): groups.setdefault((paint,hanger(name,v.mean(0))),[]).append((v,n,t,uv[0] if uv else np.zeros((len(v),2))))
    d=struct.pack('<B',len(groups))
    for (paint,end),parts in groups.items():
        x={'m':np.eye(4)} if objects is None else [x for x in objects if x['active'] and x['path'].split('/')[-1]==end][0]; to=np.linalg.inv(x['m'])
        v=np.concatenate([q[0] for q in parts])@to[:3,:3].T+to[:3,3]; n=np.concatenate([q[1] for q in parts])@x['m'][:3,:3]; n/=np.linalg.norm(n,axis=1,keepdims=True).clip(1e-9)
        first=np.cumsum([0]+[len(q[0]) for q in parts]); t=np.concatenate([q[2]+f for q,f in zip(parts,first)])
        if np.linalg.det(x['m'][:3,:3])<0: t=t[:,::-1]
        d+=b''.join(struct.pack('<B',len(q))+q.encode() for q in(f'{paint}|{end}',before+end))+struct.pack('<?H',False,len(v))+np.concatenate([v,n,np.concatenate([q[3] for q in parts])],1).astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
        print(paint,'on',end,len(t),'faces')
    pack.write(path,d)
