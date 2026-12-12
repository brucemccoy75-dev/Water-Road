# Water Road people: low-poly bodies built on the Human Mega Animations mannequins (Kevin Iglesias).
#
# The mannequin skeleton is what all the pack's animations are made for, so we keep it and only
# replace the skin: the mannequin is cut down to about 2,000 faceted triangles and given a
# resurrection wrap (the grail cloth everyone wakes with: a kilt, a belt, a sash or chest wrap).
# Everyone is hairless, as on the river's first morning.
#
# The pack is paid and the repo is public, so the mannequin and anything made from it stay out of
# git: the source is Assets/ThirdParty/HumanAnimations (Tools/import_store_assets.py) and the output
# is Assets/ThirdParty/People/Human{M,F}.json, a plain mesh with bone weights by bone name.
# Unity's Water Road > Build People turns that into a skinned mesh on the mannequin's own rig.
#
# Run inside Blender (through the MCP): exec(open(r"...\Art\Blender\people.py").read()); build_all()
import bpy, bmesh, json, math, os, random
from mathutils import Vector
from mathutils.kdtree import KDTree

ROOT = r"C:\Users\bruce\water-road"
SRC = os.path.join(ROOT, r"Assets\ThirdParty\HumanAnimations\Models")
OUT = os.path.join(ROOT, r"Assets\ThirdParty\People")

DECIMATE = 0.18      # 10.6k -> ~1.9k triangles
SKIN, CLOTH, WRAP = 0, 1, 2
MATS = ["Body Skin", "Body Cloth", "Body Wrap"]


def clear():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.armatures, bpy.data.materials,
                 bpy.data.images, bpy.data.cameras, bpy.data.lights, bpy.data.actions):
        for d in list(coll):
            coll.remove(d)


def load(sex):
    """Import a mannequin and return (bones, body): bone head positions in world metres and the body as
    a clean mesh object in world space with its weights. The two FBX files are not built alike (the
    male's hips are the armature object, the female has a Rig armature at 1/100 with a B-hips bone),
    so everything is read from the evaluated result rather than from either file's transforms."""
    import math as _m
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f"Human{sex}_Model.fbx"), use_anim=False,
                             ignore_leaf_bones=False, automatic_bone_orientation=False)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    src = next(o for o in bpy.data.objects if o.type == 'MESH')
    dg = bpy.context.evaluated_depsgraph_get()
    ev = src.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    me.transform(ev.matrix_world)
    body = bpy.data.objects.new(f"Human{sex}_Source", me)
    bpy.context.scene.collection.objects.link(body)
    for g in src.vertex_groups:
        body.vertex_groups.new(name=g.name)
    bones = {b.name: arm.matrix_world @ b.head for b in arm.pose.bones}
    if "B-hips" not in bones:
        bones["B-hips"] = arm.matrix_world.translation.copy()
    top = max(v.co.z for v in me.vertices)
    scale = 10 ** round(_m.log10(top / bones["B-head"].z))
    bones = {k: v * scale for k, v in bones.items()}
    for o in list(bpy.data.objects):
        if o is not body:
            bpy.data.objects.remove(o, do_unlink=True)
    return bones, body


def world_verts(obj):
    mw = obj.matrix_world
    return [mw @ v.co for v in obj.data.vertices]


def weights_of(obj):
    """Per vertex {bone: weight}; the mannequin's pelvis is skinned to the hips node, which Blender
    turns into the armature object, so a vertex with no groups belongs to B-hips."""
    names = {g.index: g.name for g in obj.vertex_groups}
    out = []
    for v in obj.data.vertices:
        w = {names[g.group]: g.weight for g in v.groups if g.weight > 0.001}
        out.append(w or {"B-hips": 1.0})
    return out


class Source:
    """The full-detail mannequin, for cross-sections and for weights by nearest neighbour."""

    def __init__(self, body):
        self.pts = world_verts(body)
        self.w = weights_of(body)
        self.kd = KDTree(len(self.pts))
        for i, p in enumerate(self.pts):
            self.kd.insert(p, i)
        self.kd.balance()

    def section(self, z, band=0.03, maxx=0.26):
        """Half-width and front/back extent of the torso at height z (arms excluded)."""
        ring = [p for p in self.pts if abs(p.z - z) < band and abs(p.x) < maxx]
        if not ring:
            return 0.15, -0.1, 0.1
        return max(abs(p.x) for p in ring), min(p.y for p in ring), max(p.y for p in ring)

    def weights_at(self, p, k=6):
        acc = {}
        total = 0.0
        for co, i, d in self.kd.find_n(p, k):
            f = 1.0 / max(d, 0.004)
            total += f
            for b, w in self.w[i].items():
                acc[b] = acc.get(b, 0.0) + w * f
        return {b: w / total for b, w in acc.items()}


