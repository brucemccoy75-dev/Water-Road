"""What the Reborn wear, fitted to the game's modular people and skinned to their skeleton.

    python3 reborn_wear.py [robe_m robe_f bound_m iron_m risen_f cleaver knife]     (needs the bpy module, or blender -b -P)

Each suit is built on a standing body (arms down), because cloth and rope only sit right on a body that is
standing; every vertex is then given bone weights and carried back to the rig's rest pose, so in the game it
comes out as it was built whenever the body stands like this, and follows the bones the rest of the time.

Written to Assets/WaterRoad/Resources/Reborn/<suit>.bytes (read by RebornWear.cs), not FBX: the bones and bind
poses are the game's own, so there is nothing for an importer to get wrong. The bodies come from
Assets/WaterRoad/Art/Quaternius. Colours are not in here: each part names a stuff (cloth, cord, iron, eye...)
and RebornWear gives it a material. The uv is (weave, shade): v is how open the spot is, baked below.
"""
import bpy, bmesh, math, os, random, struct, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
Q = ROOT + '/Assets/WaterRoad/Art/Quaternius/'
OUT = ROOT + '/Assets/WaterRoad/Resources/Reborn/'
FAR = 0.28      # share of the triangles left on the far level
SIDES = 'lr'


def smooth(x):
    x = min(1., max(0., x))
    return x * x * (3 - 2 * x)


def update():
    bpy.context.view_layer.update()


def link(o):
    bpy.context.scene.collection.objects.link(o)
    return o


def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


# ------------------------------------------------------------------ the body

class Human:
    """The modular body: outfit pieces R_/P_, bare body parts, all on one rig."""

    def __init__(s, female):
        s.female, s.o = female, {}
        sex = 'Female' if female else 'Male'
        new = imp(f'{Q}Outfits/{sex}_Ranger.fbx')
        s.rig = [o for o in new if o.type == 'ARMATURE'][0]
        for o in new:
            if o.type == 'MESH':
                s.o['R_' + o.name.split('_', 2)[2]] = o
        for path, pre in ((f'Outfits/{sex}_Peasant.fbx', 'P_'), (f'Bodies/Superhero_{sex}_FullBody.fbx', 'B_')):
            new = imp(Q + path)
            s.conform([o for o in new if o.type == 'ARMATURE'][0], [o for o in new if o.type == 'MESH'], pre)
        s.o['Body'] = s.o.pop([n for n in s.o if n.startswith('B_') and 'Eye' not in n][0])

    def conform(s, rig, meshes, pre):
        """Move meshes made on another rig's rest pose onto ours (what bind poses do in the game)."""
        update()

        def rec(b):
            if b.name in s.rig.data.bones:
                b.matrix = rig.matrix_world.inverted() @ s.rig.matrix_world @ s.rig.data.bones[b.name].matrix_local
                update()
            for c in b.children:
                rec(c)
        for b in rig.pose.bones:
            if not b.parent:
                rec(b)
        dg = bpy.context.evaluated_depsgraph_get()
        for o in meshes:
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
            o.modifiers.clear()
            o.data = me
            mw = o.matrix_world.copy()
            o.parent = s.rig
            o.matrix_world = mw
            o.modifiers.new('A', 'ARMATURE').object = s.rig
            s.o[pre + (o.name.split('_', 2)[2] if pre == 'P_' else o.name)] = o
        bpy.data.objects.remove(rig)

    # posing, in world directions (facing +Y, its left at -X)
    def bone(s, b):
        return s.rig.pose.bones[b]

    def pos(s, b):
        update()
        return s.rig.matrix_world @ s.bone(b).head

    def aim(s, b, to, child):
        d = (s.pos(child) - s.pos(b)).normalized()
        q = d.rotation_difference(Vector(to).normalized())
        x, w = s.bone(b), s.rig.matrix_world
        m = w @ x.matrix
        h = m.translation.copy()
        x.matrix = w.inverted() @ Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ m
        update()

    def arm(s, side, up, low):
        s.aim('upperarm_' + side, up, 'lowerarm_' + side)
        s.aim('lowerarm_' + side, low, 'hand_' + side)
        s.aim('hand_' + side, low, 'middle_01_' + side)

    def leg(s, side, up, low):
        f = (s.pos('ball_' + side) - s.pos('foot_' + side)).normalized()
        s.aim('thigh_' + side, up, 'calf_' + side)
        s.aim('calf_' + side, low, 'foot_' + side)
        s.aim('foot_' + side, f, 'ball_' + side)

    def stand(s, arms=((.28, .02, -1), (.13, .34, -1)), legs=.05):
        for side, k in (('l', -1), ('r', 1)):
            s.arm(side, *[(k * d[0], d[1], d[2]) for d in arms])
            s.leg(side, (k * legs, .02, -1), (k * legs * .6, -.04, -1))

    def bake(s, names):
        """The pieces wanted, standing, as plain meshes with their vertex groups; s.move carries rest to standing."""
        update()
        w = s.rig.matrix_world
        s.move = {b.name: np.array(w @ b.matrix @ s.rig.data.bones[b.name].matrix_local.inverted() @ w.inverted()) for b in s.rig.pose.bones}
        s.joint = {b.name: w @ b.head for b in s.rig.pose.bones}
        dg = bpy.context.evaluated_depsgraph_get()
        out = {}
        for n in names:
            o = s.o[n]
            e = o.evaluated_get(dg)
            me = bpy.data.meshes.new_from_object(e, preserve_all_data_layers=True, depsgraph=dg)
            me.transform(e.matrix_world)
            c = link(bpy.data.objects.new(n, me))
            if not c.vertex_groups:         # the names travel with the mesh; older Blenders leave them behind
                for g in o.vertex_groups:
                    c.vertex_groups.new(name=g.name)
            out[n] = c
        for o in list(s.o.values()):
            bpy.data.objects.remove(o)
        bpy.data.objects.remove(s.rig)
        s.w = out
        return out


def weights_of(o):
    names = {g.index: g.name for g in o.vertex_groups}
    return [{names[g.group]: g.weight for g in v.groups if g.weight > .001 and g.group in names} for v in o.data.vertices]


def keep(o, bones, also=lambda p: True):
    """Cut a piece down to the vertices that mostly follow one of these bones."""
    w = weights_of(o)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not (w[v.index] and max(w[v.index], key=w[v.index].get) in bones and also(v.co))], context='VERTS')
    bm.to_mesh(o.data)
    bm.free()


