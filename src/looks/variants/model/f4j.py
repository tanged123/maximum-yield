"""The F-4J's navy paint: python3 f4j.py <data/f4j>. Reads f4e.pkl, its airframe as one object 'f4e_phantom' beside the surfaces that move, and the sheets f4e_lines.png
and f4e_grey.png from WORK. The nose is bent as in f4j/Nose.cs, because the paint is given in metres on the finished aircraft."""
import sys,pickle
from common import *
S=2048; objects=pickle.load(open(WORK+'f4e.pkl','rb'))
def bend(v):
    z=v[:,2]; A,B,E=5.75,9.45,8.62; k=(z>A)&(abs(v[:,0])<.75)&~((v[:,1]>.95)&(z<6.3)); zz=np.minimum(A+(z-A)*(E-A)/(B-A),E)
    R=np.interp(zz,[5.75,6.2,6.7,7.2,7.6,8.0,8.3,8.457,8.5,8.58,8.62],[.64,.625,.60,.55,.475,.365,.262,.185,.155,.082,.0]); middle=np.interp(zz,[5.75,6.4,7.2,8.62],[.28,.16,.06,-.03]); taller=np.interp(zz,[5.75,6.2,6.7,7.2,8.62],[1.,1.,1.02,1.,1.])
    d=v[:,1]-np.interp(z,[5.75,7.2,9.,9.25,9.41,9.75,10.06],[.3,.06,.007,-.015,-.04,-.078,-.11]); a=np.arctan2(d,v[:,0]); W=np.stack([R*np.cos(a),middle+R*1.03*taller*np.sin(a),zz],1); s=np.clip((z-A)/.75,0,1); s=(s*s*(3-2*s))[:,None]
    N=np.c_[v[:,:2],zz]; q=np.where(k[:,None],mix(N,W,s),v); inner=k&(np.hypot(v[:,0],d)<.55*np.interp(z,[5.75,8.3,9.45],[.6,.48,.05]))&(z<9.)
    q[inner]=np.c_[v[inner,0]*.8,np.interp(zz[inner],[5.75,8.62],[.28,-.03])+d[inner]*.55,zz[inner]]; return q
if __name__=='__main__':
    for x in objects:
        if x['mesh']!='f4e_phantom': continue
        x['v']=bend(x['v']); t=np.concatenate(x['tris']); k=np.unique(x['v'].round(4),axis=0,return_inverse=True)[1].ravel(); f=np.cross(x['v'][t[:,1]]-x['v'][t[:,0]],x['v'][t[:,2]]-x['v'][t[:,0]]); n=np.zeros((k.max()+1,3))
        for i in range(3): np.add.at(n,k[t[:,i]],f)
        x['n']=np.where((x['v'][:,2]>5.65)[:,None],n[k]/np.maximum(np.linalg.norm(n[k],axis=1,keepdims=True),1e-9),x['n'])
    pos,nor,hit=maps(objects,['skin'],S); old=sheet('f4e_grey.png',S); X,Y,Z=[pos[...,i] for i in range(3)]; up=nor[...,1]; n=noise(pos,2.2,3)
    top,low,blue,dark=rgb(.545,.57,.58),rgb(.80,.81,.80),rgb(.10,.17,.29),rgb(.075,.08,.085)
    body=mix(low,top,step(Y-np.interp(Z,[-9,-4,2,6,9],[.95,.42,.30,.02,-.3])+n*.02,-.015,.015)); c=np.where(((abs(X)>1.25)&(Y<.45))[...,None],mix(low,top,step(up,-.05,.05)),body)
    c=np.where(((abs(X)>1.2)&(Y<.3)&(Z<-2.25)&(up>0))[...,None],low*.97,c)                                                  # flaps and ailerons were white above
    fin=(abs(X)<.3)&(Y>1.62)&(Z<-4); c=np.where(fin[...,None],low*.97,c); c=np.where((fin&((Y>2.95)|(Y>2.80)&(Y<2.87)))[...,None],blue,c)
    c=mix(c,dark*1.1,step(Z,5.48,5.53)*step(Y,.1,.12)*step(np.interp(Z,[5.5,6.6,7.5],[.40,.40,.36])-abs(X),-.004,.004)); c=mix(c,dark,step(Z,7.49,7.55))       # the radome, and the patch against glare
    metal=(Z<-4.4)&(Y<.95)&(abs(X)<1.35)&(Y>-.5)&(Y<np.interp(Z,[-9,-7,-4.4],[1.2,.55,.15])); c=np.where(metal[...,None],mix(rgb(.33,.32,.31),rgb(.45,.44,.42),step(n,-.4,.4)),c)
    tail=(abs(X)>.42)&(abs(X)<2.7)&(Z<-6.35)&(Y<1.35); c=np.where(tail[...,None],mix(rgb(.42,.41,.40),low*.97,step(abs(X)+Z*.35+2.1,.55,.6)),c)
    c=c*(1+n*.02)[...,None]*lines('f4e_lines.png',S); c[~hit]=old[~hit]; write(sys.argv[1],'navy',c)
