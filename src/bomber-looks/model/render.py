import os
WORK=os.environ['LOOKS_WORK']
import bpy,math,os,sys,pickle,re
import numpy as np
from mathutils import Vector
U=lambda a:np.stack([a[...,0],a[...,2],a[...,1]],-1)
KEEP={'b1b':r'^/B1b','centurion':r'^/Centurion(/|$)','praetor':r'^/Praetor(/|$)'}
def parts(d):
    out=[]
    for x in pickle.load(open(f'{WORK}/{d}/geo.pkl','rb')):
        if x['path']=='/Centurion/Centurion': continue          # the hull of the bare model that lies in the same file; the aircraft's is /Centurion
        if re.search(KEEP[d],x['path']) and x['active'] and len(x['v']) and not re.search(r'lod1|colmesh|_shape|flightdeck_int|fanblur|_blur',x['path']) and set(x['mats'])!={'No Name'}: out.append(x)
    return out
def world(x): return x['v']@x['m'][:3,:3].T+x['m'][:3,3]
def nrm(x):
    n=x['n']@np.linalg.inv(x['m'][:3,:3]); return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
def twins(x):
    '''faces that lie on each other, one looking in and one out: moves each 3 mm to its own side, as the game shows them'''
    w=world(x); T=np.concatenate([t for t in x['tris']]) if x['tris'] else np.zeros((0,3),int)
    q=np.round(w*500).astype(np.int64)@np.array([73856093,19349663,83492791]); h=np.sort(q[T],1); _,inv,c=np.unique(h,axis=0,return_inverse=True,return_counts=True); two=(c[inv.reshape(-1)]>1)|('nacelle' in x['path'])
    if not two.any(): return dict(x,w=w)
    n=nrm(x); f=np.cross(w[T[:,1]]-w[T[:,0]],w[T[:,2]]-w[T[:,0]])*np.sign(np.linalg.det(x['m'][:3,:3])); f/=np.maximum(np.linalg.norm(f,axis=1),1e-12)[:,None]
    nv=len(w); W=[w];N=[x['n']];Uv=[x['uv']]; tris=[]; k=0
    for t in x['tris']:
        b=two[k:k+len(t)]; t=t.copy(); i=np.where(b)[0]; v=t[i].ravel(); W.append(w[v]+np.repeat(f[k+i],3,0)*.003); N.append(x['n'][v]); Uv.append(x['uv'][v] if x['uv'] is not None else np.zeros((len(v),2))); t[i]=np.arange(nv,nv+len(v)).reshape(-1,3); nv+=len(v); k+=len(t); tris.append(t)
    return dict(x,w=np.concatenate(W),n=np.concatenate(N),uv=np.concatenate(Uv) if x['uv'] is not None else None,tris=tris)
