"""The J-20S's hull with a longer canopy and a higher back, and the arch between its two seats: python3 j20s.py <data/j20s>. Reads j20.pkl from WORK, whose
objects also have tangents, colours (or None) and open, which is whether the mod can read the mesh. Points only move: the J-20A's mod counts the faces."""
import sys,pickle,struct
from shapes import *
objects,materials=pickle.load(open(WORK+'j20.pkl','rb')); out=sys.argv[1]; os.makedirs(out,exist_ok=True); GLASS='D25_0002_CockpitFore_Original'
def soft(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def longer(w):
    x,y,z=w.T; q=w.copy(); q[:,2]-=1.35*(1-soft(z,5.6,8.7))*soft(z,.2,5.4)*soft(y,.45,.72)*(1-soft(abs(x),.75,1.15)); z=q[:,2]
    q[:,1]+=.20*soft(z,.3,4.4)*(1-soft(z,5.2,7.6))*soft(y,.72,1.25)*(1-soft(abs(x),.55,1.0)); return q
def inner(w):
    """the ribs, a little further in, or they would show through the large faces of the skin"""
    q=longer(w); m=np.clip(abs(q-w).max(1)/.15,0,1); q[:,1]-=.13*m; q[:,0]*=1-.13*m; return q
d=b''; count=points=0; glass=None
for x in objects:
    if not x['active'] or not len(x['v']): continue
    w=at(x); q=(inner if '__frame' in x['path'] or 'Bearing' in x['path'] else longer)(w)
    if abs(q-w).max()<.03: continue                                                         # an intake's ribs, hardly
    if x['mesh']==GLASS: glass=q
    to=np.linalg.inv(x['m']); v=q@to[:3,:3].T+to[:3,3]; c=x['colours']; t=[a.reshape(-1,3) for a in x['tris']]
    d+=struct.pack('<B',len(x['mesh'].encode()))+x['mesh'].encode()+struct.pack('<H??H',len(v),x['open'],c is not None,len(v))
    d+=v.astype('<f4').tobytes()+x['n'].astype('<f4').tobytes()+x['tangents'].astype('<f4').tobytes()+x['uv'].astype('<f4').tobytes()+(b'' if c is None else (c*255).round().astype('u1').tobytes())
    d+=struct.pack('<B',len(t))+b''.join(struct.pack('<i',a.size)+a.astype('<u2').tobytes() for a in t); count+=1; points+=len(v)
pack.write(os.path.join(out,'hull.bin'),struct.pack('<H',count)+d); print(count,'meshes',points,'points')
# It follows the glass, and hangs on it, so it opens with the canopy.
z0=5.95; near=glass[abs(glass[:,2]-z0)<.25]; foot=near[:,1].min()+.1; a=np.linspace(-.1,np.pi+.1,25); r=np.array([((near[:,:2]-[0,foot])@np.array([np.cos(i),np.sin(i)])).max() for i in a])
r=np.convolve(np.r_[r[0],r[0],r,r[-1],r[-1]],np.ones(5)/5,'valid'); ring=np.stack([np.cos(a)*r*1.012,np.sin(a)*r+foot+.008],1)
hoop=lambda by:[(x*by,foot+(y-foot)*by,z0+e) for e in(-.035,.035) for x,y in ring]; n=len(ring); f=[q for i in range(n-1) for q in((i,i+n,i+1),(i+1,i+n,i+n+1))]
add('frame','arch',hoop(1),f); add('frame','arch',hoop(.985),[q[::-1] for q in f])
save(os.path.join(out,'arch.bin'),objects,lambda name,middle:GLASS)
