"""Puts the B-1B's parts in place: python b1geo.py [wing sweep in degrees, 15 to 67.5]"""
import os
WORK=os.environ['LOOKS_WORK']
import pickle,sys,math
import numpy as np
def rot(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
MAT={'B1B_Exterior':'B1b_skin','B1B_Exterior_NoDamage':'B1b_bare','B1B_Glass_3P':'glass'}
def geo(sweep=15.):
    acts=pickle.load(open(WORK+'/b1b/acts.pkl','rb')); out=[]; k=(sweep-15)/52.5
    for an in('B1B_Airframe','B1B_Gear','B1B_Hatches'):
        A=acts[an]; M=[]; clip={b[0]:b for b in A['clips'].get('GloveSeals_Sweep',[])}
        for i,(n,pa,p,q,s) in enumerate(A['pivots']):
            m=np.eye(4); r=rot(q)
            if i in clip: r=rot(clip[i][2][round(k*50)])
            if n in('WingPivot_L','WingPivot_R'): a=math.radians(sweep-15)*(-1 if n[-1]=='L' else 1); r=np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]])
            m[:3,:3]=r*s; m[:3,3]=p; M.append(M[pa]@m if pa>=0 else m)
        for p in A['parts']:
            if 'glass1p' in p['name'] or 'ladder' in p['name']: continue
            out.append(dict(group=an,path='/B1b/'+p['name'],v=p['v'].astype(float),n=p['n'].astype(float),uv=p['uv'].astype(float),tris=[p['t']],mats=[MAT.get(p['mat'],p['mat'])],m=M[p['parent']],active=True))
    return out
if __name__=='__main__': pickle.dump(geo(float(sys.argv[1]) if len(sys.argv)>1 else 15.),open(WORK+'/b1b/geo.pkl','wb'))