# ------------------------------------------------------------------ a suit: its parts, stuffs and weights

class Suit:
    def __init__(s, h):
        s.h, s.parts = h, []

    def add(s, o, stuff, weights=None, keepuv=False):
        """weights: a list per vertex, a function of a point, a bone name, or None for the ones it already has."""
        if weights is None:
            weights = weights_of(o)
        elif isinstance(weights, str):
            weights = [{weights: 1.}] * len(o.data.vertices)
        elif callable(weights):
            weights = [weights(v.co) for v in o.data.vertices]
        o.vertex_groups.clear()
        groups = {}
        for i, w in enumerate(weights):
            for b, k in w.items():
                if b not in groups:
                    groups[b] = o.vertex_groups.new(name=b)
                groups[b].add([i], k, 'REPLACE')
        o['stuff'], o['keepuv'] = stuff, keepuv
        s.parts.append(o)
        return o

    def near(s, objs, k=6):
        """Weights taken from the closest vertices of these pieces."""
        pts, ws = [], []
        for o in objs:
            pts += [v.co.copy() for v in o.data.vertices]
            ws += weights_of(o)
        t = KDTree(len(pts))
        for i, p in enumerate(pts):
            t.insert(p, i)
        t.balance()

        def f(p):
            out, tot = {}, 0.
            for _, i, d in t.find_n(p, k):
                g = 1 / (d * d + 1e-5)
                tot += g
                for b, x in ws[i].items():
                    out[b] = out.get(b, 0) + g * x
            return {b: x / tot for b, x in out.items()}
        return f

    def skirt(s):
        """Cloth below the belt: the pelvis, then soon the legs (or a lifted thigh comes through), each side its
        own, the middle shared. The hem trails the shins a little."""
        j = s.h.joint
        hip, knee = j['thigh_l'].z + .07, j['calf_l'].z

        def f(p):
            leg = smooth((hip - p.z) / .17)
            r = smooth((p.x + .15) / .30)
            c = .5 * smooth((knee + .08 - p.z) / .34)
            w = {'pelvis': 1 - leg, 'thigh_l': leg * (1 - r) * (1 - c), 'calf_l': leg * (1 - r) * c, 'thigh_r': leg * r * (1 - c), 'calf_r': leg * r * c}
            return {b: x for b, x in w.items() if x > .001}
        return f


def even(o, weights, times=6):
    """Smooth weights over the mesh, so cloth hanging free of the body doesn't tear between two bones."""
    nb = [set() for _ in o.data.vertices]
    for e in o.data.edges:
        a, b = e.vertices
        nb[a].add(b)
        nb[b].add(a)
    for _ in range(times):
        new = []
        for i, w in enumerate(weights):
            m = {b: x * .5 for b, x in w.items()}
            for j in nb[i]:
                for b, x in weights[j].items():
                    m[b] = m.get(b, 0) + .5 * x / len(nb[i])
            new.append(m if nb[i] else w)
        weights = new
    return weights


# ------------------------------------------------------------------ cloth, rope, iron

def tree(objs):
    vs, fs = [], []
    for o in objs:
        n = len(vs)
        vs += [v.co.copy() for v in o.data.vertices]
        fs += [[n + i for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(vs, fs)


def mesh(name, vs, fs, uvs=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in vs], [], fs)
    if uvs:
        lay = me.uv_layers.new(name='uv')
        for p, q in zip(me.polygons, uvs):
            for l, uv in zip(p.loop_indices, q):
                lay.data[l].uv = uv
    me.update()
    return link(bpy.data.objects.new(name, me))


def drape(name, objs, z0, z1, center, prof, margin=.015, rows=14, n=48, pleat=.05, npl=13, gap=None, tatter=0, seed=1, soft=2.5, foot=None, ell=1., hug=0.):
    """Cloth hung over objs from height z0 down to z1. prof(t): the least radius. gap=(angle, halfwidth(t)): an
    opening (90 degrees is the front), the columns spread round the rest. Folds deepen toward the hem."""

    def angle(t, j):
        if gap is None:
            return 2 * math.pi * j / n
        w = gap[1](t)
        return gap[0] + w + (2 * math.pi - 2 * w) * j / (n - 1)

    rng = random.Random(seed)
    t_ = tree(objs)
    rad, cs = np.zeros((rows, n)), []
    ph = [rng.uniform(0, 6.28) for _ in range(4)]
    for i in range(rows):
        t = i / (rows - 1)
        z = z0 + (z1 - z0) * t
        c = Vector(center) if foot is None else Vector(center).lerp(Vector(foot), t)
        c.z = z
        cs.append(c)
        for j in range(n):
            a = angle(t, j)
            r = 0
            for dz in (-.02, 0, .02):
                for da in (-.04, .04):
                    d = Vector((math.cos(a + da), math.sin(a + da), 0))
                    hit = t_.ray_cast(c + d * 1.2 + Vector((0, 0, dz)), -d, 1.2)
                    if hit[0] is not None:
                        r = max(r, 1.2 - hit[3] + margin)
            rad[i, j] = r
    for i in range(1, rows):
        rad[i] = np.maximum(rad[i], rad[i - 1] - hug * (z0 - z1) / (rows - 1))
    k = 8
    ker = np.array([math.exp(-(x / soft) ** 2) for x in range(-k, k + 1)])
    ker /= ker.sum()
    for i in range(rows):
        def blur(x):
            return np.convolve(np.pad(x, k, 'wrap' if gap is None else 'edge'), ker, 'valid')
        rad[i] = np.maximum(blur(np.maximum(rad[i], blur(rad[i]))), rad[i])
    vs = []
    for i in range(rows):
        t = i / (rows - 1)
        for j in range(n):
            a = angle(t, j)
            r = max(rad[i, j], prof(t) / math.sqrt(math.cos(a) ** 2 + (math.sin(a) / ell) ** 2))
            f = .6 * math.sin(npl * a + ph[0] + .6 * math.sin(3 * a + ph[1])) + .4 * math.sin((npl * 2 - 5) * a + ph[2] + t)
            r *= 1 + pleat * min(1, t * 1.6) * (f * .5 + .5)
            z = cs[i].z
            if tatter and i == rows - 1:
                z += tatter * (max(0, math.sin(17 * a + ph[3])) + max(0, math.sin(29 * a + ph[1]))) * .6
            vs.append((cs[i].x + math.cos(a) * r, cs[i].y + math.sin(a) * r, z))
    fs = []
    for i in range(rows - 1):
        for j in range(n if gap is None else n - 1):
            q = (j + 1) % n
            fs.append((i * n + j, (i + 1) * n + j, (i + 1) * n + q, i * n + q))
    return mesh(name, vs, fs)


def sleeve(h, side, rad, rows=9, n=14, droop=.7):
    """A sleeve that opens toward the cuff and hangs back from the wrist. Returns (object, weights)."""
    j = h.joint
    a, e, w = j['upperarm_' + side], j['lowerarm_' + side], j['hand_' + side]
    a = a.lerp(j['clavicle_' + side], .15)
    l1, l2 = (e - a).length, (w - e).length
    cs, rs, us = [], [], []
    for i in range(rows):
        d = (l1 + l2) * i / (rows - 1)
        u = d / l1 if d < l1 else 1 + (d - l1) / l2
        k = int(min(1, u))
        cs.append(a.lerp(e, u) if u < 1 else e.lerp(w, u - 1))
        rs.append(rad[k] + (rad[k + 1] - rad[k]) * smooth(u - k))
        us.append(u)
    cs = [cs[0]] + [(cs[i - 1] + cs[i] * 2 + cs[i + 1]) / 4 for i in range(1, rows - 1)] + [cs[-1]]
    vs, ws = [], []
    for i in range(rows):
        t = (cs[min(rows - 1, i + 1)] - cs[max(0, i - 1)]).normalized()
        x = t.cross(Vector((0, 1, 0))).normalized()
        up = x.cross(t).normalized()
        up = up if up.y > 0 else -up
        ex = max(0, rs[i] - rad[0])
        c = cs[i] - up * ex * droop
        for k in range(n):
            g = 2 * math.pi * k / n
            r = rs[i] * (1 + .05 * i / rows * math.sin(5 * g + 1))
            vs.append(c + x * math.cos(g) * r * (1 - .25 * min(1, ex / .08)) + up * math.sin(g) * r * (1 + .3 * min(1, ex / .08)))
            low = smooth((us[i] - .75) / .5)
            top = .35 * smooth(1 - us[i] / .35)
            ws.append({b: q for b, q in (('clavicle_' + side, top), ('upperarm_' + side, (1 - low) * (1 - top)), ('lowerarm_' + side, low)) if q > .001})
    fs = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(rows - 1) for k in range(n)]
    if side == 'l':
        fs = [f[::-1] for f in fs]
    return mesh('sleeve_' + side, vs, fs), ws


