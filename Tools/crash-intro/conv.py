import bpy,bmesh,sys,os
A=os.path.expanduser('~/wr/Assets/WaterRoad/Art/');Q=A+'Quaternius/';T=Q+'Textures/';N=A+'Nature/'
from mathutils import Vector
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def load(p):
    b=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=p);return[o for o in bpy.data.objects if o not in b]
def M(n,col=(1,1,1),img=None,cut=False,size=None):
    m=bpy.data.materials.new(n);m.use_nodes=True;t=m.node_tree;b=t.nodes['Principled BSDF'];b.inputs['Base Color'].default_value=(*col,1);b.inputs['Roughness'].default_value=.8
    if img:
        i=t.nodes.new('ShaderNodeTexImage');i.image=bpy.data.images.load(img)
        if size:i.image.scale(size,size)
        t.links.new(i.outputs[0],b.inputs['Base Color'])
        if cut:t.links.new(i.outputs[1],b.inputs['Alpha'])
    return m
KEEP=('hand','index','middle','ring','pinky','thumb')
def human(sex,skin,hair,out):
    reset();k=load(Q+f'Bodies/Superhero_{sex}_FullBody.fbx');arm=[o for o in k if o.type=='ARMATURE'][0]
    sk=M('skin',img=T+f'T_Superhero_{sex}_{skin}.png');eye=M('eye',img=T+'T_Eye_Brown.png');hm=M('hair',(.1,.05,.03));cl=M('cloth',(.2,.2,.25))
    for o in k:
        if o.type!='MESH':continue
        print(o.name,[m.name for m in o.data.materials],len(o.data.polygons))
        base=not any(x in o.name for x in('Eye','Brow'))
        for i in range(len(o.data.materials)):o.data.materials[i]=sk if base else(eye if i==0 else hm)
        if base:
            d=o.copy();d.data=o.data.copy();bpy.context.scene.collection.objects.link(d);d.name='Cloth'
            for ob,part in((o,'skin'),(d,'cloth')):
                g={v.index:v.name for v in ob.vertex_groups};bm=bmesh.new();bm.from_mesh(ob.data);dl=bm.verts.layers.deform.active
                S=lambda v,names:sum(w for i,w in v[dl].items() if any(n in g[i] for n in names))
                if part=='skin':dele=[v for v in bm.verts if S(v,('Head','neck')+KEEP)<.02 and S(v,('lowerarm',))<.3]
                else:
                    dele=[v for v in bm.verts if S(v,('Head',))>.05 or S(v,('neck',))>.96 or S(v,KEEP)>.45]
                bm.normal_update()
                if part=='cloth':
                    s=1/ob.matrix_world.to_scale()[0]
                    for v in bm.verts:v.co+=v.normal*.011*s
                if part=='cloth':
                    dele=[v for v in bm.verts if S(v,('Head',))>.05 or S(v,('neck',))>.96]
                    B=arm.data.bones;im=ob.matrix_world.inverted()@arm.matrix_world
                    for sd in 'lr':
                        e,h=im@B['lowerarm_'+sd].head_local,im@B['hand_'+sd].head_local
                        near=[v for v in bm.verts if S(v,('lowerarm_'+sd,'hand_'+sd,'index','middle','ring','pinky','thumb'))>.3 and (v.co-h).length<(h-e).length*1.3]
                        ns=set(near);geo=near+[x for x in bm.edges if x.verts[0] in ns and x.verts[1] in ns]+[f for f in bm.faces if all(v in ns for v in f.verts)]
                        n=(h-e).normalized();bmesh.ops.bisect_plane(bm,geom=geo,dist=1e-6,plane_co=e.lerp(h,.93),plane_no=n,clear_outer=True)
                    dele=[v for v in dele if v.is_valid]
                bmesh.ops.delete(bm,geom=dele,context='VERTS')
                if part=='cloth':
                    seen=set();best=[]
                    for v0 in bm.verts:
                        if v0 in seen:continue
                        st=[v0];seen.add(v0);comp=[]
                        while st:
                            v=st.pop();comp.append(v)
                            for e in v.link_edges:
                                w=e.other_vert(v)
                                if w not in seen:seen.add(w);st.append(w)
                        print('comp',len(comp))
                        if len(comp)<150:best+=comp
                    bmesh.ops.delete(bm,geom=best,context='VERTS')
                bm.to_mesh(ob.data);bm.free()
            for i in range(len(d.data.materials)):d.data.materials[i]=cl
    if hair:
        for h in hair:
            for o in load(Q+f'Hair/{h}.fbx'):
                if o.type=='MESH':
                    o.parent=arm
                    for md in o.modifiers:
                        if md.type=='ARMATURE':md.object=arm
                    for i in range(len(o.data.materials)):o.data.materials[i]=hm
        for o in list(bpy.data.objects):
            if o.type=='ARMATURE' and o!=arm:bpy.data.objects.remove(o)
    if arm.animation_data:arm.animation_data_clear()
    bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_animations=False,export_image_format='JPEG',export_morph=False)
def nature(names,out):
    reset();x=0
    TX={'Leaf_Pine':'Leaf_Pine.png','Bark_NormalTree':'Bark_NormalTree.png','Rocks':'Rocks_Diffuse.png'};c={}
    for n in names:
        for o in load(N+f'Models/{n}.fbx'):
            if o.type!='MESH':continue
            o.name=n;print(n,tuple(round(v,1) for v in o.dimensions),len(o.data.polygons),[m.name for m in o.data.materials])
            for i,m in enumerate(o.data.materials):
                b=m.name.split('.')[0]
                if b not in c:
                    f=next((v for k2,v in TX.items() if b.startswith(k2)),None);c[b]=M('n_'+b,img=N+'Textures/'+f if f else None,cut=b.startswith('Leaf'),size=512)
                o.data.materials[i]=c[b]
    bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_animations=False)
os.makedirs('a',exist_ok=True)
w=sys.argv[1]
if w=='h':human(sys.argv[2],sys.argv[3],sys.argv[4].split(','),sys.argv[5])
else:nature(['Pine_1','Pine_2','Pine_4','Rock_Medium_1','Rock_Medium_2','Rock_Medium_3'],'a/nature.glb')
