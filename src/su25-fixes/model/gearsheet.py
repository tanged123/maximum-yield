"""One small sheet for the landing gear: unwraps every piece, measures shade and edges, then paints metal, rubber and wear."""
from newgear import *
import bpy,pickle,sys,time
from PIL import Image
S_=2048; OUT=WORK+'sheet/'
KIND={'WheelLeft':'tyre','WheelNose':'tyre','HubLeft':'hub','HubNose':'hub','BayMain':'bay','BayNose':'bay','RamRod':'chrome','StrutDown2Left':'chrome','NoseStrutUp2':'chrome','NoseStrutUp1':'strut','Fender':'fender','FenderCarrier':'fender','LeverUpLeft':'strut'}
W={'tyre':.9,'hub':1.3,'bay':.62,'strut':1.2,'chrome':1.2,'fender':1.0}       # how much of the sheet a square metre gets
def go():
    t0=time.time(); bpy.ops.wm.read_factory_settings(use_empty=True)
    import addon_utils; addon_utils.enable('cycles',default_set=True)
    pc=[x for x in pieces() if 'Door' not in x['part']]; obs=[]
    for i,x in enumerate(pc):
        k=KIND.get(x['name'],'strut'); x['kind']=k; me=bpy.data.meshes.new(x['name']); x['turn']=8 if k in('tyre','hub') else 1; w_,i_=np.unique(np.round(x['v'],5),axis=0,return_inverse=True); x['wt']=i_.ravel()[x['t']]; me.from_pydata(x['v'].tolist(),[],x['t'].tolist()); me.uv_layers.new(name='u'); me.shade_smooth()
        li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li); assert (li==x['t'].ravel()).all(); me.normals_split_custom_set(x['n'][li].tolist())
        o=bpy.data.objects.new('p%d'%i,me); bpy.context.collection.objects.link(o); obs.append(o)
    # unwrap each piece by itself (of a wheel one eighth), scaled by its weight, then pack them together
    un=[]
    for x in pc:
        v=np.unique(np.round(x['v'],5),axis=0); t=x['wt'][:len(x['wt'])//x['turn']]; bad=(t[:,0]==t[:,1])|(t[:,1]==t[:,2])|(t[:,0]==t[:,2]); x['ok']=~bad
        me=bpy.data.meshes.new('un'); me.from_pydata(v.tolist(),[],t[~bad].tolist()); me.uv_layers.new(name='u'); o=bpy.data.objects.new('un',me); bpy.context.collection.objects.link(o); un.append(o)
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=1.25 if x['turn']==1 else .9,island_margin=0.,scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
        n=len(me.loops); u=np.empty(n*2); me.uv_layers[0].data.foreach_get('uv',u); u=u.reshape(-1,3,2); p=v[t[~bad]]; assert len(p)==len(u)
        A=np.linalg.norm(np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0]),axis=1).sum(); d1,d2=u[:,1]-u[:,0],u[:,2]-u[:,0]; a=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]).sum()
        u*=np.sqrt(A/a)*W[x['kind']]*.12; me.uv_layers[0].data.foreach_set('uv',u.ravel())
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in un]; bpy.context.view_layer.objects.active=un[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True,margin=.0020,scale=True,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); print('packed',round(time.time()-t0))
    for o,q,x in zip(un,obs,pc):
        n=len(o.data.loops); u=np.empty(n*2); o.data.uv_layers[0].data.foreach_get('uv',u); f=np.zeros((len(x['ok']),3,2)); f[x['ok']]=u.reshape(-1,3,2); f=np.tile(f,(x['turn'],1,1)); x['luv']=f; q.data.uv_layers[0].data.foreach_set('uv',f.ravel()); bpy.data.objects.remove(o)
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=24; s.render.bake.margin=0; s.render.bake.use_clear=False
    w=bpy.data.worlds.new('w'); s.world=w; w.light_settings.distance=.35
    def image(n): i=bpy.data.images.new(n,S_,S_,float_buffer=True,is_data=True); i.generated_color=(0,0,0,0); return i
    ims={n:image(n) for n in('ao','edge','pos')}
    m=bpy.data.materials.new('m'); m.use_nodes=True; nt=m.node_tree; T=nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active=T; em=nt.nodes.new('ShaderNodeEmission'); out=[n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'][0]
    bev=nt.nodes.new('ShaderNodeBevel'); bev.samples=8; bev.inputs[0].default_value=.006; geo=nt.nodes.new('ShaderNodeNewGeometry'); dot=nt.nodes.new('ShaderNodeVectorMath'); dot.operation='DOT_PRODUCT'
    for o in obs: o.data.materials.append(m)
    groups=[[o for o,x in zip(obs,pc) if (x['kind']=='bay')==b] for b in(False,True)]
    def bake(image,kind,**k):
        T.image=image
        for g,other in(groups,groups[::-1]):
            for o in g: o.hide_render=False
            for o in other: o.hide_render=True
            bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in g]; bpy.context.view_layer.objects.active=g[0]; bpy.ops.object.bake(type=kind,margin=0,use_clear=False)
        a=np.empty(S_*S_*4,'f4'); image.pixels.foreach_get(a); return a.reshape(S_,S_,4)[::-1]
    ao=bake(ims['ao'],'AO'); print('ao',round(time.time()-t0))
    L=nt.links; L.new(em.outputs[0],out.inputs[0]); s.cycles.samples=8
    L.new(bev.outputs[0],dot.inputs[0]); L.new(geo.outputs['Normal'],dot.inputs[1]); L.new(dot.outputs['Value'],em.inputs[0]); ed=bake(ims['edge'],'EMIT'); print('edge',round(time.time()-t0))
    s.cycles.samples=1; add=nt.nodes.new('ShaderNodeVectorMath'); add.operation='ADD'; add.inputs[1].default_value=(5,5,5); L.new(geo.outputs['Position'],add.inputs[0]); L.new(add.outputs[0],em.inputs[0]); po=bake(ims['pos'],'EMIT'); print('pos',round(time.time()-t0))
    np.savez(OUT+'gear_bake.npz',ao=ao[...,0].astype('f4'),edge=ed[...,0].astype('f4'),pos=po[...,:3].astype('f4')-5,cov=po[...,3]>.5)
    pickle.dump(pc,open(OUT+'gear_pc.pkl','wb'))
if __name__=='__main__': go()
