"""Draws the aircraft to judge it without the game: render.py <0 gear down .. 1 up> <views, by comma> <name> [how far the wheels are pressed in, in metres]
As in the game, a face shows only from its lit side. SHADE=1 takes the sun away; AIR=1 takes the ground away; AO=<picture> lays baked shading over the skin; LIVERY=<picture> paints it."""
import bpy,math,sys,numpy as np
from mathutils import Vector
from model import *
U=lambda a:np.stack([a[...,0],a[...,2],a[...,1]],-1)
def tex(nt,path,nc=False):
    n=nt.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(path)
    if nc: n.image.colorspace_settings.name='Non-Color'
    return n
def one_sided(m):
    nt=m.node_tree; b=nt.nodes['Principled BSDF']; o=[n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'][0]; mix=nt.nodes.new('ShaderNodeMixShader'); g=nt.nodes.new('ShaderNodeNewGeometry'); L=nt.links
    L.new(g.outputs['Backfacing'],mix.inputs[0]); L.new(b.outputs[0],mix.inputs[1]); L.new(nt.nodes.new('ShaderNodeBsdfTransparent').outputs[0],mix.inputs[2]); L.new(mix.outputs[0],o.inputs[0])
def scene(its,base,normal=None,mask=None,ground=True,rough=.75,ao=None,sun=True,press=0.):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils; addon_utils.enable('cycles',default_set=True)
    M={}
    def flat(name,c,r=.6,me=0.):
        m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=me; M[name]=m; return m
    s=flat('skin',(.8,.8,.8),rough); nt=s.node_tree; b=nt.nodes['Principled BSDF']; L=nt.links; t=tex(nt,base)
    if ao:
        k=nt.nodes.new('ShaderNodeMixRGB'); k.blend_type='MULTIPLY'; k.inputs[0].default_value=1; L.new(t.outputs[0],k.inputs[1]); L.new(tex(nt,ao,True).outputs[0],k.inputs[2]); L.new(k.outputs[0],b.inputs['Base Color'])
    else: L.new(t.outputs[0],b.inputs['Base Color'])
    one_sided(s)
    if normal:
        t=tex(nt,normal,True); nm=nt.nodes.new('ShaderNodeNormalMap'); L.new(t.outputs[0],nm.inputs[1]); L.new(nm.outputs[0],b.inputs['Normal'])
    if mask:
        t=tex(nt,mask,True); sp=nt.nodes.new('ShaderNodeSeparateColor'); L.new(t.outputs[0],sp.inputs[0]); L.new(sp.outputs[0],b.inputs['Metallic'])
        iv=nt.nodes.new('ShaderNodeInvert'); L.new(t.outputs[1],iv.inputs[1]); L.new(iv.outputs[0],b.inputs['Roughness'])
    flat('glass',(.03,.05,.05),.05); flat('other',(.15,.15,.15)); flat('red',(1,0,0)); flat('green',(0,1,0)); flat('Su25Dispenser',(.05,.07,.03),.8)
    if any(x['mats'][0]=='gear' for x in its):
        M['gear']=gear_mat()
    for x in its:
        w=x['v']@x['m'][:3,:3].T+x['m'][:3,3]; f=np.concatenate(x['tris']); 
        if np.linalg.det(x['m'][:3,:3])>0: f=f[:,::-1]
        me=bpy.data.meshes.new('m'); me.from_pydata(U(w).tolist(),[],f.tolist()); k=x['mats'][0]
        k='skin' if k=='Su-25_material_0' else 'glass' if k=='Su-25_material_5' or 'Glass' in k else 'Su25Dispenser' if 'Dispenser' in k else 'red' if k=='Su-25_material_1' else 'green' if k=='Su-25_material_2' else k if k in M else 'other'
        me.materials.append(M[k]); li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li)
        if x['uv'] is not None: me.uv_layers.new(name='u').data.foreach_set('uv',x['uv'][li].astype('f4').ravel())
        me.shade_smooth()
        if x['n'] is not None:
            n=x['n']@np.linalg.inv(x['m'][:3,:3]); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9); me.normals_split_custom_set(U(n)[li].tolist())
        o=bpy.data.objects.new(x['path'].split('/')[-1],me); bpy.context.collection.objects.link(o)
    w=bpy.data.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True; bg=w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground'); bg.inputs[0].default_value=(.36,.47,.62,1); bg.inputs[1].default_value=.8 if sun else .45
    ou=[n for n in w.node_tree.nodes if n.type=='OUTPUT_WORLD'] or [w.node_tree.nodes.new('ShaderNodeOutputWorld')]; w.node_tree.links.new(bg.outputs[0],ou[0].inputs[0])
    l=bpy.data.lights.new('sun','SUN'); l.energy=3.6 if sun else 0.; l.angle=.01; o=bpy.data.objects.new('sun',l); o.rotation_euler=[math.radians(a) for a in(48,0,-60)]; bpy.context.collection.objects.link(o)
    if ground:
        g=bpy.data.meshes.new('g'); z=-1.755+press; g.from_pydata([(-300,-300,z),(300,-300,z),(300,300,z),(-300,300,z)],[],[(0,1,2,3)]); g.materials.append(flat('ground',(.4,.4,.38),.9)); bpy.context.collection.objects.link(bpy.data.objects.new('g',g))
