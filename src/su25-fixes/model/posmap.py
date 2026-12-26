"""Where on the aircraft each point of the 4096 skin sheet lies: position, normal, which part."""
from model import *
import numba as nb
S=4096; OUT=WORK+'sheet/'
@nb.njit(cache=True)
def ras(uv,p,n,part,pos,nor,pid,S):
    for i in range(len(uv)):
        x=uv[i,:,0]*S-.5; y=(1-uv[i,:,1])*S-.5; A=(x[1]-x[0])*(y[2]-y[0])-(x[2]-x[0])*(y[1]-y[0])
        if abs(A)<1e-9: continue
        for r in range(max(0,int(np.floor(y.min()))),min(S-1,int(np.ceil(y.max())))+1):
            for c in range(max(0,int(np.floor(x.min()))),min(S-1,int(np.ceil(x.max())))+1):
                b=((c-x[0])*(y[2]-y[0])-(x[2]-x[0])*(r-y[0]))/A; g=((x[1]-x[0])*(r-y[0])-(c-x[0])*(y[1]-y[0]))/A; a=1-b-g
                e=-.0005
                if a<e or b<e or g<e or pid[r,c]: continue
                for k in range(3): pos[r,c,k]=a*p[i,0,k]+b*p[i,1,k]+g*p[i,2,k]; nor[r,c,k]=a*n[i,0,k]+b*n[i,1,k]+g*n[i,2,k]
                pid[r,c]=part
def parts():
    P=pose(0.); P1=pose(1.); r=[]
    for x in O:
        shut=x['path'].split('/')[-1] in('Ladder','LadderExtract','Step') and x['path'].startswith('/Su25/Su25Ext')      # the ladder's covers, which the mod leaves out
        if not x['path'].startswith('/Su25/') or not(x['active'] and x['enabled'] or shut) or 'Su-25_material_0' not in x['mats']: continue
        n=x['path'].split('/')[-1]
        if 'Cockpit/' in x['path'] and 'Interior' in n: continue
        if 'GearVis' in x['path'] and 'GearDoor' not in n: continue
        if n.startswith(('GearBox','LeverUp')): continue
        r.append((n,x,(P if 'GearDoor' in n else P1)[x['path']],x['tris'][x['mats'].index('Su-25_material_0')]))
    return r
if __name__=='__main__':
    pos=np.zeros((S,S,3),'f4'); nor=np.zeros((S,S,3),'f4'); pid=np.zeros((S,S),'u1'); names=['']
    L=parts(); L.sort(key=lambda a:-len(a[3]))
    for n,x,m,t in L:
        v=x['v']@m[:3,:3].T+m[:3,3]; q=x['n']@np.linalg.inv(m[:3,:3]); q/=np.maximum(np.linalg.norm(q,axis=1,keepdims=True),1e-9); names.append(n)
        ras(x['uv'][t].astype('f8'),v[t].astype('f8'),q[t].astype('f8'),len(names)-1,pos,nor,pid,S)
    nor/=np.maximum(np.linalg.norm(nor,axis=2,keepdims=True),1e-9)
    np.save(OUT+'pos.npy',pos); np.save(OUT+'nor.npy',nor); np.save(OUT+'pid.npy',pid); open(OUT+'names.txt','w').write('\n'.join(names))
    # metres per texel, the worst direction
    du=np.linalg.norm(np.gradient(pos,axis=1),axis=2); dv=np.linalg.norm(np.gradient(pos,axis=0),axis=2); ok=pid>0
    for i,n in enumerate(names[1:],1):
        k=pid==i
        if k.sum()>3000: print(n,k.sum(),'mm/px',np.round(1000*np.percentile(np.maximum(du,dv)[k],[10,50,90]),1))
