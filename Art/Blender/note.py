"""The sealed note's picture (Resources/Icons/Items/sealed_note.png, scaled to 256): folded paper and a wax seal with the spiral."""
import bpy,math,random
from mathutils import Vector,noise
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.samples=64; S.cycles.use_denoising=True
S.render.resolution_x=S.render.resolution_y=512; S.view_settings.view_transform='AgX'; S.view_settings.look='AgX - Medium High Contrast'
def mat(n,c,r=.6,noisy=0,bump=0):
    m=bpy.data.materials.new(n); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r
    if noisy:
        no=t.nodes.new('ShaderNodeTexNoise'); no.inputs['Scale'].default_value=noisy; no.inputs['Detail'].default_value=9
        ra=t.nodes.new('ShaderNodeValToRGB'); ra.color_ramp.elements[0].position=.3; ra.color_ramp.elements[1].position=.7
        ra.color_ramp.elements[0].color=(*[x*.55 for x in c],1); ra.color_ramp.elements[1].color=(*c,1)
        t.links.new(no.outputs[0],ra.inputs[0]); t.links.new(ra.outputs[0],b.inputs['Base Color'])
        bu=t.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value=bump; t.links.new(no.outputs[0],bu.inputs['Height']); t.links.new(bu.outputs[0],b.inputs['Normal'])
    return m
paper=mat('p',(.66,.52,.33),.8,3.2,.25); wax=mat('w',(.30,.012,.015),.28); floor=mat('f',(.012,.013,.014),.45,25,.1)
def grid(name,f,n,m,mt,th=.012):
    vs=[f(i/n,j/n) for j in range(n+1) for i in range(n+1)]; fs=[(j*(n+1)+i,j*(n+1)+i+1,(j+1)*(n+1)+i+1,(j+1)*(n+1)+i) for j in range(n) for i in range(n)]
    me=bpy.data.meshes.new(name); me.from_pydata(vs,[],fs); o=bpy.data.objects.new(name,me); S.collection.objects.link(o); me.materials.append(mt)
    for p in me.polygons:p.use_smooth=True
    s=o.modifiers.new('s','SOLIDIFY'); s.thickness=th; return o
W,H=1.55,1.05
wob=lambda x,y,k=0:.035*noise.noise(Vector((x*1.6+k,y*1.6,k)))+.012*noise.noise(Vector((x*6+k,y*6,k)))
edge=lambda t,k:.018*noise.noise(Vector((t*9,k,0)))
grid('body',lambda u,v:((u*2-1)*W+edge(v,1),(v*2-1)*H+edge(u,2),.05+wob(u*3,v*2)),60,0,paper)
# folded flaps: side ones then the lower, then the top one the seal holds down
def flap(name,a,b,tip,z,k):
    a,b,tip=map(Vector,(a,b,tip))
    def f(u,v):
        base=a.lerp(b,u); p=base.lerp(tip,v)
        lift=z+.05*math.sin(v*math.pi)*(.6+.4*u)+wob(p.x+2,p.y+2,k)*.6
        return (p.x+edge(v,k)*.6,p.y+edge(u,k+3)*.6,lift+v*.012)
    grid(name,f,40,0,paper)
flap('l',(-W,-H),(-W,H),(-.12,0),.075,3); flap('r',(W,H),(W,-H),(.12,0),.08,5)
flap('b',(-W,-H),(W,-H),(0,.12),.10,7); flap('t',(-W,H),(W,H),(0,-.16),.135,9)
n=72; vs=[(0,0,.30)]; fs=[]
prof=[(.10,.30),(.225,.295),(.245,.345),(.29,.35),(.345,.30),(.37,.2),(.38,.12)]
for q,(r,z) in enumerate(prof):
    for i in range(n):
        a=i/n*math.tau; rr=r*(1+(.10*noise.noise(Vector((math.cos(a)*1.3,math.sin(a)*1.3,4)))+.03*math.sin(a*5))*(q/6)); vs.append((rr*math.cos(a),rr*math.sin(a),z))
fs=[(0,1+i,1+(i+1)%n) for i in range(n)]+[(1+q*n+i,1+(q+1)*n+i,1+(q+1)*n+(i+1)%n,1+q*n+(i+1)%n) for q in range(len(prof)-1) for i in range(n)]
me=bpy.data.meshes.new('wax'); me.from_pydata(vs,[],fs); o=bpy.data.objects.new('wax',me); S.collection.objects.link(o); me.materials.append(wax); o.location=(0,-.08,0)
for p in me.polygons:p.use_smooth=True
o.modifiers.new('s','SUBSURF').render_levels=2
# a spiral pressed into the wax
cu=bpy.data.curves.new('sp','CURVE'); cu.dimensions='3D'; cu.bevel_depth=.016; sp=cu.splines.new('POLY'); N=90; sp.points.add(N-1)
for i in range(N):
    t=i/(N-1); a=t*math.tau*2.4; r=.015+.155*t; sp.points[i].co=(r*math.cos(a),r*math.sin(a),.302,1)
o2=bpy.data.objects.new('sp',cu); S.collection.objects.link(o2); cu.materials.append(wax); o2.location=(0,-.08,0)
bpy.ops.mesh.primitive_plane_add(size=30); bpy.context.object.data.materials.append(floor)
root=bpy.data.objects.new('r',None); S.collection.objects.link(root)
for ob in list(S.objects):
    if ob.type in('MESH','CURVE') and ob.name!='Plane': ob.parent=root
root.rotation_euler=(math.radians(6),math.radians(-5),math.radians(24)); root.location.z=.14
def light(loc,e,s,c=(1,1,1)):
    d=bpy.data.lights.new('l','AREA'); d.energy=e; d.size=s; d.color=c; l=bpy.data.objects.new('l',d); S.collection.objects.link(l); l.location=loc; l.rotation_euler=(-Vector(loc)).to_track_quat('-Z','Y').to_euler()
light((-3,2.5,3.2),190,1.2,(1,.93,.84)); light((3.5,-1,2.5),40,2,(.7,.82,1)); light((0,-4,2.5),30,2)
S.world=bpy.data.worlds.new('w'); S.world.use_nodes=True; S.world.node_tree.nodes['Background'].inputs[0].default_value=(.02,.02,.022,1)
c=bpy.data.cameras.new('c'); c.lens=62; o=bpy.data.objects.new('c',c); S.collection.objects.link(o); o.location=(0,-4.6,6.2); o.rotation_euler=(Vector((0,-.05,.1))-o.location).to_track_quat('-Z','Y').to_euler(); S.camera=o
S.render.image_settings.file_format='PNG'; S.render.image_settings.color_mode='RGB'; S.render.filepath='/tmp/note.png'; bpy.ops.render.render(write_still=True)