def build(d,base,normal=None,gloss=None,ao=None,xs=None,ag=True,extra=None,cbase=None):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils; addon_utils.enable('cycles',default_set=True)
    M={}
    def flat(name,c,r=.5,me=0.):
        m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']
        b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=me; M[name]=m; return m
    def skin(name,base,normal,gloss,ao,ag=ag):
        s=flat(name,(.5,.5,.5)); nt=s.node_tree;b=nt.nodes['Principled BSDF'];L=nt.links
        def tex(p,nc=False):
            n=nt.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(p); n.image.alpha_mode='CHANNEL_PACKED'
            if nc:n.image.colorspace_settings.name='Non-Color'
            return n
        c=tex(base).outputs[0]
        if ao:
            mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; L.new(c,mx.inputs[6]); L.new(tex(ao,True).outputs[0],mx.inputs[7]); c=mx.outputs[2]
        L.new(c,b.inputs['Base Color'])
        if normal:
            t=tex(normal,True); nm=nt.nodes.new('ShaderNodeNormalMap'); sp=nt.nodes.new('ShaderNodeSeparateColor'); co=nt.nodes.new('ShaderNodeCombineColor')
            L.new(t.outputs[0],sp.inputs[0]); L.new(t.outputs[1],co.inputs[0]) if ag else L.new(sp.outputs[0],co.inputs[0]); L.new(sp.outputs[1],co.inputs[1]); co.inputs[2].default_value=1; L.new(co.outputs[0],nm.inputs[1]); L.new(nm.outputs[0],b.inputs['Normal'])
        if gloss:
            t=tex(gloss,True); L.new(t.outputs[0],b.inputs['Metallic']); iv=nt.nodes.new('ShaderNodeMath'); iv.operation='SUBTRACT'; iv.inputs[0].default_value=1; L.new(t.outputs[1],iv.inputs[1]); L.new(iv.outputs[0],b.inputs['Roughness'])
    skin('SKIN',base,normal,gloss,ao)
    for k,v in (extra or {}).items(): skin(k,*v)
    if d=='praetor' and 'CSKIN' not in M: skin('CSKIN',*(cbase or modset('centurion',re.search('livery_(.*)[.]png',base)[1])))
    flat('mech',(.12,.12,.13),.35,.9); flat('dark',(.03,.03,.033),.6); flat('glass',(.01,.014,.018),.06); flat('gearm',(.25,.26,.27),.5); flat('other',(.06,.06,.065),.6); flat('lamp',(.8,.8,.8),.3)
    liner=[f'{WORK}/{d}/liner_{k}.png' for k in 'bnm']
    if os.path.exists(liner[0]): skin('liner',*liner,None,ag=True)          # bays and wheel wells, since Centurion 0.5.4 and Praetor 0.1.2
    skin('mech',WORK+'/centurion/mech_trim_b.png',None,WORK+'/centurion/mech_trim_m.png',None); skin('gearm',WORK+'/centurion/gear_trim_b.png',WORK+'/centurion/gear_trim_n.png',WORK+'/centurion/gear_trim_m.png',None)
    for m in list(M.values()):
        nt=m.node_tree; out=[n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'][0]; g=nt.nodes.new('ShaderNodeNewGeometry'); mx=nt.nodes.new('ShaderNodeMixShader'); tr=nt.nodes.new('ShaderNodeBsdfTransparent')
        nt.links.new(g.outputs['Backfacing'],mx.inputs[0]); nt.links.new(nt.nodes['Principled BSDF'].outputs[0],mx.inputs[1]); nt.links.new(tr.outputs[0],mx.inputs[2]); nt.links.new(mx.outputs[0],out.inputs[0])
    def key(m):
        if m in M: return m
        if m.startswith('B1'): return 'SKIN' if m in('B1b_skin','B1b_bare') else {'B1B_Nav_Red':'lamp','B1B_Nav_White':'lamp','B1B_Nav_Green':'lamp'}.get(m,'dark')
        if m=='ext-7504420875788453365': return 'mech'
        if m.endswith('_skin'): return 'CSKIN' if d=='praetor' and m.startswith('Cent') else 'SKIN'
        if 'liner' in m and 'liner' in M: return 'liner'
        for a,b in(('glass','glass'),('mech','mech'),('gear','gearm'),('core','dark'),('lens','glass'),('ext-7504420875788453365','mech'),('ext2484906114458838282','mech'),('ext-2982273975104367342','lamp'),('ext-3795882840189167136','lamp'),('ext3466027663449249530','glass')):
            if a in m: return b
        return 'other'
    for x in xs or parts(d):
        w=world(x); x=twins(x); w=x['w']; det=np.linalg.det(x['m'][:3,:3]); used=[(t,m) for t,m in zip(x['tris'],x['mats']) if len(t)]
        if not used: continue
        seen=set(); clean=[]
        for t,m in used:
            keep=[i for i,(a,b,c) in enumerate(t.tolist()) if a!=b and b!=c and a!=c and not ((q:=tuple(sorted((a,b,c)))) in seen or seen.add(q))]; clean.append((t[keep],m))
        used=[(t,m) for t,m in clean if len(t)]
        f=np.concatenate([t if det<0 else t[:,::-1] for t,_ in used]); me=bpy.data.meshes.new('m'); me.from_pydata(U(w).tolist(),[],f.tolist()); names=[];idx=[]
        for t,m in used:
            k=key(m)
            if k not in names: names.append(k); me.materials.append(M[k])
            idx+=[names.index(k)]*len(t)
        me.polygons.foreach_set('material_index',idx); li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li)
        if x['uv'] is not None: me.uv_layers.new(name='u').data.foreach_set('uv',x['uv'][li].astype('f4').ravel())
        me.shade_smooth(); me.normals_split_custom_set(U(nrm(x))[li].tolist())
        o=bpy.data.objects.new(x['path'].split('/')[-1],me); bpy.context.collection.objects.link(o)
    w=bpy.data.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True; T=w.node_tree; bg=T.nodes.get('Background') or T.nodes.new('ShaderNodeBackground')
    tc=T.nodes.new('ShaderNodeTexCoord');sp=T.nodes.new('ShaderNodeSeparateXYZ');cr=T.nodes.new('ShaderNodeValToRGB');N=T.links
    N.new(tc.outputs['Generated'],sp.inputs[0]);N.new(sp.outputs[2],cr.inputs[0]);N.new(cr.outputs[0],bg.inputs[0]); e=cr.color_ramp.elements;e[0].position=0;e[0].color=(.55,.66,.75,1);e[1].position=.5;e[1].color=(.13,.28,.58,1)
    out=[n for n in T.nodes if n.type=='OUTPUT_WORLD'] or [T.nodes.new('ShaderNodeOutputWorld')]; N.new(bg.outputs[0],out[0].inputs[0]); bg.inputs[1].default_value=.9
    l=bpy.data.lights.new('sun','SUN'); l.energy=3.6;l.angle=.01;o=bpy.data.objects.new('sun',l);o.rotation_euler=[math.radians(a) for a in(48,0,-60)];bpy.context.collection.objects.link(o)
    z={'b1b':-3.58,'centurion':-4.02,'praetor':-6.95}[d]; g=bpy.data.meshes.new('g'); g.from_pydata([(-600,-600,z),(600,-600,z),(600,600,z),(-600,600,z)],[],[(0,1,2,3)]); g.materials.append(flat('ground',(.4,.4,.38),.9)); bpy.context.collection.objects.link(bpy.data.objects.new('g',g))
