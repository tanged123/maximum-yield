"""Cuts the outside into the pieces that come off with the game's parts, along jagged lines, and closes the open ends.

A piece is written in the aircraft's axes. Both sides of a cut share its line and its shading, so nothing shows until they part.
    python3 cut.py <folder of the .bin files>    writes hull.bin and torn.bin"""
import sys
import mapbox_earcut
import shapely
from shapely.geometry import Polygon
import hull
from forms import *
from model import *
SIDES=(('Left','L',-1),('Right','R',1))
# Where the mod's own hit boxes end, or for the hull, halfway between the game's parts but clear of the cockpit.
BODY=((-4.2,-1.2,.7,2.45,5.35),('tail','fuselage_R','','fuselage_F','cockpit','nose'))
CUTS={'Fuselage':(2,*BODY),'AntennasFuselage':(2,*BODY),'Tail':(1,(1.5,),('tail','vstab_R'))}
for end,s,sign in SIDES:
    x=(2.8,4.7); parts=('wing1_'+s,'wing2_'+s,'wing3_'+s)
    CUTS['Wing'+end]=(0,x,parts) if sign>0 else (0,tuple(-a for a in x[::-1]),parts[::-1])
    CUTS['Engine'+end]=(2,(-1.4,),('engine_'+s,'wing1_'+s))
# The holes the mod left where shapes meet at the side: their least length, and whether they face outwards (1) or the middle (-1),
# and the parts that lie in front of them.
OPEN={'Fuselage':((5,1),),'Engine':((5,-1),(3,1)),'Wing':((3,-1),),'HorizontalStabilizer':((1,-1),)}
BESIDE={'Fuselage':lambda s:('wing1_L','wing1_R','engine_L','engine_R'),'Engine':lambda s:('','fuselage_F','fuselage_R','tail','wing1_'+s,'engine_'+s),'Wing':lambda s:('engine_'+s,'','fuselage_F','fuselage_R'),'HorizontalStabilizer':lambda s:('tail',)}
FINE,DEEP,TILE=.05,.12,.8       # the longest edge at a cut, how far in the closed end lies, and metres per picture of torn metal
def noise(a,b,cell,seed):
    """smooth from one point of a grid to the next, between -1 and 1"""
    a,b=a/cell,b/cell; i,j=np.floor(a).astype(int),np.floor(b).astype(int); u,v=a-i,b-j
    def at(i,j): return np.modf(np.abs(np.sin(i*127.1+j*311.7+seed*74.7)*43758.5453))[0]*2-1
    return (at(i,j)*(1-u)+at(i+1,j)*u)*(1-v)+(at(i,j+1)*(1-u)+at(i+1,j+1)*u)*v
def beyond(v,axis,at):
    """how far past the jagged line each point lies"""
    a,b=[v[:,k] for k in range(3) if k!=axis]; seed=round(at*10)
    return v[:,axis]-at+.05*noise(a,b,.23,seed)+.03*noise(a,b,.08,seed+1)
def refine(q,t,axis,at):
    """splits long edges near the line, always in both faces that share them, so that the line can be jagged"""
    for _ in range(8):
        f=beyond(q[:,:3],axis,at); near=np.abs(f)<.14
        e=np.stack([t,np.roll(t,-1,1)],2); a,b=e[...,0],e[...,1]
        split=(np.linalg.norm(q[a,:3]-q[b,:3],axis=2)>FINE)&(near[a]|near[b]|(f[a]*f[b]<0))
        if not split.any(): break
        key=np.sort(e[split],1); u,i=np.unique(key,axis=0,return_inverse=True); mid=np.full(t.shape,-1); mid[split]=len(q)+i.ravel()
        q=np.concatenate([q,(q[u[:,0]]+q[u[:,1]])/2]); out=[]
        for (A,B,C),(ab,bc,ca) in zip(t.tolist(),mid.tolist()):
            n=(ab>=0)+(bc>=0)+(ca>=0)
            if n==0: out.append((A,B,C)); continue
            if n==3: out+=[(A,ab,ca),(ab,B,bc),(ca,bc,C),(ab,bc,ca)]; continue
            while (ab<0 or (n==2 and bc<0)): A,B,C,ab,bc,ca=B,C,A,bc,ca,ab      # turned so that the split edges come first
            out+=[(A,ab,C),(ab,B,C)] if n==1 else [(ab,B,bc),(A,ab,bc),(A,bc,C)]
        t=np.array(out)
    return q,t
