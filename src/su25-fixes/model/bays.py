"""Wheel bays: a lip that follows the opening, a room above it that is big enough for the folded gear, frames and pipes."""
from model import *
def loop(name,lo,hi):
    """the edge of the opening in the hull, in order round its middle (seen from above)"""
    P=pose(1.); x=[x for x in O if x['path'].startswith('/Su25/Su25Ext') and x['path'].endswith('/'+name)][0]; m=P[x['path']]; v=x['v']@m[:3,:3].T+m[:3,3]; t=np.concatenate(x['tris'])
    u,i=np.unique(np.round(v,3),axis=0,return_inverse=True); t=i.ravel()[t]; e=np.sort(np.concatenate([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]),1); ue,c=np.unique(e,axis=0,return_counts=True); ue=ue[c==1]
    ok=((u[ue]>lo)&(u[ue]<hi)).all((1,2)); ue=ue[ok]; ue=ue[ue[:,0]!=ue[:,1]]; nb={}
    for a,b in ue: nb.setdefault(a,[]).append(b); nb.setdefault(b,[]).append(a)
    k=np.array(sorted(nb)); c=(u[k].min(0)+u[k].max(0))/2          # both openings can be seen whole from their middle
    r=k[np.argsort(np.arctan2(u[k,2]-c[2],u[k,0]-c[0]))]
    q=u[r]; a=np.sum(q[:,0]*np.roll(q[:,2],-1)-np.roll(q[:,0],-1)*q[:,2]); return q if a>0 else q[::-1]
class Mesh:
    def __init__(s): s.v=[];s.n=[];s.t=[]
    def quad(s,a,b,c,d,towards):
        """flat four-cornered face whose front looks at the point 'towards'"""
        a,b,c,d=[np.array(k,float) for k in(a,b,c,d)]; n=np.cross(b-a,d-a); l=np.linalg.norm(n)
        if l<1e-9: n=np.cross(c-b,d-b); l=np.linalg.norm(n)
        if l<1e-9: return
        n/=l; f=np.dot(n,np.array(towards)-(a+b+c+d)/4)>0; n=n if f else -n; k=len(s.v); s.v+=[a,b,c,d]; s.n+=[n]*4; s.t+=[(k,k+1,k+2),(k,k+2,k+3)] if f else [(k,k+2,k+1),(k,k+3,k+2)]
    def box(s,lo,hi):
        lo,hi=np.array(lo,float),np.array(hi,float); m=(lo+hi)/2
        for ax in range(3):
            for side in(lo,hi):
                o=[k for k in range(3) if k!=ax]; c=[]
                for i,j in((0,0),(1,0),(1,1),(0,1)): p=side.copy(); p[o[0]]=(lo,hi)[i][o[0]]; p[o[1]]=(lo,hi)[j][o[1]]; c.append(p)
                out=np.zeros(3); out[ax]=1 if side is hi else -1; s.quad(*c,m+out*9)
    def tube(s,pts,r,n=8):
        pts=np.array(pts,float); k=len(s.v); up=np.array([.3,.9,.2])
        for i,p in enumerate(pts):
            d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]; d/=np.linalg.norm(d); a=np.cross(d,up); a/=np.linalg.norm(a); b=np.cross(d,a)
            for j in range(n+1): w=2*np.pi*j/n; q=a*np.cos(w)+b*np.sin(w); s.v.append(p+q*r); s.n.append(q)
        for i in range(len(pts)-1):
            for j in range(n):
                a=k+i*(n+1)+j; b=a+1; c=a+n+1; d=c+1
                for t in((a,b,c),(b,d,c)):
                    p=[s.v[x] for x in t]; s.t.append(t if np.dot(np.cross(p[1]-p[0],p[2]-p[0]),s.n[t[0]])>0 else t[::-1])
    def get(s,name,part='static'): return dict(part=part,name=name,v=np.array(s.v),n=np.array(s.n),uv=None,t=np.array(s.t),mat='bay')