S={'b1b':1.,'centurion':1.,'praetor':1.68}
VIEWS={'bd':((-11,12,3.4),(-1.8,7.5,1.2),34),'bc':((-11,3.2,12),(-1.8,1.2,5.5),34),'ba':((-7,7,16),(-1,1.5,8),40),'bb':((-9,5,13),(-1.5,.5,5),30),'b9':((-4,20.5,5),(-.2,16.5,1.8),36),'b1':((-20,30,5),(-1,3,0),42),'b2':((-14,32,.5),(0,12,.4),34),'b3':((-20,-32,7),(-1,-7,.5),42),'b4':((-14,20,30),(0,-1,0),62),'b5':((-9,-19,1.5),(-2.5,-9,-.5),40),'b6':((-7.5,24,2.6),(-.3,17.2,1),36),'b7':((-9,9,-2.3),(-3,-3,-1.2),45),'b8':((-9,5.5,2.8),(-3,-3,0),50),'door':((-11,-10,-1.2),(-4,-4.6,-2.4),36),'ring':((-7,23,-.6),(-1,18.8,-.8),36),'whole':((-34,33,7),(-2,-1.5,0),44),'nosewide':((-15,27,2.2),(-1,10,0),46),'chinlow':((-3.6,20.5,-3.6),(-.8,16.4,-1.7),38),'flarelow':((-9,-11,-3.4),(-1.5,-14.2,-1.2),40),'chin':((-6,23,-2.2),(-.6,15.6,-1),34),'teeth':((-13.5,-6.5,.6),(-7.2,-1.2,-.7),36),'cowl':((-13,12,4.5),(-7.2,3,.4),38),'flare':((-12,-15,-1.5),(-2.5,-13.6,.2),36),'face':((-9,24,.8),(-1,15.3,-.2),32),'hangar':((-24,27,3.5),(-2,-1,-.5),38),'front':((-10,30,1),(-2,8,0),45),'side':((-40,2,3),(0,-1,0),60),'top':((-14,18,30),(0,-1,0),60),'rear':((-20,-34,7),(0,-10,0),45),'nose':((-7.5,22,1.5),(-.5,16,-.5),42),'engine':((-14,13,-1),(-7,3,-.8),38),'spine':((-10,14,9),(-2,0,2),50),'tail':((-11,-27,5),(0,-17,1),45),'under':((-20,16,-3),(-2,2,-1),55),'gear':((-10,1,-2.7),(-3.6,-4,-2.8),40),'nozzle':((-15,-12,-1.5),(-7,-1,-.8),36),'cock':((-6,19.5,2.6),(0,15.3,.9),40),'belly':((-7,14,-3.9),(0,0,-2),70),'wing':((-26,-10,7),(-12,-1,1.5),50),'back':((-3,-30,9),(0,-8,2),50),'noseg':((-5,20.5,-2.8),(0,15,-2.8),40)}
def shot(d,view,path,w=int(os.environ.get('RW',1500)),h=int(int(os.environ.get('RW',1500))*.4667),n=10):
    s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=n;s.cycles.use_denoising=True;s.render.use_persistent_data=True;s.cycles.max_bounces=3;s.cycles.transparent_max_bounces=16;s.render.resolution_x=w;s.render.resolution_y=h
    s.view_settings.view_transform='AgX';s.view_settings.look='AgX - Medium High Contrast';s.view_settings.exposure=.35;s.render.image_settings.file_format='JPEG';s.render.image_settings.quality=92
    cam,at,fov=VIEWS[view] if isinstance(view,str) else view; k=S[d] if isinstance(view,str) else 1; c=bpy.data.cameras.new('c');c.angle=math.radians(fov);c.clip_end=2000;o=bpy.data.objects.new('c',c);bpy.context.collection.objects.link(o)
    cam=Vector(cam)*k;at=Vector(at)*k; o.location=cam;o.rotation_euler=(at-cam).to_track_quat('-Z','Y').to_euler();s.camera=o;s.render.filepath=path;bpy.ops.render.render(write_still=True)
def modset(d,liv):
    if d=='b1b' and liv in('dyess','dark','euro','white'): q=WORK+'/b1b/new/'; return q+liv+'.png',q+'n.png',q+'m.png',WORK+'/b1b/p_b01b_amb.png'
    if d=='b1b': q=WORK+'/b1b/p_b01b_'; return f'{WORK}/b1b/{liv}.png',q+'nor.png',q+'met.png',q+'amb.png'
    p={'centurion':'centurion','praetor':'mrb150'}[d]; q=f'{WORK}/{d}/{p}_'; return f'{q}livery_{liv}.png',q+'n.png',q+'m.png',q+'ao.png'
if __name__=='__main__':
    d,liv,vs=sys.argv[1:4]; build(d,*modset(d,liv),ag=d!='b1b'); os.makedirs(WORK+'/r',exist_ok=True)
    for v in vs.split(','): shot(d,v,f'{WORK}/r/old_{d}_{liv}_{v}.jpg')