def tube(name, strands, r, sides=5, cyclic=False, step=.045, lay=8., taper=None):
    """Rope: a round tube with the twist left to the texture (u round it, v along it, one turn every lay radii)."""
    vs, fs, uvs = [], [], []
    for pts in strands:
        pts = [Vector(p) for p in pts]
        loop = pts + [pts[0]] if cyclic else pts
        q = [loop[0]]
        acc = 0.
        for a, b in zip(loop, loop[1:]):
            acc += (b - a).length
            if acc >= step:
                q.append(b)
                acc = 0.
        if (q[-1] - loop[-1]).length > step * .3:
            q.append(loop[-1])
        elif len(q) > 1:
            q[-1] = loop[-1]
        if cyclic:
            q = q[:-1]
        n = len(q)
        if n < 2:
            continue
        tan = [(q[(i + 1) % n if cyclic else min(n - 1, i + 1)] - q[i - 1 if cyclic else max(0, i - 1)]).normalized() for i in range(n)]
        u = tan[0].orthogonal().normalized()
        base, d, ds = len(vs), 0., []
        for i in range(n):
            u = (u - tan[i] * u.dot(tan[i])).normalized()
            v = tan[i].cross(u)
            k = r * (taper(i / (n - 1)) if taper else 1)
            for c in range(sides):
                a = 2 * math.pi * c / sides
                vs.append(q[i] + (u * math.cos(a) + v * math.sin(a)) * k)
            ds.append(d / (r * lay))
            d += (q[(i + 1) % n] - q[i]).length
        ds.append(round(d / (r * lay)) if cyclic else d / (r * lay))
        for i in range(n if cyclic else n - 1):
            for c in range(sides):
                e, m = (c + 1) % sides, (i + 1) % n
                fs.append((base + i * sides + c, base + i * sides + e, base + m * sides + e, base + m * sides + c))
                uvs.append(((c / sides, ds[i]), ((c + 1) / sides, ds[i]), ((c + 1) / sides, ds[i + 1]), (c / sides, ds[i + 1])))
        if not cyclic:
            for ring, k in ((range(sides), 0), (range(sides), n - 1)):
                f = [base + k * sides + c for c in ring]
                fs.append(tuple(f[::-1] if k == 0 else f))
                uvs.append([(0, 0)] * sides)
    return mesh(name, vs, fs, uvs)


def soften(p, n=2, cyc=False):
    for _ in range(n):
        p = [(p[i - 1] + p[i] * 2 + p[(i + 1) % len(p)]) / 4 if cyc or 0 < i < len(p) - 1 else p[i] for i in range(len(p))]
    return p


def ring(objs, c, normal, lift, n=48, reach=.6):
    """A loop lying on the surface of objs, in the plane through c."""
    t, nrm = tree(objs), Vector(normal).normalized()
    u = (Vector((1, 0, 0)) - nrm * nrm.x).normalized()
    v = nrm.cross(u)
    out, last = [], .1
    for i in range(n):
        a = 2 * math.pi * i / n
        d = u * math.cos(a) + v * math.sin(a)
        hit = t.ray_cast(c + d * reach, -d, reach)
        last = reach - hit[3] if hit[0] is not None else last
        out.append(c + d * (last + lift))
    return soften(out, 3, True)


def wind(objs, a, b, turns, lift, phase=0., reach=.13, n=18):
    """A helix wound on the limb between a and b."""
    t = tree(objs)
    ax = (b - a).normalized()
    u = ax.orthogonal().normalized()
    v = ax.cross(u)
    out, last = [], .05
    for i in range(int(turns * n) + 1):
        s = i / int(turns * n)
        c = a.lerp(b, s)
        g = phase + 2 * math.pi * turns * s
        d = u * math.cos(g) + v * math.sin(g)
        hit = t.ray_cast(c + d * reach, -d, reach)
        r = reach - hit[3] if hit[0] is not None else last
        r = min(r, last * 1.6) if i else r
        last = r
        out.append(c + d * (r + lift))
    return soften(out, 1)


