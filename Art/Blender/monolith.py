# Builds the Water Road monolith (bind stone) in Blender and exports it for Unity.
# Run inside Blender 5.x: blender --background --python monolith.py  (or exec it through the Blender MCP).
# Architect work: perfectly geometric and clean. Two materials only: Monolith basalt #2B2D33 and
# Signal cyan #5FE3E0 (emissive). 1 unit = 1 m, Blender Z up; exported as FBX with Y up for Unity.
#
#   Body:  a three-step plinth with a cyan seam, a tapered split pillar (two halves with a glowing
#          core between them), a squared spiral glyph inlaid on both broad faces.
#   Crown: a basalt shard hovering above the pillar, a cyan halo ring and three small orbiting shards.
#          A separate object so the game can make it bob and turn.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

OUT = os.environ.get("WR_MONOLITH_OUT", r"C:\Users\bruce\water-road\Assets\WaterRoad\Art\Monolith.fbx")

def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def hex_rgba(h):
    h = h.lstrip("#")
    return tuple(srgb_to_linear(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1.0,)

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes):
    bpy.data.meshes.remove(m)

def material(name, hexcol, emit=0.0, rough=0.45, metal=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = hex_rgba(hexcol)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit > 0:
        b.inputs["Emission Color"].default_value = hex_rgba(hexcol)
        b.inputs["Emission Strength"].default_value = emit
    return m

BASALT = material("Basalt", "#2B2D33", rough=0.35, metal=0.2)
SIGNAL = material("Signal", "#5FE3E0", emit=2.6, rough=0.3)

class Builder:
    """Accumulates geometry into one bmesh; material 0 = basalt, 1 = signal."""
    def __init__(self):
        self.bm = bmesh.new()

    def _finish(self, verts, faces, mat):
        vs = [self.bm.verts.new(v) for v in verts]
        for f in faces:
            face = self.bm.faces.new([vs[i] for i in f])
            face.material_index = mat
        return vs

    def frustum(self, z0, z1, w0, d0, w1, d1, mat=0, chamfer=0.0, cx=0.0, cy=0.0, cy1=None):
        """A box tapering from w0 x d0 at z0 to w1 x d1 at z1, vertical edges optionally chamfered."""
        cy_top = cy if cy1 is None else cy1
        def ring(w, d, z, cy):
            hw, hd, c = w / 2, d / 2, min(chamfer, w / 2 - 0.01, d / 2 - 0.01)
            if c <= 0:
                pts = [(hw, hd), (-hw, hd), (-hw, -hd), (hw, -hd)]
            else:
                pts = [(hw, hd - c), (hw - c, hd), (-hw + c, hd), (-hw, hd - c),
                       (-hw, -hd + c), (-hw + c, -hd), (hw - c, -hd), (hw, -hd + c)]
            return [(cx + x, cy + y, z) for x, y in pts]
        a, b = ring(w0, d0, z0, cy), ring(w1, d1, z1, cy_top)
        n = len(a)
        faces = [list(range(n))[::-1], list(range(n, 2 * n))]
        for i in range(n):
            j = (i + 1) % n
            faces.append([i, j, n + j, n + i])
        return self._finish(a + b, faces, mat)

    def box(self, center, size, mat=0, rot_z=0.0):
        cx, cy, cz = center
        sx, sy, sz = (s / 2 for s in size)
        R = Matrix.Rotation(rot_z, 3, "Z")
        corners = [Vector((x, y, z)) for z in (-sz, sz) for y in (-sy, sy) for x in (-sx, sx)]
        verts = [tuple(R @ c + Vector(center)) for c in corners]
        faces = [[0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]]
        return self._finish(verts, faces, mat)

    def octahedron(self, center, rx, ry, top, bottom, mat=0, sides=4, twist=0.0):
        cx, cy, cz = center
        ring = [(cx + math.cos(twist + i * 2 * math.pi / sides) * rx, cy + math.sin(twist + i * 2 * math.pi / sides) * ry, cz) for i in range(sides)]
        verts = ring + [(cx, cy, cz + top), (cx, cy, cz - bottom)]
        t, b = sides, sides + 1
        faces = []
        for i in range(sides):
            j = (i + 1) % sides
            faces.append([i, j, t])
            faces.append([j, i, b])
        return self._finish(verts, faces, mat)

    def ring(self, z, r_out, r_in, height, segments=24, mat=1):
        """A flat square-section ring (a halo)."""
        verts, faces = [], []
        for i in range(segments):
            a = i * 2 * math.pi / segments
            c, s = math.cos(a), math.sin(a)
            for r in (r_out, r_in):
                for h in (-height / 2, height / 2):
                    verts.append((c * r, s * r, z + h))
        for i in range(segments):
            j = (i + 1) % segments
            o0, o1, i0, i1 = 4 * i, 4 * i + 1, 4 * i + 2, 4 * i + 3
            p0, p1, q0, q1 = 4 * j, 4 * j + 1, 4 * j + 2, 4 * j + 3
            faces += [[o0, p0, p1, o1], [i1, q1, q0, i0], [o1, p1, q1, i1], [i0, q0, p0, o0]]
        return self._finish(verts, faces, mat)

    def to_object(self, name):
        me = bpy.data.meshes.new(name)
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=0.0001)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.to_mesh(me)
        self.bm.free()
        me.materials.append(BASALT)
        me.materials.append(SIGNAL)
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        return ob

