# A preview render of the monolith: run after monolith.py in the same Blender session.
# Dusk on the riverbank so the signal cyan reads; palette colours only.
import bpy, math, os
from mathutils import Vector

OUT = os.environ.get("WR_MONOLITH_RENDER", r"C:\Users\bruce\water-road\Art\Renders\monolith.png")

def srgb(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def rgba(h):
    h = h.lstrip("#")
    return tuple(srgb(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1.0,)

for name in ("Preview_Ground", "Preview_Cam", "Preview_Sun", "Preview_Fill", "Preview_Rock1", "Preview_Rock2", "Preview_Rock3"):
    o = bpy.data.objects.get(name)
    if o: bpy.data.objects.remove(o, do_unlink=True)

def mat(name, hexcol, rough=0.9):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba(hexcol)
    b.inputs["Roughness"].default_value = rough
    return m

# Ground: moss, slightly irregular (natural things are).
bpy.ops.mesh.primitive_grid_add(x_subdivisions=24, y_subdivisions=24, size=60)
g = bpy.context.active_object
g.name = "Preview_Ground"
import random
random.seed(4)
for v in g.data.vertices:
    d = Vector((v.co.x, v.co.y)).length
    if d > 2.6: v.co.z = random.uniform(-0.12, 0.18) + max(0, d - 14) * 0.05
g.data.materials.append(mat("Moss", "#4F6B3A"))

for i, (x, y, s) in enumerate([(3.4, 1.2, 0.55), (-3.0, 2.4, 0.4), (2.2, -3.1, 0.7)]):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=s, location=(x, y, s * 0.35))
    r = bpy.context.active_object
    r.name = f"Preview_Rock{i + 1}"
    r.scale = (1.3, 1.0, 0.7)
    r.rotation_euler = (0.2 * i, 0.4, i)
    r.data.materials.append(mat("Stone", "#8C8A82"))

# World: dusk sky.
w = bpy.context.scene.world or bpy.data.worlds.new("World")
bpy.context.scene.world = w
w.use_nodes = True
bg = w.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = rgba("#5D6673")
bg.inputs["Strength"].default_value = 0.55

bpy.ops.object.light_add(type="SUN", rotation=(math.radians(62), 0, math.radians(-35)))
sun = bpy.context.active_object
sun.name = "Preview_Sun"
sun.data.energy = 2.2
sun.data.color = rgba("#E2B65A")[:3]

bpy.ops.object.light_add(type="POINT", location=(0, 0, 5.2))
fill = bpy.context.active_object
fill.name = "Preview_Fill"
fill.data.energy = 260
fill.data.color = rgba("#5FE3E0")[:3]
fill.data.shadow_soft_size = 0.4

bpy.ops.object.camera_add(location=(7.6, -9.4, 3.2))
cam = bpy.context.active_object
cam.name = "Preview_Cam"
cam.data.lens = 32
direction = Vector((0, 0, 4.9)) - cam.location
cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
bpy.context.scene.camera = cam

for o in ("Camera", "Light", "Cube"):
    ob = bpy.data.objects.get(o)
    if ob: bpy.data.objects.remove(ob, do_unlink=True)

s = bpy.context.scene
s.render.engine = "BLENDER_EEVEE"
s.render.resolution_x, s.render.resolution_y = 1280, 1600
s.render.resolution_percentage = 100
s.view_settings.view_transform = "AgX"
s.view_settings.look = "AgX - Medium High Contrast"
try:
    s.eevee.use_shadows = True
except Exception:
    pass
# A soft glow on the cyan (the compositor's Glare node).
try:
    s.use_nodes = True
    tree = s.compositing_node_group if hasattr(s, "compositing_node_group") else s.node_tree
    if tree is None:
        tree = bpy.data.node_groups.new("Preview Compositor", "CompositorNodeTree")
        s.compositing_node_group = tree
    tree.nodes.clear()
    rl = tree.nodes.new("CompositorNodeRLayers")
    gl = tree.nodes.new("CompositorNodeGlare")
    for k, v in (("glare_type", "FOG_GLOW"), ("quality", "HIGH"), ("threshold", 0.7), ("size", 8)):
        if hasattr(gl, k): setattr(gl, k, v)
    for k, v in (("Type", "Fog Glow"), ("Threshold", 0.7), ("Strength", 0.9), ("Size", 0.6)):
        if k in gl.inputs:
            try: gl.inputs[k].default_value = v
            except Exception: pass
    out = tree.nodes.new("NodeGroupOutput") if hasattr(s, "compositing_node_group") else tree.nodes.new("CompositorNodeComposite")
    if hasattr(s, "compositing_node_group") and not tree.interface.items_tree:
        tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    tree.links.new(rl.outputs["Image"], gl.inputs["Image"])
    tree.links.new(gl.outputs["Image"], out.inputs[0])
    glow = "on"
except Exception as e:
    glow = f"off ({e})"
os.makedirs(os.path.dirname(OUT), exist_ok=True)
s.render.filepath = OUT
bpy.ops.render.render(write_still=True)
result = {"render": OUT, "glow": glow}