def split(q,t,axis,at,jagged=True):
    """the faces below and above the line, and the line itself as pairs of points, below's faces on the same side of each"""
    f=beyond(q[:,:3],axis,at) if jagged else q[:,axis]-at; f[np.abs(f)<1e-5]=1e-5; up=f>0; n=up[t].sum(1); low,high=[t[n==0]],[t[n==3]]; new=[]; line=[]; known={}
    def cross(a,b):
        k=(min(a,b),max(a,b))
        if k not in known:
            a,b=k; w=f[a]/(f[a]-f[b]); known[k]=len(q)+len(new); new.append(q[a]+(q[b]-q[a])*w)
        return known[k]
    lo,hi=[],[]
    for T in t[(n==1)|(n==2)].tolist():
        one=int(up[T].sum()==1); k=[i for i in range(3) if up[T[i]]==bool(one)][0]; A,B,C=T[k],T[(k+1)%3],T[(k+2)%3]; p,r=cross(A,B),cross(A,C)
        tip,rest=[(A,p,r)],[(p,B,C),(p,C,r)]
        (hi if one else lo).extend(tip); (lo if one else hi).extend(rest); line.append((p,r))
    q=np.concatenate([q,new]) if new else q; join=lambda whole,cut: np.concatenate(whole+([np.array(cut)] if cut else [])).astype(int)
    return q,join(low,lo),join(high,hi),np.array(line,int).reshape(-1,2)
def rings(p,line,axis):
    """the cut's outlines as closed rings of points. The mod's shapes have gaps, which a straight edge closes."""
    keep=[k for k in range(3) if k!=axis]; key=np.round(p[line.ravel()],4); u,i=np.unique(key,axis=0,return_inverse=True); e=i.ravel().reshape(-1,2); next_={}
    for a,b in e.tolist():
        if a!=b: next_.setdefault(a,set()).add(b); next_.setdefault(b,set()).add(a)
    paths=[]
    while next_:
        a=min(next_,key=lambda k:(len(next_[k])%2==0,k)); path=[a]
        while a in next_:
            b=next_[a].pop(); next_[b].discard(a)
            for k in (a,b):
                if not next_[k]: del next_[k]
            path.append(b); a=b
        paths.append(path)
    # a hull that is open at the side leaves its top and its bottom: the nearest ends of two lines join, and the last line's own ends
    closed=[k for k in paths if k[0]==k[-1]]; open_=[k for k in paths if k[0]!=k[-1]]
    while len(open_)>1:
        _,i,j,a,b=min((np.linalg.norm(u[k[a]]-u[o[b]]),i,j,a,b) for i,k in enumerate(open_) for j,o in enumerate(open_[:i]) for a in (0,-1) for b in (0,-1))
        k,o=open_.pop(i),open_.pop(j); open_.append((k if a else k[::-1])+(o[::-1] if b else o))
    closed+=[k+[k[0]] for k in open_]
    return [u[k[:-1]] for k in closed if len(k)>3],keep
def oriented(v,n,t):
    """turns faces so that they are drawn from the side their normal is on: clockwise, as Unity wants"""
    g=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); t=t.copy(); w=(g*n[t[:,0]]).sum(1)<0; t[w]=t[w][:,::-1]; return t