def front(t, x, z):
    hit = t.ray_cast(Vector((x, 1.2, z)), Vector((0, -1, 0)), 2)
    return hit[0]


def ball(name, c, sc, sub=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for v in me.vertices:
        v.co = Vector(c) + Vector((v.co.x * sc[0], v.co.y * sc[1], v.co.z * sc[2]))
    return link(bpy.data.objects.new(name, me))


def tassel(suit, top, w, length=.10, r=.018):
    suit.add(ball('knot', top, (r, r, r), 1), 'cord', w)
    suit.add(tube('tassel', [[top, top - Vector((0, 0, length * .5)), top - Vector((0, 0, length))]], r, 6, step=.02, lay=5, taper=lambda t: .55 + .6 * t), 'cord', w)


def eyes(suit, w=(.016, .008, .0085), out=.004):
    """Two lit almonds a hair proud of the real eyes, so they read across a clearing."""
    pts = np.array([v.co for v in suit.h.w['B_Eyes'].data.vertices])
    z, y, x = pts[:, 2].mean(), pts[:, 1].max(), np.abs(pts[:, 0]).mean()
    for k in (-1, 1):
        suit.add(ball('eye', (k * x, y - w[1] + out, z), w, 2), 'eye', 'Head')
    return x, y, z


def deep_hood(o, fwd, scale, peak):
    """The Ranger's hood let out: larger, the brim pulled forward and down."""
    co = np.array([v.co for v in o.data.vertices])
    lo, hi = co.min(0), co.max(0)
    c = (lo + hi) / 2
    for v in o.data.vertices:
        p = v.co
        h = (p.z - lo[2]) / (hi[2] - lo[2])
        f = max(0, (p.y - c[1]) / (hi[1] - c[1]))
        k = 1 + (scale - 1) * min(1, h * 2.5)
        p.x = c[0] + (p.x - c[0]) * k
        p.y = c[1] + (p.y - c[1]) * k
        p.z = lo[2] + (p.z - lo[2]) * (1 + (scale - 1) * .6)
        p.y += fwd * f ** 1.5 * min(1, h * 2)
        p.y -= peak * max(0, (c[1] - p.y) / (c[1] - lo[1])) * max(0, h - .55) * 2
    o.data.update()


def belt(suit, over, z, r, tilt=.04, x=-.06):
    """Two turns of cord round the waist and a knot; returns where the ends fall from."""
    c = Vector((0, suit.h.joint['pelvis'].y, z))
    for k in (0, 1):
        suit.add(tube('belt', [ring(over, c + Vector((0, 0, k * r * 2.1)), (tilt * (1 - 2 * k), 0, 1), r * .9)], r, cyclic=True, step=.05), 'cord', suit.near(over))
    p = front(tree(over), x, z) + Vector((0, r * 1.5, r))
    suit.add(ball('beltknot', p, (r * 2, r * 1.5, r * 1.8), 1), 'cord', 'pelvis')
    return p


def fall(suit, p, over, dx, length, r):
    """A cord end hanging down the front of the skirt."""
    t, out = tree(over), []
    for i in range(12):
        k = i / 11
        x, z = p.x + dx * k + .01 * math.sin(k * 5), p.z - length * k
        g = front(t, x, z)
        out.append(Vector((x, max(g.y + r * 1.9, p.y - .02 * k) if g else p.y, z)))
    out = soften(out, 2)
    w = suit.skirt()
    suit.add(tube('fall', [out], r), 'cord', w)
    tassel(suit, out[-1], w(out[-1]) and w, r=r * 1.6)


def skirt(suit, over, top, bottom, gap=None, flare=.36, lead=0., **k):
    j = suit.h.joint
    hip, f = (j['thigh_l'] + j['thigh_r']) / 2, (j['foot_l'] + j['foot_r']) / 2
    return drape('skirt', over, top, bottom, (hip.x, hip.y, 0), lambda t: .14 + (flare - .14) * t ** .8, foot=(f.x * .7, f.y * .7 + lead, 0), gap=gap, ell=.86, **k)


def cape(suit, over, z0, z1, r0=.085, r1=.25, stuff='mantle', **k):
    n = suit.h.joint['neck_01']
    k = {**dict(pleat=.035, npl=9, rows=9, margin=.018, ell=.8, n=36), **k}
    o = drape('cape', over, z0, z1, (n.x, n.y + .005, 0), lambda t: r0 + (r1 - r0) * t ** .7, **k)
    near = suit.near(over)
    return suit.add(o, stuff, even(o, [near(v.co) for v in o.data.vertices]))


# ------------------------------------------------------------------ the suits

def robe(female):
    """Acolytes, adepts, the surgeons: a robe to the ground, a deep hood over a mantle, and a purple cord."""
    h = Human(female)
    h.stand()
    w = h.bake(['Body', 'B_Eyes', 'R_Body', 'R_Legs', 'R_Feet_Boots', 'R_Head_Hood', 'R_Arms'])
    s = Suit(h)
    sk = skirt(s, [w['R_Body'], w['R_Legs'], w['R_Feet_Boots']], 1.08, .03, npl=15, margin=.02, pleat=.09, tatter=.02, n=54, rows=15)
    s.add(sk, 'cloth', s.skirt())
    sl = []
    for side in SIDES:
        o, ws = sleeve(h, side, (.082, .098, .15))
        sl.append(s.add(o, 'cloth', ws))
    hood = w['R_Head_Hood']
    deep_hood(hood, .055, 1.10, .06)
    s.add(hood, 'mantle')
    neck = h.joint['neck_01'].z
    cape(s, [w['R_Body'], *sl], neck + .035, neck - .27, tatter=.025)
    over = [w['R_Body'], sk]
    p = belt(s, over, h.joint['pelvis'].z + .07, .015)
    fall(s, p, [sk], -.05, .46, .012)
    fall(s, p, [sk], .035, .58, .012)
    eyes(s)
    return s


def bound():
    """The rare one: no robe, a bare grey body wound in rope, more rope over the eyes, and the eyes burning through."""
    h = Human(False)
    h.stand(arms=((.34, .02, -1), (.16, .42, -1)))
    w = h.bake(['Body', 'B_Eyes', 'P_Legs'])
    s = Suit(h)
    j, body, legs = h.joint, w['Body'], w['P_Legs']
    head = body.copy()
    head.data = body.data.copy()
    link(head)
    keep(head, ('Head', 'neck_01'))
    torso = body.copy()
    torso.data = body.data.copy()
    link(torso)
    trunk = ('spine_01', 'spine_02', 'spine_03', 'neck_01', 'pelvis', 'clavicle_l', 'clavicle_r', 'upperarm_l', 'upperarm_r', 'lowerarm_l', 'lowerarm_r')
    keep(torso, trunk, lambda p: p.z > .92 or abs(p.x) > .24)
    m = torso.modifiers.new('D', 'DECIMATE')
    m.ratio = min(1, 1900 / max(1, sum(len(p.vertices) - 2 for p in torso.data.polygons)))
    s.add(torso, 'skin', keepuv=True)
    sk = skirt(s, [legs], 1.08, .56, flare=.225, margin=.03, npl=9, pleat=.07, tatter=.09, rows=8, n=40)
    s.add(sk, 'cloth', s.skirt())
    skin = s.near([body])
    arms = torso.copy()
    arms.data = torso.data.copy()
    arms.modifiers.clear()
    link(arms)
    keep(arms, trunk[7:])
    for k, side in ((-1, 'l'), (1, 'r')):
        a, e, q = j['upperarm_' + side], j['lowerarm_' + side], j['hand_' + side]
        s.add(tube('forearm', [wind([arms], e.lerp(q, .14), e.lerp(q, .94), 8, .006, .4)], .0105, 4, step=.04), 'cord', skin)
        s.add(tube('forearm2', [wind([arms], e.lerp(q, .88), e.lerp(q, .12), 3, .021, 2)], .009, 4), 'hot', skin)
        s.add(tube('upper', [wind([arms], a.lerp(e, .44), a.lerp(e, .80), 4, .007, 1)], .0105, 4), 'cord', skin)
        tail = [q + Vector((.012 * math.sin(i * .6), -.045 - .005 * i, -.03 * i)) for i in range(10)]
        s.add(tube('tail', [soften(tail)], .009), 'cord', 'lowerarm_' + side)
        tassel(s, tail[-1], 'lowerarm_' + side, .07, .013)
    trunkonly = torso.copy()
    trunkonly.data = torso.data.copy()
    trunkonly.modifiers.clear()
    link(trunkonly)
    keep(trunkonly, trunk[:7] + ('upperarm_l', 'upperarm_r'), lambda p: abs(p.x) < .23)
    near = s.near([trunkonly])

    def still(p):       # ropes round the chest stay with it when an arm goes up
        q = {b: x for b, x in near(p).items() if 'arm' not in b}
        n = sum(q.values())
        return {b: x / n for b, x in q.items()} if n > .05 else {'spine_03': 1.}
    c = j['spine_03']
    for d in (-.022, 0, .022):
        for k in (-1, 1):
            s.add(tube('cross', [ring([trunkonly], c + Vector((0, 0, .03 + d)), (k * .95, 0, 1), .009, 64, .5)], .0115, 5, True), 'cord' if d else 'hot', still)
    for i in range(6):
        z = j['pelvis'].z + .095 + i * .022
        s.add(tube('waist', [ring([trunkonly, legs, sk], Vector((0, j['pelvis'].y, z)), (.03 * (-1) ** i, 0, 1), .010)], .0115, 5, True, .05), 'hot' if i == 3 else 'cord', still)
    p = belt(s, [trunkonly, legs, sk], j['pelvis'].z + .08, .012, x=.05)
    fall(s, p, [sk, legs], .03, .42, .011)
    fall(s, p, [sk, legs], -.02, .30, .011)
    for i in range(4):
        s.add(tube('neck', [ring([head, trunkonly], j['neck_01'].lerp(j['Head'], .05 + i * .3), (0, -.25, 1), .008, 36, .3)], .0100, 5, True, .035), 'cord', skin)
    pts = np.array([v.co for v in w['B_Eyes'].data.vertices])
    hc = Vector((0, j['Head'].y + .01, pts[:, 2].mean()))
    for dz, t in ((-.036, .05), (-.021, -.04), (.020, .05), (.035, -.03), (.050, .04)):
        s.add(tube('blind', [ring([head], hc + Vector((0, 0, dz)), (t, .06, 1), .006, 36, .35)], .0092, 5, True, .035), 'cord', 'Head')
    s.add(tube('blindx', [ring([head], hc + Vector((0, 0, .02)), (.32, 0, 1), .015, 36, .35)], .009, 5, True, .035), 'cord', 'Head')
    back = hc + Vector((.02, -.13, -.02))
    for k in (-1, 1):
        s.add(tube('blindtail', [[back + Vector((k * (.01 + .006 * i), -.012 * math.sin(i * .5), -.03 * i)) for i in range(8)]], .0085, 4), 'cord', 'Head')
    x, y, z = eyes(s, (.021, .010, .0085), .008)
    return s


def iron_face(suit):
    """An iron face with no seam at the edge: the head's own front let out, evened, and cut by two lit slits."""
    h = suit.h
    pts = np.array([v.co for v in h.w['B_Eyes'].data.vertices])
    ex, ey, ez = np.abs(pts[:, 0]).mean(), pts[:, 1].mean(), pts[:, 2].mean()
    head = h.w['Body'].copy()
    head.data = h.w['Body'].data.copy()
    link(head)
    keep(head, ('Head', 'neck_01'))
    t = tree([head])
    nx, nz, half = 25, 35, .078
    z0, z1 = ez - .112, ez + .075
    xs, zs = np.linspace(-half, half, nx), np.linspace(z0, z1, nz)
    y = np.full((nz, nx), np.nan)
    ok = np.zeros((nz, nx), bool)
    for i, z in enumerate(zs):
        u = (z - ez) / .112 if z < ez else 0
        lim = half * math.sqrt(max(0, 1 - u * u * .72))
        for k, x in enumerate(xs):
            g = front(t, x, z)
            if g:
                y[i, k] = g.y
                ok[i, k] = abs(x) < lim + .001 and g.y > ey - .075
    y = np.where(np.isnan(y), np.nanmin(y), y)
    for it in range(22):
        p = np.pad(y, 1, 'edge')
        m = (p[:-2, 1:-1] + p[2:, 1:-1] + p[1:-1, :-2] + p[1:-1, 2:]) / 4
        y = np.maximum(m, y - .003) if it < 17 else (m + y) / 2
    y += .013
    vs = [(x, y[i, k], z) for i, z in enumerate(zs) for k, x in enumerate(xs)]
    fs = [(i * nx + k, (i + 1) * nx + k, (i + 1) * nx + k + 1, i * nx + k + 1)[::1] for i in range(nz - 1) for k in range(nx - 1)
          if ok[i, k] and ok[i + 1, k] and ok[i, k + 1] and ok[i + 1, k + 1]]
    face = mesh('mask', vs, fs)
    if face.data.polygons[0].normal.y < 0:
        face.data.flip_normals()
    suit.add(face, 'iron', 'Head')
    ft = tree([face])

    def ribbon(name, line, width, stuff):
        v, f = [], []
        for i, (x, z) in enumerate(line):
            a, b = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
            d = Vector((b[0] - a[0], 0, b[1] - a[1])).normalized()
            n_ = Vector((-d.z, 0, d.x)) * width * (math.sin(math.pi * (.12 + .76 * i / (len(line) - 1))) if stuff == 'eye' else 1)
            for k in (-1, 1):
                q = Vector((x, 0, z)) + n_ * k
                g = front(ft, q.x, q.z)
                v.append(Vector((q.x, (g.y if g else y.max()) + .0022, q.z)))
            if i:
                n = len(v)
                f.append((n - 4, n - 3, n - 1, n - 2))
        o = mesh(name, v, f)
        if o.data.polygons[0].normal.y < 0:
            o.data.flip_normals()
        suit.add(o, stuff, 'Head')
    for k in (-1, 1):
        ribbon('slit', [(k * (ex + (i / 8 - .5) * .046), ez + (i / 8 - .5) * .010) for i in range(9)], .0062, 'eye')
        ribbon('tear', [(k * (ex + .001 * math.sin(i)), ez - .014 - .055 * i / 8) for i in range(9)], .0016, 'seam')
    ribbon('brow', [(.0012 * math.sin(i * 1.9), z0 + .012 + (z1 - z0 - .02) * i / 16) for i in range(17)], .0022, 'seam')


def iron():
    """Wardens and the Keeper: a one-piece iron face and breastplate, and a robe split for walking."""
    h = Human(False)
    h.stand(arms=((.34, .0, -1), (.18, .36, -1)), legs=.10)
    w = h.bake(['Body', 'B_Eyes', 'R_Body', 'R_Arms', 'R_Legs', 'R_Feet_KneePads', 'R_Feet_Boots', 'R_Head_Hood', 'R_Acc_Pauldron'])
    s = Suit(h)
    j = h.joint
    hood = w['R_Head_Hood']
    deep_hood(hood, .035, 1.09, .05)
    s.add(hood, 'mantle')
    iron_face(s)
    # The Ranger's one pauldron, larger, and its mirror image on the other shoulder.
    pa = w['R_Acc_Pauldron']
    c = Vector(np.mean([v.co for v in pa.data.vertices], 0))
    side = 'r' if c.x > 0 else 'l'
    for v in pa.data.vertices:
        v.co = c + (v.co - c) * 1.22 + Vector((.012 * (1 if c.x > 0 else -1), 0, .014))
    pb = pa.copy()
    pb.data = pa.data.copy()
    link(pb)
    swap = lambda b: b[:-1] + ('l' if b[-1] == 'r' else 'r') if b[-2:] in ('_l', '_r') else b
    ws = [{swap(b): x for b, x in q.items()} for q in weights_of(pa)]
    for v in pb.data.vertices:
        v.co.x = -v.co.x
    pb.data.flip_normals()
    for o, q in ((pa, None), (pb, ws)):
        o.modifiers.new('D', 'DECIMATE').ratio = .5
        s.add(o, 'iron', q)
    plate = drape('plate', [w['R_Body']], 1.415, 1.10, (0, j['spine_02'].y, 0), lambda t: .02, margin=.02, rows=11, n=40, pleat=0, hug=.42, soft=3)
    trunk = s.near([w['R_Body']], 12)
    s.add(plate, 'iron', even(plate, [trunk(v.co) for v in plate.data.vertices], 10))
    t = tree([plate])

    def seam(line, r):
        pts = [front(t, x, z) for x, z in line]
        s.add(tube('seam', [[p + Vector((0, r * .3, 0)) for p in pts if p]], r, 4, step=.018), 'seam', trunk)
    seam([(.002 * math.sin(i * 2), 1.12 + i * .0145) for i in range(20)], .004)
    for k in (-1, 1):
        seam([(k * i * .0125, 1.33 + .0035 * i) for i in range(11)], .0033)
        seam([(k * i * .0110, 1.20 - .0028 * i) for i in range(11)], .0033)
    legs = [w['R_Body'], w['R_Legs']]
    full = legs + [w['R_Feet_KneePads'], w['R_Feet_Boots']]
    sk = skirt(s, full, 1.10, .10, flare=.33, margin=.028, npl=11, pleat=.08, gap=(math.pi / 2, lambda t: .25 + .42 * t), tatter=.05, rows=12, n=50)
    s.add(sk, 'dark', s.skirt())
    t2, vs, rows, cols = tree(legs), [], 11, 7
    for i in range(rows):
        z = 1.10 - .66 * i / (rows - 1)
        for k in range(cols):
            x = (-.5 + k / (cols - 1)) * (.17 + .05 * i / rows)
            hits = [front(t2, x * m, z) for m in (-1, 0, 1)]
            y = max([q.y for q in hits if q] or [.05])
            vs.append(Vector((x, max(y, vs[-cols].y if i else 0) + (.014 if i == 0 else .003), z - (.05 * (1 - abs(k - 3) / 3) if i == rows - 1 else 0))))
    tab = mesh('tabard', vs, [(i * cols + k, i * cols + k + 1, (i + 1) * cols + k + 1, (i + 1) * cols + k)[::-1] for i in range(rows - 1) for k in range(cols - 1)])
    if tab.data.polygons[0].normal.y < 0:
        tab.data.flip_normals()
    s.add(tab, 'mantle', s.skirt())
    neck = j['neck_01'].z
    cape(s, [plate, w['R_Arms'], w['R_Body']], neck + .035, neck - .09, r1=.15, rows=6, margin=.012, npl=7)
    p = belt(s, [plate, sk, tab], 1.075, .017)
    fall(s, p, [tab, sk], -.03, .36, .013)
    armw = s.near([w['R_Arms']])
    for side in SIDES:
        a, e = j['upperarm_' + side], j['lowerarm_' + side]
        s.add(tube('armcord', [wind([w['R_Arms']], a.lerp(e, .55), a.lerp(e, .9), 3.5, .007, 1, .15)], .0105, 5), 'cord', armw)
    return s


def risen():
    """Ezra on her feet: a torn gown that hangs below them, light in the cracks, and a ring of iron nothing holds up."""
    h = Human(True)
    h.stand(arms=((.45, .10, -1), (.40, .55, -.6)), legs=.03)
    for side in SIDES:
        h.aim('foot_' + side, (0, .45, -1), 'ball_' + side)
    w = h.bake(['Body', 'B_Eyes', 'R_Body'])
    s = Suit(h)
    j, body, rb = h.joint, w['Body'], w['R_Body']
    limbs = body.copy()
    limbs.data = body.data.copy()
    link(limbs)
    parts = [a + b for a in ('upperarm_', 'lowerarm_', 'hand_', 'thigh_', 'calf_', 'foot_', 'ball_') for b in SIDES]
    keep(limbs, parts, lambda p: p.z > .9 or p.z < h.joint['calf_l'].z + .05)      # the gown hides the thighs
    limbs.modifiers.new('D', 'DECIMATE').ratio = min(1, 2200 / sum(len(p.vertices) - 2 for p in limbs.data.polygons))
    s.add(limbs, 'skin', keepuv=True)
    low = body.copy()
    low.data = body.data.copy()
    link(low)
    keep(low, ('thigh_l', 'thigh_r', 'calf_l', 'calf_r'))
    hipz = j['pelvis'].z
    sk = skirt(s, [rb, low], hipz + .07, -.10, flare=.33, npl=13, pleat=.13, tatter=.14, lead=-.08, gap=(math.pi / 2 + .25, lambda t: max(0, t - .12) * .42), rows=16, n=54)
    s.add(sk, 'cloth', s.skirt())
    sk2 = skirt(s, [rb, low], hipz + .05, -.02, flare=.27, npl=11, pleat=.10, tatter=.10, lead=-.08, rows=11, n=40, margin=.004)
    s.add(sk2, 'dark', s.skirt())
    neck = j['neck_01'].z
    cape(s, [rb, body], neck - .03, neck - .20, r0=.075, r1=.15, rows=6, npl=7, margin=.012, stuff='cloth')
    trunk = s.near([rb])
    for i in range(3):
        s.add(tube('sash', [ring([rb, sk], Vector((0, j['pelvis'].y, hipz + .05 + i * .024)), (.04 * (-1) ** i, 0, 1), .011)], .012, 5, True, .05), 'cord', trunk)
    p = front(tree([rb, sk]), .06, hipz + .06) + Vector((0, .02, 0))
    fall(s, p, [sk, rb, sk2], .05, .55, .012)
    fall(s, p, [sk, rb, sk2], -.01, .42, .012)
    skin = s.near([body])
    for side in SIDES:
        a, e = j['upperarm_' + side], j['lowerarm_' + side]
        s.add(tube('armcord', [wind([limbs], a.lerp(e, .62), a.lerp(e, .86), 3, .006, 1, .12)], .0085, 5), 'cord', skin)
    # Cracks: thin lit lines wandering up the hands and forearms, and down from the eyes.
    t = tree([body])
    rng = random.Random(7)

    def crack(start, heading, steps, width, stay):
        p, d, left, right = start, heading.normalized(), [], []
        for i in range(steps):
            q, n, _, _ = t.find_nearest(p)
            if q is None or not stay(q):
                break
            d = (d - n * d.dot(n)).normalized()
            k = n.cross(d) * width * (1 - i / steps * .7)
            left.append(q + n * .0016 + k)
            right.append(q + n * .0016 - k)
            turn = Matrix.Rotation(rng.uniform(-.9, .9), 3, n)
            d = (turn @ d * .6 + heading.normalized() * .55).normalized()
            p = q + d * rng.uniform(.008, .018)
        if len(left) > 2:
            m = len(left)
            o = mesh('crack', left + right, [(i, i + 1, m + i + 1, m + i) for i in range(m - 1)])
            suitw = skin
            s.add(o, 'seam', suitw)
    for side in SIDES:
        e, q = j['lowerarm_' + side], j['hand_' + side]
        ax = (e - q).normalized()
        u = ax.orthogonal().normalized()
        for i in range(9):
            off = Matrix.Rotation(i * .698, 3, ax) @ u
            crack(q.lerp(j['middle_01_' + side], rng.uniform(-.1, .9)) + off * .05, ax, 9 + i % 5 * 3, .0016, lambda p: True)
    x, y, z = eyes(s, (.017, .008, .009), .004)
    for k in (-1, 1):
        for dx, ln in ((-.010, 7), (.002, 11), (.013, 6)):
            crack(Vector((k * (x + dx), y + .01, z - .014)), Vector((k * dx * 4, 0, -1)), ln, .0013, lambda p: True)
    c = j['Head'] + Vector((0, -.17, .12))
    around = lambda r, dy=0: [c + Vector((math.cos(2 * math.pi * i / 40) * r, dy, math.sin(2 * math.pi * i / 40) * r)) for i in range(40)]
    s.add(tube('halo', [around(.205)], .0105, 6, True, .02), 'iron', 'Head')
    s.add(tube('haloglow', [around(.187, .002)], .0036, 4, True, .02), 'eye', 'Head')
    for k in range(11):
        a = math.radians(-60 + k * 30)
        d = Vector((math.cos(a), 0, math.sin(a)))
        s.add(tube('spike', [[c + d * .21, c + d * (.295 if k % 2 else .26)]], .0075, 4, step=.01, taper=lambda t: 1 - .8 * t), 'iron', 'Head')
    return s


# ------------------------------------------------------------------ hand weapons (one bone, blade along +Z, grip at the origin)

def prism(name, prof, half, edge):
    """An outline (y, z) given thickness; vertices whose edge flag is set are ground thin."""
    n = len(prof)
    vs = [(k * (.0012 if edge[i] else half), y, z) for k in (-1, 1) for i, (y, z) in enumerate(prof)]
    fs = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)]
    o = mesh(name, vs, fs)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    m = o.modifiers.new('S', 'EDGE_SPLIT')
    m.split_angle = .6
    return o


