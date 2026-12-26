"""Packs the shapes, movement and pictures for the plugin: python3 export.py <folder of the .bin files> [shapes,paint,relief,gloss,gear]"""
import os,struct,sys
import numpy as np
from PIL import Image
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../courier-fixes/model'))
import etcpak
import pack
from newgear import *
import hull,pickle
def picture(image):
    """as pack.texture does, but BC7, which keeps smooth paint free of coloured blocks"""
    d=b''; w=image.width; image=image.transpose(Image.FLIP_TOP_BOTTOM)
    while w>=1:
        a=np.asarray(image if w==image.width else image.resize((w,w),Image.BOX)); a=a if w>=4 else np.tile(a[:1,:1],(4,4,1))
        d+=etcpak.compress_bc7(np.ascontiguousarray(a).tobytes(),max(w,4),max(w,4),None); w//=2
    return struct.pack('<BHI',7,image.width,len(d))+d
def text(s): return struct.pack('<B',len(s))+s.encode()
def models(made):
    d=struct.pack('<B',len(made))
    for name,part,skin,v,n,uv,t in made:
        q,first,i=np.unique(np.round(np.concatenate([v,n,uv],1),6),axis=0,return_index=True,return_inverse=True); q=np.concatenate([v,n,uv],1)[first]; t=i.ravel()[t]; assert len(q)<65536,name
        bad=(t[:,0]==t[:,1])|(t[:,1]==t[:,2])|(t[:,0]==t[:,2]); t=t[~bad]
        d+=text(name)+text(part)+struct.pack('<?H',skin,len(q))+q.astype('<f4').tobytes()+struct.pack('<i',t.size)+t.astype('<u2').tobytes()
    return d
def lying(a,b,at):
    """from the aircraft's axes into a rod's own: z along it, starting at a or ending at b. GearPose.Along is the same"""
    z=(b-a)/np.linalg.norm(b-a); y=np.cross(z,(1,0,0)); y/=np.linalg.norm(y); F=np.stack([np.cross(y,z),y,z],1); return F,(a if at=='a' else b)
RODS={'ramBody':(RA,RB,'a'),'ramRod':(RA,RB,'b'),'link1':(L0,J0,'a'),'link2':(B0,J0,'a'),'jack':(F0,J0,'a'),'noseRodTop':(NA,NB,'a'),'noseRodLow':(NA,NB,'b'),'damperRod':(DA,DB,'a'),'damperTube':(DA,DB,'b'),'noseShock':(SA,SB,'a'),'noseStay':(FA,FB,'a')}
def gear():
    r=[]
    def add(name,part,skin,v,n,uv,t):
        while any(q[0]==name for q in r): name='2 '+name
        if part in RODS: F,o=lying(*RODS[part]); v=(v-o)@F; n=n@F
        r.append((name,part,skin,v,n,uv,t))
    for x in pickle.load(open(WORK+'sheet/gear_pc.pkl','rb')):
        side='N' if x['part'].startswith('nose') or x['name']=='BayNose' else 'B'; f=x['t'].ravel(); v,n,uv=x['v'][f],x['n'][f],x['luv'].reshape(-1,2); t=np.arange(len(f)).reshape(-1,3)
        add(x['name']+' '+x['part']+side,x['part'],False,v,n,uv,t)
    for x in pieces():
        if 'Door' not in x['part']: continue
        nose_='Nose' in x['part']; right=x['part'].endswith('Right'); part=x['part'] if nose_ else x['part'].replace('Left','').replace('Right',''); v,n,t=x['v'],x['n'],x['t']
        if right: v,n,t=v*[-1,1,1],n*[-1,1,1],t[:,::-1]              # the right side is drawn mirrored
        add(part+(' N' if nose_ else ' R' if right else ' L'),part,True,v,n,x['uv'],t)
    return r
def poses():
    """where points of each part are at 41 moments, for check/Check.cs to compare with GearPose.cs"""
    parts=['static','leg','arm','wheel','ramBody','ramRod','link1','link2','jack','GearDoorFrontLeft','GearDoorUpLeft','GearDoorBackLeft','noseLeg','noseArm','noseWheel','noseRodTop','noseRodLow','damperRod','damperTube','noseShock','noseStay','GearDoorNoseBack','GearDoorNoseFront']
    P=np.array([[0,0,0],[.7,-.4,.2],[-.3,.5,1.]]); d=struct.pack('<BB',len(parts),41)
    for p_ in parts:
        d+=text(p_ if 'Nose' in p_ else p_.replace('Left',''))
        for k in range(41):
            p,c=k/40,.05*(k%5); m=(main_left(p,c)|{k_:v for k_,v in nose(p,c).items() if k_!='static'})[p_]; q=P
            if p_ in RODS: F,o=lying(*RODS[p_]); q=P@F.T+o
            d+=struct.pack('<ff',p,c)+(q@m[:3,:3].T+m[:3,3]).astype('<f4').tobytes()
    return d
def main(out,which):
    os.makedirs(out,exist_ok=True); to=lambda n:os.path.join(out,n); D=WORK+'sheet/'; im=lambda n:Image.open(D+n).convert('RGBA')
    if 'shapes' in which:
        g=gear(); print(len(g),'gear shapes'); pack.write(to('gear.bin'),models(g)); pack.write(to('keys.bin'),struct.pack('<i',len(KEYS))+KEYS.astype('<f4').tobytes()); open(to('poses.bin'),'wb').write(poses())
        pack.write(to('hull.bin'),models([(h['name'],'',True,h['v'],h['n'],h['uv'],np.concatenate(h['tris'])) for h in hull.hull()]))
    if 'paint' in which: pack.write(to('skin.bin'),picture(im('skin_b.png')))
    if 'relief' in which: pack.write(to('relief.bin'),pack.relief(im('skin_n.png')))
    if 'gloss' in which: pack.write(to('gloss.bin'),pack.texture(im('skin_m.png'),3))
    if 'gear' in which: pack.write(to('gear_paint.bin'),picture(im('gear_b.png'))); pack.write(to('gear_gloss.bin'),pack.texture(im('gear_m.png').resize((1024,1024),Image.BOX),3))
main(sys.argv[1],sys.argv[2].split(',') if len(sys.argv)>2 else ['shapes','paint','relief','gloss','gear'])
