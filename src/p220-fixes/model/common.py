"""The aircraft as extract.py read it from the mod: its parts, where they stand, and which faces look outwards."""
import os,pickle,re
import numpy as np
WORK=os.environ['P220_WORK']
O=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].startswith('/P220Primrose') and x['active'] and len(x['v']) and not re.search('colmesh|fanblur|_lod1',x['path'])]
G=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].startswith('/P220_GlobalEye')]
LASER=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].endswith('/laser_housing')]   # hangs under the tail, on a spot of its own
def world(x): return x['v']@x['m'][:3,:3].T+x['m'][:3,3]
def nrm(x):
    n=x['n']@np.linalg.inv(x['m'][:3,:3]); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
def outer(x):
    global _F
    try: _F
    except NameError: _F=pickle.load(open(WORK+'/front.pkl','rb'))
    return _F.get(x['path']) or [np.ones(len(t),bool) for t in x['tris']]

def new_shapes():
    """Puts our wheels and shapes on the aircraft, as the plugin does."""
    import shapes,wheels
    shapes.FRONT_ONLY=True; made=shapes.all_shapes()
    for x in O+G:
        n=x['path'].split('/')[-1]
        if n in wheels.WHEELS: p,nn,u,*t=wheels.axle(*wheels.WHEELS[n])
        elif n in made: p,nn,u,t=made[n]
        else: continue
        x.update(v=p,n=nn,uv=u,tris=t,path=x['path']+'_new')
