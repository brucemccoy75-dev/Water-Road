# A lineup render of everything village.py builds: run after it in the same Blender session.
import bpy, math, os, random, sys
from mathutils import Vector
sys.path.insert(0, r"C:\Users\bruce\water-road\Art\Blender")
from artkit import rgba

OUT = r"C:\Users\bruce\water-road\Art\Renders\village.png"
for o in [o for o in bpy.data.objects if o.name.startswith("Lineup_") or o.type in ("CAMERA", "LIGHT")]:
    bpy.data.objects.remove(o, do_unlink=True)

def place(name, loc, yaw=0.0):
    src = bpy.data.objects[name]
    o = bpy.data.objects.new("Lineup_" + name, src.data)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (0, 0, math.radians(yaw))
    src.hide_render = True
    return o

def mat(name, hexcol, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba(hexcol)
    b.inputs["Roughness"].default_value = rough
    return m

# Ground on the left, water on the right (the dock runs out over it).
bpy.ops.mesh.primitive_grid_add(x_subdivisions=30, y_subdivisions=30, size=80, location=(-14, 0, 0))
g = bpy.context.active_object; g.name = "Lineup_Ground"
random.seed(3)
for v in g.data.vertices:
    v.co.z = random.uniform(-0.05, 0.08)
    if v.co.x > 22: v.co.z -= (v.co.x - 22) * 0.35
g.data.materials.append(mat("Preview Grass", "#4F6B3A"))
bpy.ops.mesh.primitive_plane_add(size=80, location=(40, 0, -1.0))
w = bpy.context.active_object; w.name = "Lineup_Water"
w.data.materials.append(mat("Preview Water", "#3E7C7A", 0.15))

place("Hut_Round", (-14, 9, 0), 10)
place("Hut_Long", (-4, 11, 0), -5)
place("Hut_Workshop", (5.5, 9, 0), -12)
place("Dock", (8.5, 1.5, 0.05), 90)        # runs out along +X over the water
place("Canoe", (17, -1.6, -0.75), 84)
place("Rock_0", (-17, -4, 0), 20)
place("Rock_1", (-13.5, -6.5, 0), 70)
place("Rock_2", (-9, -3, 0), 140)
place("Phone_Cairn", (-3, -4, 0), 200)
place("Fallen_Halo", (-1, 2.5, 0), 70)

world = bpy.context.scene.world or bpy.data.worlds.new("World")
bpy.context.scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = rgba("#9CC3D9")
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9

bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), 0, math.radians(-40)))
sun = bpy.context.active_object; sun.data.energy = 3.2; sun.data.color = rgba("#E2B65A")[:3]

bpy.ops.object.camera_add(location=(-2, -27, 11))
cam = bpy.context.active_object
cam.data.lens = 30
cam.rotation_euler = (Vector((-1, 2, 1.2)) - cam.location).to_track_quat("-Z", "Y").to_euler()
bpy.context.scene.camera = cam

s = bpy.context.scene
s.render.engine = "BLENDER_EEVEE"
s.render.resolution_x, s.render.resolution_y = 1920, 1080
s.view_settings.view_transform = "AgX"
s.view_settings.look = "AgX - Medium High Contrast"
os.makedirs(os.path.dirname(OUT), exist_ok=True)
s.render.filepath = OUT
bpy.ops.render.render(write_still=True)
result = {"render": OUT}
