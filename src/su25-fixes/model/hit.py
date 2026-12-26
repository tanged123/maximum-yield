"""real triangle against triangle: which parts go through each other at each moment"""
from newgear import *
import bpy
from mathutils.bvhtree import BVHTree
import sys,collections
def tree(v,t): return BVHTree.FromPolygons(v.tolist(),t.tolist(),epsilon=0.)
st={}
P1=pose(1.)
for n in('EngineLeft','Fuselage','WingLeft','Pylon5Left'):
    x=[x for x in O if x['path'].startswith('/Su25/') and x['path'].split('/')[-1]==n][0]; m=P1[x['path']]; st[n]=(x['v']@m[:3,:3].T+m[:3,3],np.concatenate(x['tris']))
ST={n:tree(*a) for n,a in st.items()}
for x in pieces():
    if x['name'].startswith('Bay'): ST[x['name']]=tree(x['v'],x['t'])
def report(ps,verbose=True,comp=0.):
    tot=0
    for p in ps:
        g=[(x['part'],x['name'],tree(v,t),v,t) for x,v,t,s in moved(p,comp,right=False)]; r=collections.Counter()
        door=[a for a in g if 'Door' in a[0]]; mov=[a for a in g if 'Door' not in a[0] and a[0]!='static']
        for a in mov:
            for n,T in ST.items():
                k=len(a[2].overlap(T)); 
                if k: r[a[0]+'/'+a[1]+' x '+n]+=k
            for b in door:
                k=len(a[2].overlap(b[2]))
                if k: r[a[0]+'/'+a[1]+' x '+b[0]]+=k
        for b in door:
            for n,T in ST.items():
                k=len(b[2].overlap(T))
                if k: r[b[0]+' x '+n]+=k
        tot+=sum(r.values()); 
        r={k:v for k,v in r.items() if not k.startswith('GearDoor')}
        if verbose and r: print(round(p,3),comp,dict(r))
    return tot
if __name__=='__main__':
    report(np.linspace(0,1,81))
    for c in np.arange(.025,.51,.025): report([0.],comp=c)            # on the ground, up to where the game breaks the leg off