def torn(p,line,axis,at,side,seed):
    """what one sees inside a piece's open end: the skin's inner side, a bulkhead a hand's breadth in, and the stumps of its beams"""
    loops,keep=rings(p,line,axis); V,N_,U_,T=[],[],[],[]; count=0
    def add(v,n,uv,t):
        nonlocal count
        V.append(v); N_.append(n); U_.append(uv); T.append(t+count); count+=len(v)
    shapes=[]
    for r in loops:
        s=shapely.make_valid(Polygon(r[:,keep])); shapes+=[g for g in getattr(s,'geoms',[s]) if g.geom_type=='Polygon' and g.area>2e-4]
    whole=Polygon()
    for s in sorted(shapes,key=lambda s:-s.area): whole=whole.symmetric_difference(s) if whole.contains(s.representative_point()) else whole.union(s)
    facing=np.zeros(3); facing[axis]=-side; back=at+side*DEEP; rng=np.random.default_rng(seed); area=0.
    for s in getattr(whole,'geoms',[whole]):
        if s.geom_type!='Polygon' or s.area<2e-3: continue
        s=s.buffer(-.004).simplify(.003)
        for g in getattr(s,'geoms',[s]):
            if g.is_empty or g.area<1e-3: continue
            area+=g.area; ringsof=[np.array(k.coords)[:-1] for k in [g.exterior,*g.interiors]]; flat=np.concatenate(ringsof); t=np.array(mapbox_earcut.triangulate_float64(flat,np.cumsum([len(k) for k in ringsof]))).reshape(-1,3).astype(int)
            v=np.zeros((len(flat),3)); v[:,keep]=flat; v[:,axis]=back; n=np.tile(facing,(len(v),1)); add(v,n,flat/TILE,oriented(v,n,t))
            for k,ring in enumerate(ringsof):
                m=len(ring); nxt=np.roll(ring,-1,0); d=nxt-ring; L=np.linalg.norm(d,axis=1); run=np.concatenate([[0],np.cumsum(L)])
                inward=np.stack([-d[:,1],d[:,0]],1)/np.maximum(L,1e-9)[:,None]; mid=(ring+nxt)/2+inward*1e-4
                inward[~shapely.contains_xy(g,mid)]*=-1
                a=np.zeros((m,3)); a[:,keep]=ring; a[:,axis]=0; a[:,axis]=-beyond(a,axis,0) if at==0 else at-beyond(np.insert(ring,axis,at,1),axis,at); b=a.copy(); b[:,axis]=back
                v=np.concatenate([a,np.roll(a,-1,0),b,np.roll(b,-1,0)]); n=np.zeros((m,3)); n[:,keep]=inward; n=np.tile(n,(4,1)); i=np.arange(m)
                uv=np.concatenate([np.stack([run[:-1],np.zeros(m)],1),np.stack([run[1:],np.zeros(m)],1),np.stack([run[:-1],np.full(m,DEEP)],1),np.stack([run[1:],np.full(m,DEEP)],1)])/TILE
                add(v,n,uv,oriented(v,n,np.concatenate([np.stack([i,i+m,i+2*m],1),np.stack([i+m,i+3*m,i+2*m],1)])))
            # beams run the length of a wing or hull; their broken ends stick out by different amounts
            x0,y0,x1,y1=g.bounds; tries=0; made=0; want=int(np.clip(g.area*14,2,10))
            while made<want and tries<200:
                tries+=1; w=rng.uniform(.012,.03,2); c=rng.uniform((x0,y0),(x1,y1))
                if not g.buffer(-.02).contains(shapely.box(*(c-w),*(c+w))): continue
                made+=1; out=rng.uniform(.04,.2); corners=np.array([[-1,-1],[1,-1],[1,1],[-1,1]])*w+c; tip=back-side*(DEEP+out*rng.uniform(.4,1.,4)-.05)
                for k in range(4):
                    l=(k+1)%4; v=np.zeros((4,3)); v[:,keep]=corners[[k,l,l,k]]; v[:,axis]=[back,back,tip[l],tip[k]]; o=(corners[k]+corners[l])/2-c; n=np.zeros((4,3)); n[:,keep]=o/np.linalg.norm(o)
                    add(v,n,np.array([[0,0],[.05,0],[.05,out],[0,out]])/TILE,oriented(v,n,np.array([[0,1,2],[0,2,3]])))
                v=np.zeros((4,3)); v[:,keep]=corners; v[:,axis]=tip; n=np.tile(facing,(4,1)); add(v,n,corners/TILE,oriented(v,n,np.array([[0,1,2],[0,2,3]])))
    if not V: return None
    u=np.concatenate(U_); return np.concatenate(V),np.concatenate(N_),u-np.floor(u.min(0)),np.concatenate(T),area
def openings(q,t,wanted):
    """closes what the mod left open where two shapes meet at the side, for wanted: the least length of the hole, and whether it faces outwards (1) or the middle (-1)"""
    u,i=np.unique(np.round(q[:,:3],4),axis=0,return_inverse=True); w=i.ravel()[t]; w=w[(w[:,0]!=w[:,1])&(w[:,1]!=w[:,2])&(w[:,2]!=w[:,0])]
    k,c=np.unique(np.sort(np.concatenate([w[:,[0,1]],w[:,[1,2]],w[:,[2,0]]]),1),axis=0,return_counts=True); edge=k[c==1]; made=[]
    for r in rings(u,edge,0)[0]:
        for least,way in wanted:
            if not least<np.ptp(r[:,2])<least*1.5 or np.ptp(r[:,0])>.95: continue
            n=np.tile([way*np.sign(r[:,0].mean()),0.,0.],(len(r),1)); f=np.array(mapbox_earcut.triangulate_float64(r[:,1:],np.array([len(r)]))).reshape(-1,3).astype(int)
            made.append((np.concatenate([r,n,r[:,1:]/TILE],1),oriented(r,n,f)))
    return made
def tidy(q,t):
    u,i=np.unique(t,return_inverse=True); q=q[u]; n=q[:,3:6]/np.maximum(np.linalg.norm(q[:,3:6],axis=1,keepdims=True),1e-9); return q[:,:3],n,q[:,6:8],i.reshape(-1,3)