V={'q':((-9,13,2.2),(-.2,.6,0),46),'nose':((-4,9,.9),(0,4.8,.1),44),'under':((-6,6,-1.3),(0,.6,-.4),52),'gearL':((-4.2,2.8,-1.2),(-.9,-.1,-.8),40),'gearN':((-2.6,5,-1.1),(0,2.6,-.8),44),'below':((-.01,1.2,-9),(0,1.2,0),40),'top':((-9,-9,8),(0,-.8,0),52),'rear':((-7,-10,2.),(-.2,-2,.3),50),'front':((-.6,12,-.6),(0,0,-.3),32),'wheels':((-3.6,-2.6,-.9),(-1.0,-.4,-1.1),38),'inner':((.6,-2.2,-1.5),(-1.1,-.5,-1.15),40),'noseL':((-1.9,1.2,-1.2),(0,2.85,-1.15),34),'noseB':((1.4,1.3,-1.6),(0,2.9,-1.15),36),'user':((-3.2,-4.6,2.3),(-.2,1.6,.2),62),'airL':((-3.6,-3.2,-2.6),(-.5,.4,-.9),46),'stand':((-6.2,1.4,-1.1),(-.3,1.2,-1.0),46),'side':((-15,.5,1.2),(0,-.3,.4),56),'wing':((-6,3.5,3),(-3,-.6,.3),50)}
def shot(view,path,w=1500,h=800,n=12):
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=n; s.cycles.use_denoising=True; s.cycles.max_bounces=3; s.cycles.transparent_max_bounces=32; s.render.resolution_x=w; s.render.resolution_y=h
    s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.view_settings.exposure=.35; s.render.image_settings.file_format='JPEG'; s.render.image_settings.quality=92
    cam,at,fov=V[view]; c=bpy.data.cameras.new('c'); c.angle=math.radians(fov); o=bpy.data.objects.new('c',c); bpy.context.collection.objects.link(o); o.location=cam; o.rotation_euler=(Vector(at)-Vector(cam)).to_track_quat('-Z','Y').to_euler(); s.camera=o; s.render.filepath=path; bpy.ops.render.render(write_still=True)
import newgear,pickle
pc=pickle.load(open(WORK+'sheet/gear_pc.pkl','rb')); byn={}
for x in pc: byn.setdefault((x['part'],x['name'],len(x['v'])),x)
def gear_items(p,comp=0.):
    out=[]; A=newgear.moved(p,comp); keep=[x['v'] for x in newgear._pc]
    for x in newgear._pc: x['v']=x['v']+1e-3*x['n']
    B=newgear.moved(p,comp)
    for x,k in zip(newgear._pc,keep): x['v']=k
    for (x,v,t,s),(_,v2,_,_) in zip(A,B):
        nn=(v2-v)*1e3; nn/=np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-9)
        if 'Door' in x['part']: out.append(dict(path='/g/'+x['name'],v=v,uv=x['uv'],tris=[t],m=np.eye(4),mats=[x['mat']],n=nn)); continue
        q=byn[(x['part'],x['name'],len(x['v']))]; f=t.reshape(-1); luv=q['luv']; luv=luv[:,::-1] if s==1 else luv
        V=v[f]
        out.append(dict(path='/g/'+x['name'],v=V,uv=luv.reshape(-1,2),tris=[np.arange(len(f)).reshape(-1,3)],m=np.eye(4),mats=['gear'],n=nn[f]))
    return out
def gear_mat():
    m=bpy.data.materials.new('gear'); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; L=nt.links; D=WORK+'sheet/'
    L.new(tex(nt,D+'gear_b.png').outputs[0],b.inputs['Base Color']); t=tex(nt,D+'gear_m.png',True); L.new(t.outputs[0],b.inputs['Metallic']); iv=nt.nodes.new('ShaderNodeInvert'); L.new(t.outputs[1],iv.inputs[1]); L.new(iv.outputs[0],b.inputs['Roughness']); one_sided(m); return m

def static_items():
    import hull; H={h['name']:h for h in hull.hull()}; r=[dict(x) for x in newgear.items(0) if 'Su25GearNew' not in x['path']]+[dict(x) for x in O if x['path'].startswith('/Su25/Su25Ext') and x['path'].split('/')[-1] in('Ladder','LadderExtract','Step')]
    for x in r:
        h=H.get(x['path'].split('/')[-1])
        if h: x.update(v=h['v'],n=h['n'],uv=h['uv'],tris=h['tris'])
    return r
if __name__=='__main__':
    p=float(sys.argv[1]); D=WORK+'sheet/'; c=float(sys.argv[4]) if len(sys.argv)>4 else 0.; e=os.environ.get; scene(static_items()+gear_items(p,c),e('LIVERY') or D+'skin_b.png',D+'skin_n.png',D+'skin_m.png',ao=e('AO'),sun=not e('SHADE'),press=c,ground=not e('AIR'))
    for v in sys.argv[2].split(','): shot(v,WORK+'out/%s_%s.jpg'%(sys.argv[3],v),1500,800,12)
