# Shared helpers for the Water Road Blender scripts: the palette, a bmesh builder, FBX export.
# Material names match the Unity materials in Assets/WaterRoad/Materials, so the importer
# (Editor/ArtImport.cs) can swap each slot for the game's own palette material by name.
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix

ART = os.environ.get("WR_ART", r"C:\Users\bruce\water-road\Assets\WaterRoad\Art")

PALETTE = {
    # name in Unity      hex        roughness  emission
    "Leaves":      ("#4F6B3A", 0.9, 0),   # Forest moss
    "Needles":     ("#2E4630", 0.9, 0),   # Deep pine
    "Bark":        ("#6B4A32", 0.85, 0),
    "Driftwood":   ("#8C7A62", 0.9, 0),   # bark weathered toward stone
    "Thatch":      ("#B49A5A", 0.95, 0),  # dry grass toward ochre
    "Tent Hide":   ("#8E6A45", 0.9, 0),
    "Rope":        ("#C9B46A", 0.9, 0),   # dry grass
    "Stone":       ("#8C8A82", 0.8, 0),
    "Rock":        ("#8C8A82", 0.8, 0),
    "Charcoal":    ("#3A3B3E", 0.9, 0),
    "Ash":         ("#9A9C98", 0.95, 0),
    "Fire":        ("#E2B65A", 0.5, 4),
    "Basalt":      ("#2B2D33", 0.35, 0),
    "SignalCyan":  ("#5FE3E0", 0.3, 2.6),
    "Plastic":     ("#DDE3DC", 0.5, 0),   # fog white: lawn chairs, cheap things
    "Phone":       ("#5D6673", 0.3, 0),   # mountain slate: dead screens
    "Metal":       ("#9CA3A8", 0.35, 0),
    # The Reborn: dark seamless iron, bright weld beads, ember-red light, purple cloth.
    "Reborn Iron":   ("#3E3B40", 0.45, 0),
    "Reborn Weld":   ("#7A746F", 0.4, 0),
    "Reborn Rust":   ("#6A3F2E", 0.8, 0),
    "Reborn Ember":  ("#E0402A", 0.5, 3),
    "Reborn Purple": ("#4A2A5C", 0.9, 0),
}

def _lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def rgba(h):
    h = h.lstrip("#")
    return tuple(_lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (1.0,)

def material(name):
    hexcol, rough, emit = PALETTE[name]
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = rgba(hexcol)
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = rgba(hexcol)
        b.inputs["Emission Strength"].default_value = emit
    return m


class Kit:
    """Accumulates geometry into one bmesh, each face tagged with a palette material by name."""

    def __init__(self, seed=1):
        self.bm = bmesh.new()
        self.mats = []
        self.rng = random.Random(seed)

    def mi(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def jit(self, a):
        return self.rng.uniform(-a, a)

    def poly(self, verts, faces, mat):
        vs = [self.bm.verts.new(v) for v in verts]
        idx = self.mi(mat)
        for f in faces:
            self.bm.faces.new([vs[i] for i in f]).material_index = idx
        return vs

    def box(self, center, size, mat, rot=(0, 0, 0), jitter=0.0):
        sx, sy, sz = (s / 2 for s in size)
        R = Matrix.Rotation(rot[2], 3, "Z") @ Matrix.Rotation(rot[1], 3, "Y") @ Matrix.Rotation(rot[0], 3, "X")
        c = Vector(center)
        corners = [Vector((x + self.jit(jitter), y + self.jit(jitter), z + self.jit(jitter)))
                   for z in (-sz, sz) for y in (-sy, sy) for x in (-sx, sx)]
        faces = [[0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]]
        return self.poly([tuple(R @ v + c) for v in corners], faces, mat)

    def prism(self, center, r0, r1, height, sides, mat, rot=(0, 0, 0), jitter=0.0, cap=True, twist=0.0, ry=None):
        """A frustum of a regular polygon along local Z (r0 at the base, r1 at the top)."""
        R = Matrix.Rotation(rot[2], 3, "Z") @ Matrix.Rotation(rot[1], 3, "Y") @ Matrix.Rotation(rot[0], 3, "X")
        c = Vector(center)
        ry = ry or 1.0
        verts = []
        for z, r in ((0.0, r0), (height, r1)):
            for i in range(sides):
                a = twist + i * 2 * math.pi / sides
                v = Vector((math.cos(a) * r + self.jit(jitter), math.sin(a) * r * ry + self.jit(jitter), z + self.jit(jitter * 0.5)))
                verts.append(tuple(R @ v + c))
        n = sides
        faces = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        if cap:
            faces.append(list(range(n))[::-1])
            if r1 > 0.001:
                faces.append(list(range(n, 2 * n)))
        return self.poly(verts, faces, mat)

    def cone(self, center, r, height, sides, mat, jitter=0.0, twist=0.0, ry=None):
        ry = ry or 1.0
        c = Vector(center)
        verts = [(c.x + math.cos(twist + i * 2 * math.pi / sides) * r + self.jit(jitter),
                  c.y + math.sin(twist + i * 2 * math.pi / sides) * r * ry + self.jit(jitter),
                  c.z + self.jit(jitter * 0.4)) for i in range(sides)]
        verts.append((c.x + self.jit(jitter), c.y + self.jit(jitter), c.z + height))
        n = sides
        faces = [[i, (i + 1) % n, n] for i in range(n)] + [list(range(n))[::-1]]
        return self.poly(verts, faces, mat)

    def blob(self, center, size, mat, subdiv=1, jitter=0.18, flat_bottom=True, top_mat=None, top_dot=0.75):
        """A rock: an icosphere squashed to size and roughened; optionally a second material on the top faces."""
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=subdiv, radius=0.5)
        for v in tmp.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
            v.co += Vector((self.jit(jitter), self.jit(jitter), self.jit(jitter))) * min(size)
            if flat_bottom and v.co.z < -size[2] * 0.25:
                v.co.z = -size[2] * 0.25 + (v.co.z + size[2] * 0.25) * 0.25
            v.co += Vector(center)
        tmp.normal_update()
        mapping = {}
        for v in tmp.verts:
            mapping[v] = self.bm.verts.new(v.co)
        base, top = self.mi(mat), self.mi(top_mat) if top_mat else None
        for f in tmp.faces:
            nf = self.bm.faces.new([mapping[v] for v in f.verts])
            nf.material_index = top if (top is not None and f.normal.z > top_dot) else base
        tmp.free()

    def to_object(self, name, collection=None):
        me = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(material(m))
        for p in me.polygons:
            p.use_smooth = False
        ob = bpy.data.objects.new(name, me)
        (collection or bpy.context.scene.collection).objects.link(ob)
        return ob


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def export(objects, filename):
    os.makedirs(ART, exist_ok=True)
    path = os.path.join(ART, filename)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
    return path


def tris(objects):
    return sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons)