def cleaver():
    s = Suit(None)
    s.add(prism('blade', [(-.035, .10), (-.026, .56), (.02, .60), (.13, .585), (.118, .15), (.02, .11)], .007, [0, 0, 0, 1, 1, 0]), 'iron', 'grip')
    s.add(prism('tang', [(-.017, -.11), (-.017, .13), (.017, .13), (.017, -.11)], .012, [0] * 4), 'cloth', 'grip')
    s.add(ball('pommel', (0, 0, -.12), (.021, .021, .021), 1), 'iron', 'grip')
    s.add(tube('bead', [[Vector((.0075, -.014 + .003 * math.sin(i * 1.7), .14 + i * .021)) for i in range(20)]], .0042, 4, step=.02), 'seam', 'grip')
    return s


def knife():
    s = Suit(None)
    s.add(prism('blade', [(-.016, .06), (-.014, .22), (.006, .30), (.022, .20), (.018, .06)], .005, [0, 0, 1, 1, 1]), 'iron', 'grip')
    s.add(prism('tang', [(-.013, -.07), (-.013, .07), (.013, .07), (.013, -.07)], .010, [0] * 4), 'cloth', 'grip')
    s.add(ball('pommel', (0, 0, -.075), (.016, .016, .016), 1), 'iron', 'grip')
    return s


