"""Pictures of the aircraft outside the game.

    python render.py <paint> <relief or -> <roughness or -> <start of the output names> <views, with commas> [up]

With "up" the landing gear is folded away, with "up=.5" halfway.
"""
import sys
import bpy,math,os
from mathutils import Vector
from common import *
U=lambda a: np.stack([a[...,0],a[...,2],a[...,1]],-1)
def tex(nt,path,noncolor=False):
    n=nt.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(path)
    if noncolor: n.image.colorspace_settings.name='Non-Color'
    return n
def build(base,normal,gloss,glossk=1.):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils; addon_utils.enable('cycles',default_set=True)
    M={}
    def flat(name,c,r=.5,me=0.):
        m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']
        b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=me; M[name]=m; return m
    s=flat('P220_skin',(.8,.8,.8)); nt=s.node_tree; b=nt.nodes['Principled BSDF']; L=nt.links
    L.new(tex(nt,base).outputs[0],b.inputs['Base Color'])
    if normal:
        t=tex(nt,normal,True); nm=nt.nodes.new('ShaderNodeNormalMap'); L.new(t.outputs[0],nm.inputs[1]); L.new(nm.outputs[0],b.inputs['Normal'])
    if gloss:
        t=tex(nt,gloss,True); L.new(t.outputs[0],b.inputs['Roughness'])
    flat('P220_dark',(.008,.009,.011)); flat('P220_metal',(.14,.15,.16),.35,.9); flat('P220_tyre',(.006,.006,.006),.8); flat('P220_white',(.8,.8,.8),.4); flat('P220_window',(.006,.008,.01),.1); flat('P220_bay',(.3,.31,.32),.7); flat('P220_lining',(.5,.5,.5),.7)
    flat('glass',(.02,.03,.03),.05); flat('other',(.12,.12,.12),.6)
    for m in [v for k,v in M.items() if k!='P220_skin']:
        nt=m.node_tree; out=[n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'][0]; g=nt.nodes.new('ShaderNodeNewGeometry'); mx=nt.nodes.new('ShaderNodeMixShader'); tr=nt.nodes.new('ShaderNodeBsdfTransparent')
        nt.links.new(g.outputs['Backfacing'],mx.inputs[0]); nt.links.new(nt.nodes['Principled BSDF'].outputs[0],mx.inputs[1]); nt.links.new(tr.outputs[0],mx.inputs[2]); nt.links.new(mx.outputs[0],out.inputs[0])
    def add(x,off=(0,0,0)):
        w=world(x)+np.array(off); used=[(t[k],m) for t,k,m in zip(x['tris'],outer(x),x['mats']) if k.any()]
        if not used: return
        det=np.linalg.det(x['m'][:3,:3])
        f=np.concatenate([t if det<0 else t[:,::-1] for t,_ in used])
        me=bpy.data.meshes.new('m'); me.from_pydata(U(w).tolist(),[],f.tolist())
        names=[]; idx=[]
        for t,m in used:
            k='glass' if 'canopy' in x['path'] or 'glass' in x['path'].lower() else m if m in M else 'other'
            if k not in names: names.append(k); me.materials.append(M[k])
            idx+= [names.index(k)]*len(t)
        me.polygons.foreach_set('material_index',idx)
        li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li)
        if x['uv'] is not None:
            me.uv_layers.new(name='u').data.foreach_set('uv',x['uv'][li].astype('f4').ravel())
        me.shade_smooth()
        if x['n'] is not None: me.normals_split_custom_set(U(nrm(x))[li].tolist())
        o=bpy.data.objects.new(x['path'].split('/')[-1],me); bpy.context.collection.objects.link(o)
    for x in O: add(x)
    for x in G: add(x,(0,1.95,2.2))
    w=bpy.data.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True; bg=w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground')
    tc=w.node_tree.nodes.new('ShaderNodeTexCoord'); sp=w.node_tree.nodes.new('ShaderNodeSeparateXYZ'); cr=w.node_tree.nodes.new('ShaderNodeValToRGB')
    N=w.node_tree.links; N.new(tc.outputs['Generated'],sp.inputs[0]); N.new(sp.outputs[2],cr.inputs[0]); N.new(cr.outputs[0],bg.inputs[0])
    e=cr.color_ramp.elements; e[0].position=0.0; e[0].color=(.55,.66,.75,1); e[1].position=.5; e[1].color=(.13,.28,.58,1)
    out=[n for n in w.node_tree.nodes if n.type=='OUTPUT_WORLD'] or [w.node_tree.nodes.new('ShaderNodeOutputWorld')]; N.new(bg.outputs[0],out[0].inputs[0]); bg.inputs[1].default_value=.9
    l=bpy.data.lights.new('sun','SUN'); l.energy=3.6; l.angle=.01; o=bpy.data.objects.new('sun',l); o.rotation_euler=[math.radians(a) for a in(48,0,-60)]; bpy.context.collection.objects.link(o)
    g=bpy.data.meshes.new('g'); z=-3.8-9*(any(k[:2]=='up' for k in sys.argv)); g.from_pydata([(-300,-300,z),(300,-300,z),(300,300,z),(-300,300,z)],[],[(0,1,2,3)]); g.materials.append(flat('ground',(.4,.4,.38),.9)); bpy.context.collection.objects.link(bpy.data.objects.new('g',g))