def ring_points(src, z, pad, sides, jitter, rng, tilt=0.0, maxx=0.26):
    """A ring of `sides` points round the torso at height z, `pad` off the skin. With tilt, the ring's
    height rises with x (a sash over one shoulder)."""
    pts = []
    for i in range(sides):
        a = 2 * math.pi * i / sides
        zz = z
        for _ in range(3):
            hw, ymin, ymax = src.section(zz, maxx=maxx)
            cy = (ymin + ymax) / 2
            rx, ry = hw + pad, (ymax - ymin) / 2 + pad
            x, y = rx * math.cos(a), cy + ry * math.sin(a)
            zz = z + tilt * x
        r = 1 + rng.uniform(-jitter, jitter)
        pts.append(Vector((x * r, cy + (y - cy) * r, zz)))
    return pts


class Builder:
    def __init__(self, seed):
        self.bm = bmesh.new()
        self.wts = []          # per bmesh vertex: {bone: weight}
        self.rng = random.Random(seed)

    def vert(self, co, w):
        v = self.bm.verts.new(co)
        self.wts.append(w)
        return v

    def face(self, vs, mat):
        try:
            f = self.bm.faces.new(vs)
            f.material_index = mat
        except ValueError:
            pass

    def tube(self, rings, mat, weights, cap_top=False):
        """Bridge consecutive rings of equal length into an open tube (both sides visible: Unity
        culls back faces, so cloth gets an inner wall)."""
        def ring_verts():
            return [[self.vert(p, weights(p, ri / max(1, len(rings) - 1))) for p in ring] for ri, ring in enumerate(rings)]
        outer, inner = ring_verts(), ring_verts()      # bmesh refuses a second face on the same verts
        n = len(rings[0])
        for a, b in zip(outer, outer[1:]):
            for i in range(n):
                j = (i + 1) % n
                self.face([a[i], a[j], b[j], b[i]], mat)
        for a, b in zip(inner, inner[1:]):
            for i in range(n):
                j = (i + 1) % n
                self.face([b[i], b[j], a[j], a[i]], mat)
        return outer


def decimated_body(body, b):
    """Cut the mannequin down and copy it into the builder, skin material, weights kept."""
    bpy.context.view_layer.objects.active = body
    for o in bpy.context.selected_objects:
        o.select_set(False)
    body.select_set(True)
    d = body.modifiers.new("dec", "DECIMATE")
    d.ratio = DECIMATE
    d.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="dec")
    pts = world_verts(body)
    w = weights_of(body)
    vs = [b.vert(p, w[i]) for i, p in enumerate(pts)]
    for poly in body.data.polygons:
        b.face([vs[i] for i in poly.vertices], SKIN)