# ------------------------------------------------------------------ shade, rest pose, file

def shade(parts, extra):
    """How open each vertex is to the air: rays over its hemisphere, 0 (in a fold) to 1."""
    t = tree(parts + extra)
    rng = random.Random(3)
    dirs = []
    while len(dirs) < 26:
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
        if .1 < d.length < 1:
            dirs.append(d.normalized())
    for o in parts:
        if o['keepuv'] or o['stuff'] in ('cord', 'hot'):
            if not o.data.uv_layers:
                o.data.uv_layers.new(name='uv')
            continue
        val = []
        for v in o.data.vertices:
            n = v.normal
            hits = tot = 0.
            for d in dirs:
                c = d.dot(n)
                if c < 0:
                    d, c = -d, -c
                tot += c
                hit = t.ray_cast(v.co + n * .004 + d * .002, d, .22)
                if hit[0] is not None:
                    hits += c * (1 - hit[3] / .22)
            val.append(max(.03, min(.97, 1 - 1.1 * hits / tot)))
        nb = [[] for _ in val]
        for e in o.data.edges:
            nb[e.vertices[0]].append(e.vertices[1])
            nb[e.vertices[1]].append(e.vertices[0])
        val = [(x + sum(val[k] for k in nb[i]) / len(nb[i])) / 2 if nb[i] else x for i, x in enumerate(val)]
        for lay in list(o.data.uv_layers):
            o.data.uv_layers.remove(lay)
        lay = o.data.uv_layers.new(name='uv')
        for l in o.data.loops:
            p = o.data.vertices[l.vertex_index].co
            lay.data[l.index].uv = ((p.x * 2.3 + p.y * 1.7 + p.z * .8), val[l.vertex_index])


