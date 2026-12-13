# A preview of the Reborn kit as a small town: run after reborn.py in the same Blender session.
# Writes Art/Renders/reborn.png (set WR_RENDER to write somewhere else).
import bpy, math, os, random, sys
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Users\bruce\water-road\Art\Blender"
sys.path.insert(0, HERE)
from artkit import rgba

OUT = os.environ.get("WR_RENDER", os.path.join(HERE, "..", "Renders", "reborn.png"))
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


for o in bpy.data.objects:
    if o.name.startswith("Reborn_"):
        o.hide_render = True

# Ground, with a hill at the back for the stairs.
bpy.ops.mesh.primitive_grid_add(x_subdivisions=80, y_subdivisions=80, size=120, location=(0, 10, 0))
g = bpy.context.active_object; g.name = "Lineup_Ground"
random.seed(3)
for v in g.data.vertices:
    x, y = v.co.x, v.co.y + 10
    d = math.hypot(x - 0, (y - 42) * 0.8)
    hill = max(0.0, 7.5 * (1 - (d / 22) ** 2))
    cut = 0.0
    if abs(x) < 2.4 and 22 < y < 42:
        cut = -min(4.0, (y - 22) * 0.5) - hill
    v.co.z = random.uniform(-0.05, 0.08) + hill + cut
g.data.materials.append(mat("Preview Dirt", "#4A4A3A"))
bpy.ops.object.shade_smooth()

# The fence across the front with the great gate, and down both sides.
place("Reborn_GateFrame", (0, 0, 0))
place("Reborn_GateLeaf", (-4.0, -0.2, 0), -62)
gl = place("Reborn_GateLeaf", (4.0, -0.2, 0), 180 + 80)
for i in range(4):
    for s in (-1, 1):
        x = s * (6.4 + 3.0 + i * 6.3)
        place("Reborn_Wall", (x, 0, 0), 0)
        place("Reborn_Post", (s * (6.4 + i * 6.3 + 6.3), 0, 0), 0)
for i in range(4):
    for s in (-1, 1):
        place("Reborn_Wall", (s * 31.6, 3.4 + i * 6.3, 0), 90)
# Inside: the hall, houses, the tower, a square of plates round a brazier, banners.
place("Reborn_Hall", (-12, 22, 0), 180 + 90 - 90)
place("Reborn_House_A", (12, 13, 0), 200)
place("Reborn_House_B", (17, 24, 0), 240)
place("Reborn_House_C", (-18, 9, 0), 150)
place("Reborn_Tower", (24, 6, 0), 10)
for i in range(9):
    place("Reborn_Plate", ((i % 3 - 1) * 3.2, 10 + (i // 3) * 3.2, 0), 0)
place("Reborn_Brazier", (-3.5, 7.0, 0))
place("Reborn_Brazier", (3.5, 7.0, 0))
place("Reborn_Banner", (-6, 4, 0), 0)
place("Reborn_Banner", (6, 4, 0), 180)
place("Reborn_Cage", (-7, 16, 0), 30)
place("Reborn_Stairs", (0, 22, 0.0), 0)

world = bpy.context.scene.world or bpy.data.worlds.new("World")
bpy.context.scene.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = rgba("#8E8FA3")
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.55

bpy.ops.object.light_add(type="SUN", rotation=(math.radians(62), 0, math.radians(-30)))
sun = bpy.context.active_object; sun.data.energy = 2.2; sun.data.color = rgba("#D9B894")[:3]

bpy.ops.object.camera_add(location=(-22, -34, 15))
cam = bpy.context.active_object
cam.data.lens = 28
cam.rotation_euler = (Vector((1, 12, 3)) - cam.location).to_track_quat("-Z", "Y").to_euler()
bpy.context.scene.camera = cam

s = bpy.context.scene
s.render.engine = "CYCLES"
s.cycles.samples = int(os.environ.get("WR_SAMPLES", "48"))
s.cycles.device = "CPU"
s.render.resolution_x, s.render.resolution_y = 1600, 900
s.view_settings.view_transform = "AgX"
s.view_settings.look = "AgX - Medium High Contrast"
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
s.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print({"render": OUT})