VIEWS={'wide':((-15,25,.6),(-1.2,5,-.6),44),'disc':((-3.6,8.6,4.2),(0,4.6,3.0),40),'nose':((-7,23.5,1),(-.6,17,-.4),44),'gear':((-9,-4.5,-2.6),(-3.6,1,-2.4),34),'noseg':((-4,19.5,-2.4),(0,16.2,-2.7),36),'radome':((-8,9,4),(0,2.2,2.7),50),'nozzle':((-9.5,-2,-1),(-5.35,3,-2.2),36),'tail':((-9,-24,1.5),(0,-16,1.5),50),'under':((-16,14,-3.2),(-2,2,-1),50),'side':((-34,17,7),(0,.8,.6),52),'front':((-17,33,2),(-1,6,-.1),48),'rear':((-20,-27,5),(-.5,-6,.8),44),'close':((-8,12,1.2),(-1.5,9,.2),52),'top':((14,14,24),(0,-1,0),52),'stab':((-14,-24,5),(-3,-17,1.6),30),'mainleg':((-7.6,-2.4,-1.9),(-3.35,.95,-2.45),36),'mainfront':((-1.2,4.6,-2.7),(-3.3,.95,-2.45),32),'inlet':((-6.6,10.2,-2),(-5.35,6,-2.25),30),'swing':((-7.5,6.5,-4.2),(-2.4,.95,-1.9),36),'corner':((-4.6,-.6,-3.6),(-2.4,.95,-1.5),30),'low':((-13,-9,-9),(-1.5,0,-1.2),36),'belly':((-3.4,-3.4,-7.5),(-1.2,1.2,-1.6),46),'wells':((-1.6,.6,-6.6),(-1.6,.95,-1.6),52),'engine':((-11,11.5,-1.2),(-5,4,-1.8),42)}
def shot(view,path,w=1500,h=700,n=10):
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=n; s.cycles.use_denoising=True; s.cycles.max_bounces=3; s.cycles.transparent_max_bounces=16; s.render.resolution_x=w; s.render.resolution_y=h; s.render.resolution_percentage=int(os.environ.get('SCALE',100))
    s.view_settings.view_transform='AgX'; s.view_settings.look='AgX - Medium High Contrast'; s.view_settings.exposure=.35; s.render.image_settings.file_format='JPEG'; s.render.image_settings.quality=92
    cam,at,fov=VIEWS[view]; c=bpy.data.cameras.new('c'); c.angle=math.radians(fov); o=bpy.data.objects.new('c',c); bpy.context.collection.objects.link(o)
    o.location=cam; o.rotation_euler=(Vector(at)-Vector(cam)).to_track_quat('-Z','Y').to_euler(); s.camera=o; s.render.filepath=path; bpy.ops.render.render(write_still=True)
if __name__=='__main__':
    a=sys.argv[1:]; 'new' in a[0] and new_shapes(); [gear_up(float(k[3:] or 1)) for k in a[5:] if k[:2]=='up']; build(a[0],a[1] if a[1]!='-' else None,a[2] if a[2]!='-' else None)
    for v in a[4].split(','): shot(v,a[3]+v+'.jpg')