def room(rim,x0,x1,floor,top,z0,z1,step):
    """top(z) is the ceiling. The lip goes straight up from the hull's edge to the room's floor, which reaches out to its walls"""
    M=Mesh(); c=np.array([(x0+x1)/2,0,(z0+z1)/2]); rim=np.concatenate([np.linspace(a,b,max(1,int(np.ceil(np.linalg.norm(b-a)/.12))),endpoint=False) for a,b in zip(rim,np.roll(rim,-1,0))]); n=len(rim); fy=lambda x:float(np.interp(x,floor[0],floor[1])); fl=np.array([[p[0],p[1]+.012,p[2]] for p in rim])
    for i in range(n):
        j=(i+1)%n; M.quad(rim[i],rim[j],fl[j],fl[i],[c[0],(rim[i][1]+fl[i][1])/2,c[2]])
    def outw(p):                    # from the lip outwards to the room's wall
        d=np.array([p[0]-c[0],p[2]-c[2]]); k=min((x1-c[0])/abs(d[0]) if d[0] else 9,(z1-c[2])/abs(d[1]) if d[1] else 9); k=max(k,1.); x=c[0]+d[0]*k; return np.array([x,fy(x),c[2]+d[1]*k])
    ou=np.array([outw(p) for p in fl])
    for i in range(n): j=(i+1)%n; M.quad(fl[i],fl[j],ou[j],ou[i],[c[0],9,c[2]])
    zs=np.r_[np.arange(z0,z1-step*.4,step),z1]
    for a,b in zip(zs[:-1],zs[1:]):
        ta,tb=top(a+1e-4),top(b-1e-4); M.quad((x0,ta,a),(x1,ta,a),(x1,tb,b),(x0,tb,b),(c[0],-9,(a+b)/2))
        for x in(x0,x1): M.quad((x,fy(x),a),(x,fy(x),b),(x,tb,b),(x,ta,a),(c[0],(fy(x)+ta)/2,(a+b)/2))
        if top(b+1e-4)!=tb and b<z1: u=sorted((tb,top(b+1e-4))); M.quad((x0,u[0],b),(x1,u[0],b),(x1,u[1],b),(x0,u[1],b),(c[0],u[0],b+(-9 if tb>top(b+1e-4) else 9)))
        if a>z0+.01:                # frames across the ceiling and down the walls
            h=.022; t=min(top(a-1e-4),ta); M.box((x0,t-h,a-.008),(x1,t+.001,a+.008))
            for x,s in((x0,1),(x1,-1)): M.box((min(x,x+s*h),fy(x)+.02,a-.008),(max(x,x+s*h),t,a+.008))
    for z in(z0,z1): t=top(z+(1e-4 if z==z0 else -1e-4)); [M.quad((a,fy(a),z),(b,fy(b),z),(b,t,z),(a,t,z),(a,0,c[2])) for a,b in zip(np.linspace(x0,x1,9)[:-1],np.linspace(x0,x1,9)[1:])]
    return M
def main_bay():
    rim=loop('EngineLeft',[-1.25,-.8,-.66],[-.38,-.38,.86]); M=room(rim,-1.165,-.10,([-1.165,-1.,-.8,-.1],[-.37,-.55,-.62,-.62]),lambda z:.175,-.655,.86,.19)
    for k,(x,y) in enumerate(((-1.151,-.10),(-1.151,-.14),(-1.148,-.24))): M.tube([(x+.02,y,-.64),(x+.02,y,-.2),(x+.02,y+.03,-.05),(x+.02,y+.03,.85)],.008+.003*(k==2))
    M.box((-1.14,-.02,-.50),(-1.08,.10,-.34)); M.box((-1.0,.10,-.60),(-.80,.155,-.44))
    return M.get('BayMain')
def nose_bay():
    rim=loop('Fuselage',[-.29,-.70,1.2],[.22,-.57,3.25]); M=room(rim,-.262,.197,([0],[-.55]),lambda z:.62 if z<2.48 else -.02 if z<2.86 else -.07,1.235,3.37,.2)
    for x,y in((-.245,-.3),(-.245,-.34),(.18,-.28)): M.tube([(x,y,1.25),(x,y,2.),(x,y-.03,2.12),(x,y-.03,3.36)],.008)
    M.box((.14,-.25,1.40),(.19,-.08,1.62)); M.box((-.20,.35,1.24),(.12,.5,1.29))
    return M.get('BayNose')
if __name__=='__main__':
    for f in(main_bay,nose_bay): x=f(); print(x['name'],len(x['v']),len(x['t']),x['v'].min(0),x['v'].max(0))
    print(len(loop('EngineLeft',[-1.25,-.8,-.66],[-.38,-.38,.86])),len(loop('Fuselage',[-.29,-.70,1.2],[.22,-.57,3.25])))
