from model import *
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
np.set_printoptions(precision=3,suppress=True)
P=pose(1.)
def comps(x):
    v=x['v']@P[x['path']][:3,:3].T+P[x['path']][:3,3]; t=np.concatenate(x['tris']); u,inv=np.unique(np.round(v,4),axis=0,return_inverse=True); inv=inv.ravel(); q=inv[t]
    n,l=connected_components(coo_matrix((np.ones(len(q)*2),(np.r_[q[:,0],q[:,1]],np.r_[q[:,1],q[:,2]])),(len(u),len(u))),False); return v,t,l[inv]
if __name__=='__main__':
    for n in 'StrutUpLeft StrutUpFrontLeft StrutDownLeft StrutDown1Left StrutDown2Left StrutFrontLeft StrutMiddle1Left StrutMiddle2Left LeverUpLeft WheelShaftLeft NoseStrutMain NoseStrutUp1 NoseStrutUp2 NoseStrutDown FenderCarrier Fender WheelShaft WheelShaftStrut GearBoxLeft GearBoxNose GearDoorNoseFront'.split():
        x=[x for x in O if x['path'].startswith('/Su25/') and x['path'].split('/')[-1]==n][0]; v,t,l=comps(x); print(n,len(t))
        for i in range(l.max()+1):
            q=v[l==i]; print('   ',i,(l[t[:,0]]==i).sum(),q.min(0),q.max(0),'c',(q.min(0)+q.max(0))/2)