def write(name, s, extra=()):
    shade(s.parts, list(extra))
    move = s.h.move if s.h else {'grip': np.eye(4)}
    bones = sorted({g.name for o in s.parts for g in o.vertex_groups})
    stuffs = sorted({o['stuff'] for o in s.parts})
    out = bytearray(b'WRW1') + struct.pack('<BB', len(bones), len(stuffs))
    for n in bones + stuffs:
        out += struct.pack('<B', len(n)) + n.encode()
    out += struct.pack('<B', 2)
    for level in range(2):
        P, N, U, W, F = [], [], [], [], {m: [] for m in stuffs}
        for o in s.parts:
            tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
            far = None
            if level and tris > 90:
                far = o.modifiers.new('far', 'DECIMATE')
                far.ratio = FAR
            dg = bpy.context.evaluated_depsgraph_get()
            ob = o.evaluated_get(dg)
            me = ob.to_mesh()
            me.calc_loop_triangles()
            uv = me.uv_layers[0].data
            names = {g.index: g.name for g in o.vertex_groups}
            seen = {}
            for t in me.loop_triangles:
                f = []
                for l in t.loops:
                    vi = me.loops[l].vertex_index
                    key = (vi, round(uv[l].uv[0], 4), round(uv[l].uv[1], 4))
                    if key not in seen:
                        v = me.vertices[vi]
                        g = sorted(((x.weight, names[x.group]) for x in v.groups if x.weight > 0), reverse=True)[:4]
                        tot = sum(x for x, _ in g)
                        seen[key] = len(P)
                        P.append(v.co[:])
                        N.append(v.normal[:])
                        U.append(uv[l].uv[:])
                        W.append([(bones.index(b), x / tot) for x, b in g])
                    f.append(seen[key])
                F[o['stuff']].append(f)
            ob.to_mesh_clear()
            if far:
                o.modifiers.remove(far)
        P, N = np.array(P), np.array(N)
        for i, w in enumerate(W):          # back to the rest pose
            m = np.linalg.inv(sum(x * move[bones[b]] for b, x in w))
            P[i] = m[:3, :3] @ P[i] + m[:3, 3]
            n = m[:3, :3] @ N[i]
            N[i] = n / (np.linalg.norm(n) + 1e-9)
        P[:, 1] *= -1                      # the game's mesh space: Y the other way, so the winding turns too
        N[:, 1] *= -1
        assert len(P) < 65536
        out += struct.pack('<H', len(P))
        for i in range(len(P)):
            w = W[i] + [(0, 0.)] * (4 - len(W[i]))
            out += struct.pack('<3f3b2f4B4B', *P[i], *[int(round(x * 127)) for x in N[i]], *U[i], *[b for b, _ in w], *[int(round(x * 255)) for _, x in w])
        for m in stuffs:
            out += struct.pack('<I', len(F[m]) * 3)
            for a, b, c in F[m]:
                out += struct.pack('<3H', a, c, b)
        print(f'{name} level {level}: {len(P)} vertices, {sum(len(x) for x in F.values())} triangles', {m: len(x) for m, x in F.items()})
    os.makedirs(OUT, exist_ok=True)
    with open(f'{OUT}{name}.bytes', 'wb') as f:
        f.write(out)


SUITS = {'robe_m': lambda: robe(False), 'robe_f': lambda: robe(True), 'bound_m': bound, 'iron_m': iron, 'risen_f': risen, 'cleaver': cleaver, 'knife': knife}

if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    for n in args or SUITS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        s = SUITS[n]()
        write(n, s, [o for k, o in s.h.w.items() if o not in s.parts and k in ('R_Body', 'R_Legs', 'P_Legs')] if s.h else [])
