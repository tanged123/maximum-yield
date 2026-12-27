"""The aircraft as extract.py read it from the mod: its parts, where they stand, and which faces look outwards."""
import os,pickle,re
import numpy as np
WORK=os.environ['P220_WORK']
O=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].startswith('/P220Primrose') and x['active'] and len(x['v']) and not re.search('colmesh|fanblur|_lod1',x['path'])]
G=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].startswith('/P220_GlobalEye')]
LASER=[x for x in pickle.load(open(WORK+'/geo.pkl','rb')) if x['path'].endswith('/laser_housing')]   # hangs under the tail, on a spot of its own
FRONT_ONLY=False                                        # for pictures: they would show both sides of the mod's double faces at once
def world(x): return x['v']@x['m'][:3,:3].T+x['m'][:3,3]
def nrm(x):
    n=x['n']@np.linalg.inv(x['m'][:3,:3]); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
def outer(x):
    global _F
    try: _F
    except NameError: _F=pickle.load(open(WORK+'/front.pkl','rb'))
    f=_F.get(x['path']) or [np.ones(len(t),bool) for t in x['tris']]
    if '/belly_A' in x['path'] and f[0].any() and not f[0].all():   # slivers around the wheel wells are too thin for front.py to judge
        t=x['tris'][0]; y=x['n'][t].mean(1)[:,1]; f=[np.where((abs(y)>.3)&(x['v'][t][:,:,1].max(1)<-.4),y<0,f[0])]
    return f

def new_shapes():
    """Puts our wheels and shapes on the aircraft, as the plugin does."""
    global FRONT_ONLY
    import shapes,wheels
    FRONT_ONLY=True; made=shapes.all_shapes()
    for x in list(O+G):
        n=x['path'].split('/')[-1]
        if n in wheels.WHEELS: p,nn,u,*t=wheels.axle(*wheels.WHEELS[n])
        elif n in made: p,nn,u,t=made[n]
        else: continue
        x.update(v=p,n=nn,uv=u,tris=t,path=x['path']+'_new')
        if n[:-1]=='belly_A':                               # the plugin hangs the seal under the belly in the leg's dark material
            p,nn,u,t=made['wheel_seal_'+n[-1]]; O.append(dict(x,v=p,n=nn,uv=u,tris=t,mats=['P220_dark'],path=x['path'][:-12]+'wheel_seal_'+n[-1]+'_new'))

def gear_up(part=1.):
    """Folds the landing gear away, as the game's LandingGear does with the numbers the mod gives it."""
    def turn(axis,deg):
        a=np.asarray(axis,float)/np.linalg.norm(axis); K=np.cross(np.eye(3),a); w=np.radians(deg); return np.eye(3)+np.sin(w)*K+(1-np.cos(w))*K@K
    def about(m,at,R):
        m=m.copy(); m[:3,3]=R@(m[:3,3]-at)+at; m[:3,:3]=R@m[:3,:3]; return m
    def look(m,to):
        m=m.copy(); f=to-m[:3,3]; f/=np.linalg.norm(f); r=np.cross([0,1,0],f); r/=np.linalg.norm(r); m[:3,:3]=np.stack([r,np.cross(f,r),f],1); return m
    name=lambda x: x['path'].split('/')[-1].removesuffix('_new')
    m={name(x):x['m'] for x in O}
    for side,hinge,axis,deg in(('R','gear_R',(0,0,-1),80),('L','gear_L',(0,0,-1),-80),('F','gear_F_sprung',(1,0,0),-105)):
        at=next(x for x in O if name(x)==hinge)['m'][:3,3].copy(); R=turn(axis,deg*part)
        for x in O:
            if f'/gear_hinge_{side}/' in x['path']: x['m']=about(x['m'],at,R)
        if side=='F': continue
        now={name(x):x for x in O}
        up,low=now[f'gearSideStayUpper_{side}_mesh'],now[f'gearSideStayLower_{side}_mesh']
        up['m'][:3,:3]=up['m'][:3,:3]@turn((1,0,0),(77.543 if side=='R' else -77.543)*part)
        low['m']=look(low['m'],up['m'][:3,:3]@[0,0,.6]+up['m'][:3,3])
        a,b=now.get(f'gearActuator_{side}_mesh'),now.get(f'gearActuatorRod_{side}_mesh')
        if a and b: pa,pb=a['m'][:3,3].copy(),b['m'][:3,3].copy(); a['m']=look(a['m'],pb); b['m']=look(b['m'],pa)
