"""Cuts the outside into the pieces that come off with the game's parts, along jagged lines, and closes the open ends.

A piece is written in the aircraft's axes. Both sides of a cut share its line and its shading, so nothing shows until they part.
    python3 cut.py <folder of the .bin files>    writes hull.bin and torn.bin"""
import sys
import mapbox_earcut
import hull
from forms import *
from model import *
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../../../tools/breakup'))
from cutting import *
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
if __name__=='__main__':
    p=pieces(); print(len(p),'shapes',sum(len(x[6]) for x in p),'faces',sum(len(x[3]) for x in p),'points'); to=lambda n: os.path.join(sys.argv[1],n)
    pack.write(to('hull.bin'),models(p)); pack.write(to('torn.bin'),picture(metal()))