# ---------------------------------------------------------------- Body
body = Builder()
# Plinth: three clean steps, the top step carrying a thin cyan seam.
body.frustum(0.0, 0.32, 3.4, 3.4, 3.4, 3.4, chamfer=0.25)
body.frustum(0.32, 0.62, 2.7, 2.7, 2.7, 2.7, chamfer=0.2)
body.frustum(0.62, 0.66, 2.16, 2.16, 2.16, 2.16, mat=1, chamfer=0.16)   # the seam
body.frustum(0.66, 0.86, 2.1, 2.1, 2.1, 2.1, chamfer=0.16)

# Pillar: two tapered halves split along the narrow axis (Y), with a glowing core in the gap.
Z0, Z1 = 0.86, 7.7
GAP = 0.16
W0, W1 = 1.55, 1.05           # broad face width, bottom -> top
D0, D1 = 1.15, 0.8            # full depth incl. the gap
for side in (-1, 1):
    h0, h1 = (D0 - GAP) / 2, (D1 - GAP) / 2
    body.frustum(Z0, Z1, W0, h0, W1, h1, chamfer=0.12, cy=side * (GAP / 2 + h0 / 2), cy1=side * (GAP / 2 + h1 / 2))
body.frustum(Z0 + 0.3, Z1 - 0.15, W0 * 0.72, GAP * 0.9, W1 * 0.72, GAP * 0.9, mat=1)
# A cap on top that bridges the halves, with a cyan lip.
body.frustum(Z1, Z1 + 0.08, W1 + 0.06, D1 + 0.06, W1 + 0.06, D1 + 0.06, mat=1, chamfer=0.12)
body.frustum(Z1 + 0.08, Z1 + 0.42, W1 + 0.06, D1 + 0.06, W1 * 0.55, D1 * 0.5, chamfer=0.1)

# The glyph: a squared spiral of cyan strips standing proud of both broad faces (X = +-face).
def face_y(z):            # the broad faces are the +-Y faces; this is their distance from the axis at height z
    t = (z - Z0) / (Z1 - Z0)
    return (D0 + (D1 - D0) * t) / 2

def spiral(side, zc, turns_steps=11, step=0.12, strip=0.06):
    """A rectangular spiral walking outward: right, up, left, down... centred at height zc."""
    x, z = 0.0, zc
    dirs = [(1, 0), (0, 1), (-1, 0), (0, -1)]
    length = step
    for k in range(turns_steps):
        dx, dz = dirs[k % 4]
        nx, nz = x + dx * length, z + dz * length
        cx, cz = (x + nx) / 2, (z + nz) / 2
        sx = abs(nx - x) + strip
        sz = abs(nz - z) + strip
        y = side * (face_y(cz) + 0.012)
        body.box((cx, y, cz), (sx, 0.04, sz), mat=1)
        x, z = nx, nz
        if k % 2 == 1:
            length += step

for side in (-1, 1):
    spiral(side, 4.9)
    # A vertical line of short ticks under the spiral: the makers' counting marks.
    for k in range(5):
        zc = 2.2 + k * 0.36
        body.box((0, side * (face_y(zc) + 0.012), zc), (0.22 if k % 2 else 0.4, 0.04, 0.05), mat=1)

body_ob = body.to_object("Monolith_Body")

# ---------------------------------------------------------------- Crown (hovers)
crown = Builder()
CZ = 9.15
crown.octahedron((0, 0, CZ), 0.5, 0.38, 0.95, 0.75, sides=4, twist=math.pi / 4)        # the floating shard
crown.ring(CZ - 0.05, 1.05, 0.95, 0.06, segments=28)                                      # halo
crown.ring(CZ - 0.05, 1.32, 1.27, 0.03, segments=28)                                      # faint outer halo
for i in range(3):
    a = i * 2 * math.pi / 3 + 0.3
    crown.octahedron((math.cos(a) * 1.55, math.sin(a) * 1.55, CZ + 0.25 * math.sin(a * 2)), 0.13, 0.13, 0.28, 0.22, sides=4)
crown_ob = crown.to_object("Monolith_Crown")

tris = sum(len(p.vertices) - 2 for o in (body_ob, crown_ob) for p in o.data.polygons)

# ---------------------------------------------------------------- Export
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.object.select_all(action="DESELECT")
body_ob.select_set(True)
crown_ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                         mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False,
                         bake_anim=False)
print(f"monolith: {tris} triangles -> {OUT}")
result = {"triangles": tris, "out": OUT}