def garments(src, b, bones, sex):
    def bone(n):
        return bones[n]

    rng = b.rng
    hips = bone("B-hips").z
    knee = bone("B-shin.L").z
    waist = hips + 0.07

    # The kilt: top ring on the hips, hem a hand above the knee, flaring; the hem is ragged.
    levels = [waist, hips - 0.08, hips - 0.22, knee + 0.1]
    pads = [0.03, 0.055, 0.07, 0.09]
    rings = []
    for li, (z, pad) in enumerate(zip(levels, pads)):
        ring = ring_points(src, z, pad, 12, 0.03 if li else 0.01, rng)
        if li == len(levels) - 1:
            for p in ring:
                p.z += rng.uniform(-0.025, 0.02)
        rings.append(ring)

    def kilt_w(p, t):
        # Top ring rides the hips; lower down it follows the near thigh, split across the middle.
        side = min(1.0, max(0.0, 0.5 + p.x / 0.14))     # Blender +x is the mannequin's left
        leg = 0.55 * t
        return {"B-hips": 1 - leg, "B-thigh.L": leg * side, "B-thigh.R": leg * (1 - side)}

    b.tube(rings, CLOTH, kilt_w)

    # The belt: a knotted cord round the top of the kilt.
    belt = [ring_points(src, waist + 0.01, 0.042, 12, 0.0, rng), ring_points(src, waist - 0.025, 0.048, 12, 0.0, rng)]
    b.tube(belt, WRAP, lambda p, t: {"B-hips": 1.0})
    knot = Vector((0.07, min(p.y for p in belt[0]) - 0.012, waist - 0.02))
    tails = [knot + Vector((0.0, 0, -0.14)), knot + Vector((0.035, -0.005, -0.12))]
    for tail in tails:
        for flip in (False, True):
            a = b.vert(knot + Vector((-0.012, 0, 0)), {"B-hips": 1.0})
            c = b.vert(knot + Vector((0.012, 0, 0)), {"B-hips": 1.0})
            e = b.vert(tail, {"B-hips": 0.7, "B-thigh.L": 0.3})
            b.face([e, c, a] if flip else [a, c, e], WRAP)

    chest = bone("B-chest").z
    if sex == "F":
        # A chest wrap.
        top = chest + 0.1
        wrap = [ring_points(src, top, 0.014, 12, 0.02, rng, maxx=0.17), ring_points(src, top - 0.06, 0.02, 12, 0.02, rng, maxx=0.19),
                ring_points(src, top - 0.13, 0.016, 12, 0.015, rng, maxx=0.19)]
    else:
        # A sash from the right shoulder across to the left hip.
        mid = chest - 0.03
        wrap = [ring_points(src, mid + 0.05, 0.02, 14, 0.015, rng, tilt=-0.8),
                ring_points(src, mid - 0.04, 0.022, 14, 0.015, rng, tilt=-0.8)]
    b.tube(wrap, WRAP, lambda p, t: src.weights_at(p))


def bake(b, sex, bones):
    """Flat-shaded triangles: every corner its own vertex with the face normal. Flat arrays, so
    Unity's JsonUtility reads it: 3 floats a position or normal, 4 bone slots a vertex (-1 empty)."""
    bmesh.ops.triangulate(b.bm, faces=b.bm.faces[:])
    b.bm.verts.index_update()
    names = sorted(bones)
    index = {n: i for i, n in enumerate(names)}
    pos, nrm, bi, bw, sub = [], [], [], [], [[], [], []]
    for f in b.bm.faces:
        n = f.normal
        for v in f.verts:
            sub[f.material_index].append(len(pos) // 3)
            pos += [round(c, 5) for c in v.co]
            nrm += [round(c, 4) for c in n]
            w = sorted(b.wts[v.index].items(), key=lambda kv: -kv[1])[:4]
            s = sum(x for _, x in w) or 1.0
            w += [(None, 0.0)] * (4 - len(w))
            bi += [index[k] if k else -1 for k, _ in w]
            bw += [round(x / s, 4) for _, x in w]
    return {"sex": sex, "positions": pos, "normals": nrm, "boneIndex": bi, "boneWeight": bw,
            "tris0": sub[0], "tris1": sub[1], "tris2": sub[2], "materials": MATS,
            "boneNames": names, "bonePositions": [round(c, 5) for n in names for c in bones[n]],
            "triangles": sum(len(x) for x in sub) // 3}


def bone_heads(bones):
    return {k: [round(c, 5) for c in v] for k, v in bones.items()}


def build(sex):
    clear()
    bones, body = load(sex)
    src = Source(body)
    b = Builder(seed=7 if sex == "M" else 11)
    garments(src, b, bones, sex)
    decimated_body(body, b)
    data = bake(b, sex, bones)
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, f"Human{sex}.json"), "w") as fh:
        json.dump(data, fh, separators=(",", ":"))
    preview_mesh(b, sex)
    b.bm.free()
    return {"sex": sex, "triangles": data["triangles"], "verts": len(data["positions"]) // 3}


PREVIEW = {"Body Skin": (0.78, 0.55, 0.40), "Body Cloth": (0.86, 0.85, 0.78), "Body Wrap": (0.42, 0.52, 0.35)}


def preview_mesh(b, sex):
    """Leave the built body in the scene (posed on the rig) so it can be looked at and rendered."""
    for o in list(bpy.data.objects):
        if o.type == 'MESH':
            bpy.data.objects.remove(o, do_unlink=True)
    me = bpy.data.meshes.new(f"Human{sex}_Low")
    b.bm.to_mesh(me)
    for name in MATS:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = PREVIEW[name] + (1,)
        m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
        me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new(f"Human{sex}_Low", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def build_all():
    return {"M": build("M"), "F": build("F")}
