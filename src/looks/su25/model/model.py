"""The mod's aircraft as extract.py read it, and where its own gear stood. Working files live in the folder SU25_WORK."""
import os,pickle,numpy as np
WORK=os.environ['SU25_WORK']+'/'
os.makedirs(WORK+'sheet',exist_ok=True); os.makedirs(WORK+'out',exist_ok=True)
N,O=pickle.load(open(WORK+'su25.pkl','rb'))
B={n['id']:n for n in N}
MB={x['path']:x for x in O}
def rx(d):
    a=np.radians(d);m=np.eye(4);c,s=np.cos(a),np.sin(a);m[1:3,1:3]=[[c,-s],[s,c]];return m
def ev(txt,t):
    k=[tuple(map(float,p.split(','))) for p in txt.split(';')]
    return float(np.interp(t,[a for a,_ in k],[b for _,b in k]))
def pose(ext,comp=0.,curve=None,hide=True):
    """world matrices of the gear nodes; ext 1 = down"""
    W={}
    def w(i):
        if i not in W:
            n=B.get(i)
            if n is None: return np.eye(4)
            l=n['local']; d=n['path'].split('/')[-1].split('|')
            if d[0]=='Su25GearCurve': l=l@rx((curve or (lambda name,g,c,t:ev(c,t)))(d[-1],d[1],d[2],ext))
            if d[0]=='Su25GearCompression': l=l@rx(ev(d[2],comp))
            W[i]=w(n['parent'])@l
        return W[i]
    return {n['path']:w(n['id']) for n in N if n['path'].startswith('/Su25/')}
def items(ext=1.,comp=0.,curve=None):
    P=pose(ext,comp,curve); out=[]
    for x in O:
        if not x['path'].startswith('/Su25/') or not(x['active'] and x['enabled']): continue
        if ext<=.001 and 'Su25GearVisible' in x['path']: continue
        out.append(dict(x,m=P[x['path']]))
    return out