def outside(name): return [x for x in O if x['path'].startswith('/Su25/Su25Exterior/') and x['path'].endswith('/'+name)][0]
def pieces():
    """(name, game part, wears the skin, points, normals, places on the sheet, faces). The insides of a part are one piece, named after it and the parts it hides behind."""
    round_={h['name']:h for h in hull.hull()}; r=[]; inside={}
    def close(part,others,v,n,uv,t):
        i=inside.setdefault(part,(set(),[])); i[0].update(others); i[1].append((v,n,uv,t))
    for name,h in round_.items():
        if name not in CUTS: r.append((name,'-',True,h['v'],h['n'],h['uv'],np.concatenate(h['tris'])))
    for number,name in enumerate([*CUTS,'HorizontalStabilizerLeft','HorizontalStabilizerRight']):
        stem=name.replace('Left','').replace('Right',''); s='L' if name.endswith('Left') else 'R'; axis,ats,parts=CUTS.get(name,(2,(),('hstab_'+s,)))
        x=outside(name); h=round_.get(name,x); m=x['m']; v=h['v']@m[:3,:3].T+m[:3,3]; n=h['n']@np.linalg.inv(m[:3,:3]); t=np.concatenate(h['tris'])
        if np.linalg.det(m[:3,:3])<0: t=t[:,::-1]
        q=np.concatenate([v,n,h['uv']],1); holes=openings(q,t,OPEN.get(stem,())); beside=BESIDE.get(stem,lambda s:())(s)
        for k,at in enumerate(ats):
            q,t=refine(q,t,axis,at); q,low,t,line=split(q,t,axis,at); rest=[]
            for part,other,side in ((parts[k],parts[k+1],-1),(parts[k+1],parts[k],1)):
                end=torn(q[:,:3],line,axis,at,side,number*10+k) if name!='AntennasFuselage' else None
                if end: close(part,(other,),*end[:4]); print('%-13s from %-11s %.2f square metres'%(part or 'the middle',other or 'the middle',end[4]))
            for hq,ht in holes:
                hq,hl,hu,_=split(hq,ht,axis,at,False); rest.append((hq,hu))
                if len(hl): close(parts[k],beside,*tidy(hq,hl))
            holes=rest
            if len(low): r.append((name+'|'+parts[k],parts[k],True,*tidy(q,low)))
        for hq,ht in holes:
            if len(ht): close(parts[-1],beside,*tidy(hq,ht))
        if ats and len(t): r.append((name+'|'+parts[-1],parts[-1],True,*tidy(q,t)))
    for part,(others,list_) in inside.items():
        at=np.cumsum([0]+[len(x[0]) for x in list_]); v,n,uv=[np.concatenate([x[k] for x in list_]) for k in range(3)]
        r.append(('Inside|'+','.join(sorted(others-{part})),part,False,v,n,uv-np.floor(uv.min(0)),np.concatenate([x[3]+a for x,a in zip(list_,at)])))
    return r
def metal(size=256):
    """a picture of the inside: primer, frames, rivets and soot"""
    y,x=np.mgrid[0:size,0:size]/size; wrap=lambda c,s: noise(x,y,c,s)*np.minimum(1,np.minimum(np.minimum(x,1-x),np.minimum(y,1-y))*8)
    c=np.array([.30,.31,.22])*np.ones((size,size,1)); lines=lambda a,n,w: np.abs((a*n)%1-.5)<w
    frame=lines(x,3,.07)|lines(y,2,.05); edge=(lines(x,3,.10)|lines(y,2,.07))&~frame; hole=((((x*3)%1-0.)**2+(((y*2)%1-0.)/1.5)**2)<.05); rivet=frame&((x*24%1-.5)**2+(y*24%1-.5)**2<.06)
    c[frame]*=1.3; c[edge]*=.45; c[hole]*=.25; c[rivet]*=.6
    soot=np.clip(.55+.3*wrap(1/4,3)+.2*wrap(1/16,5),.15,1); c*=soot[...,None]; bare=wrap(1/12,8)>.72; c[bare]=.35
    return Image.fromarray(np.uint8(np.dstack([np.clip(c,0,1)*255,np.full((size,size),255)])),'RGBA')
if __name__=='__main__':
    p=pieces(); print(len(p),'shapes',sum(len(x[6]) for x in p),'faces',sum(len(x[3]) for x in p),'points'); to=lambda n: os.path.join(sys.argv[1],n)
    pack.write(to('hull.bin'),models(p)); pack.write(to('torn.bin'),picture(metal()))
