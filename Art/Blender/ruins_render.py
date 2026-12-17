# A preview of the temple ruins and hoodoos: run after ruins.py in the same Blender session
# (blender -b --python ruins.py --python ruins_render.py -- --no-export).
# Writes Art/Renders/ruins.png and ruins_hoodoos.png (set WR_RENDER_DIR to write somewhere else).
import bpy, math, os, random, sys
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Users\bruce\water-road\Art\Blender"
sys.path.insert(0, HERE)
from artkit import rgba

OUTDIR = os.environ.get("WR_RENDER_DIR", os.path.join(HERE, "..", "Renders"))
for o in [o for o in bpy.data.objects if o.name.startswith("Lineup_") or o.type in ("CAMERA", "LIGHT")]:
    bpy.data.objects.remove(o, do_unlink=True)
for o in bpy.data.objects:
    if o.name.startswith(("Ruin_", "Hoodoo_")) or o.type == "EMPTY":
        o.hide_render = True


def place(name, loc, yaw=0.0, scale=1.0):
    src = bpy.data.objects[name]
    o = bpy.data.objects.new("Lineup_" + name, src.data)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (0, 0, math.radians(yaw))
    o.scale = (scale, scale, scale)
    return o


def mat(name, hexcol, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba(hexcol)
    b.inputs["Roughness"].default_value = rough
    return m


def ground(size, hexcol, bump=0.12):
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=90, y_subdivisions=90, size=size, location=(0, 0, 0))
    g = bpy.context.active_object
    g.name = "Lineup_Ground"
    random.seed(5)
    for v in g.data.vertices:
        v.co.z = random.uniform(-bump, bump) * 0.5
    g.data.materials.append(mat("Preview Ground " + hexcol, hexcol))
    bpy.ops.object.shade_smooth()
    return g


def lights_and_render(path, cam_loc, target, lens=30, sky="#9FA6B5", sun_rot=(58, 0, -40)):
    for o in [o for o in bpy.data.objects if o.type in ("CAMERA", "LIGHT")]:
        bpy.data.objects.remove(o, do_unlink=True)
    world = bpy.context.scene.world or bpy.data.worlds.new("World")
    bpy.context.scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = rgba(sky)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
    bpy.ops.object.light_add(type="SUN", rotation=tuple(math.radians(a) for a in sun_rot))
    sun = bpy.context.active_object
    sun.data.energy = 2.6
    sun.data.color = rgba("#E6C59C")[:3]
    bpy.ops.object.camera_add(location=cam_loc)
    cam = bpy.context.active_object
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    s = bpy.context.scene
    s.camera = cam
    s.render.engine = "CYCLES"
    s.cycles.samples = int(os.environ.get("WR_SAMPLES", "40"))
    s.cycles.device = "CPU"
    s.render.resolution_x, s.render.resolution_y = 1600, 900
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    os.makedirs(os.path.abspath(OUTDIR), exist_ok=True)
    s.render.filepath = os.path.join(OUTDIR, path)
    bpy.ops.render.render(write_still=True)
    print({"render": s.render.filepath})


# The temple precinct: the great stepped temple at the back, the round temple and the ball court
# beside it, stelae, columns and rubble along a causeway.
g = ground(160, "#4F5A3A")
place("Ruin_StepTemple", (0, 18, 0), 0)
place("Ruin_RoundTemple", (-26, 2, 0), 30)
place("Ruin_Ballcourt", (24, 0, 0), 90)
place("Ruin_Altar", (0, -6, 0), 0)
for i in range(5):
    place("Ruin_CausewaySeg", (0, -14 - i * 6, 0), 0)
for i, n in enumerate(["Ruin_Column", "Ruin_ColumnBroken", "Ruin_Column", "Ruin_ColumnFallen"]):
    place(n, (-5, -12 - i * 7, 0), i * 37)
    place(["Ruin_ColumnBroken", "Ruin_Column", "Ruin_ColumnFallen", "Ruin_Column"][i], (5, -12 - i * 7, 0), i * 51)
place("Ruin_Stela", (-9, -4, 0), 10)
place("Ruin_Stela", (9, -5, 0), -12)
place("Ruin_SerpentHead", (-3, 4, 0), 0)
place("Ruin_Wall", (-16, -16, 0), 20)
place("Ruin_Wall", (16, -20, 0), -15)
place("Ruin_Rubble", (12, -10, 0), 40)
place("Ruin_Rubble", (-14, 10, 0), 130)
lights_and_render("ruins.png", (-30, -58, 22), (0, 6, 6), lens=30)

# Hoodoos on cracked badland ground.
for o in [o for o in bpy.data.objects if o.name.startswith("Lineup_")]:
    bpy.data.objects.remove(o, do_unlink=True)
ground(120, "#9E6A45", 0.3)
for i, n in enumerate(["Hoodoo_A", "Hoodoo_B", "Hoodoo_C", "Hoodoo_D", "Hoodoo_E"]):
    place(n, ((i - 2) * 9, (i % 2) * 6, 0), i * 70)
lights_and_render("ruins_hoodoos.png", (0, -42, 9), (0, 2, 6), lens=35, sky="#B9B2A6", sun_rot=(70, 0, 60))
