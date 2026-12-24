# The estate's overgrown hedges (Bruce 12-24), in place of estate.py's plain ones (still in Estate.fbx, not placed).
# Every run of the maze is a row of 3 m lengths. Two things are written:
#   Assets/WaterRoad/Art/Hedges.fbx   Hedge_Maze_ij: the dark lumpy body of all the lengths, with the Reborn's iron
#     ribs grown through, stems, thorny canes and a few roses, in the estate's own place like the rest of its pieces;
#     Hedge_Leaf_0..3 and Hedge_Leaf_End: the leaves of one length (cards of the nature pack's leaf picture).
#   Assets/WaterRoad/Scripts/Runtime/World/HedgeLayout.Data.cs   where each set of leaves goes.
# Editor/WorldBuilder.Hedges.cs places them. Headless with the bpy module:  python3 hedges.py   (WR_ART to change).
import bpy, sys, math, random, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
os.environ.setdefault('WR_ART', os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'WaterRoad', 'Art')))
import artkit
from estate_data import *
from mathutils import Vector, noise
artkit.PALETTE.update({'Hedge Core': ('#3A4A2C', .95, 0), 'Hedge Leaf': ('#5E7742', .95, 0),
                       'Estate Wood': ('#4A3A30', .85, 0), 'Estate Apple': ('#B3201C', .35, 0)})
L, HI, T = 3.0, 3.6, .6
R = random.Random(5); V3 = Vector; PIECES = {}; CUR = None

def piece(n):
    global CUR
    CUR = PIECES.setdefault(n, [])                                                  # (material, points, normals, uvs)

def quad(m, P, N, uv=None):
    n = (P[1] - P[0]).cross(P[2] - P[0])
    if n.dot(sum(N, V3())) < 0: P, N, uv = P[::-1], N[::-1], uv[::-1] if uv else None
    CUR.append((m, P, N, uv or [(0, 0)] * len(P)))

def wob(x, z, k):
    """How far the face stands in or out. It dies away at the ends of a length, so any length meets any other."""
    e = min(1, (L / 2 - abs(x)) / .5); return e * .13 * noise.noise(V3((x * .9 + k * 7.3, z * .9, k * 3.1))) * 2

def top(x, k): e = min(1, (L / 2 - abs(x)) / .5); return HI + e * .3 * noise.noise(V3((x * .8, k * 5.7, 1)))

def body(k):
    n = 4; prof = [(-.1, .85), (1.2, 1), (2.4, .97), (3.2, .86), (HI - .12, .55)]
    for s in (-1, 1):
        g = [[V3((-L / 2 + L * i / n, s * (T * w - .1 + wob(-L / 2 + L * i / n, z, k + s)), z if z < 3.4 else top(-L / 2 + L * i / n, k) - .14)) for z, w in prof] for i in range(n + 1)]
        for i in range(n):
            for j in range(len(prof) - 1): a = V3((0, s, .1 + .2 * j)).normalized(); quad('Hedge Core', [g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]], [a] * 4)
        if s < 0: near = [r[-1] for r in g]
        else:
            for i in range(n): quad('Hedge Core', [near[i], near[i + 1], g[i + 1][-1], g[i][-1]], [V3((0, 0, 1))] * 4)

def trims(k):
    for s in (-1, 1):
        for i in range(3): x = -1. + i + R.uniform(-.15, .15); y = s * R.uniform(.3, .52); beam('Estate Wood', V3((x, y, -.15)), V3((x + R.uniform(-.2, .2), y + s * .03, .9)), .035, .025)
        for _ in range(R.random() < .7): cane(k, s)
    s = 1 if k % 2 else -1; x = R.uniform(-.7, .7)                                 # an iron rib
    P = [V3((x + .12 * math.sin(i * 1.3 + k), s * (T + (.32 if i == 0 else .26)) * math.cos(max(i - .5, 0) * .23), -.3 + i * .68)) for i in range(7)]
    for i in range(6): beam('Reborn Iron', P[i], P[i + 1], .095 - .012 * i, .083 - .012 * i, 4)
    beam('Reborn Ember', P[6], P[6] + V3((0, 0, .1)), .03, .012, 4)

def leaves(p, out, size):
    """A card of leaves lying loosely against the hedge, lit as part of the hedge and not as a flat board."""
    q = out.to_track_quat('Z', 'Y').to_matrix(); a = R.uniform(0, 2 * math.pi); tilt = V3((R.gauss(0, .42), R.gauss(0, .42), 1)).normalized(); u = V3((math.cos(a), math.sin(a), 0)); u = (u - tilt * u.dot(tilt)).normalized(); v = tilt.cross(u)
    s = size * R.uniform(.8, 1.2) / 2; P = [p + q @ (u * x * s + v * y * s) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    nn = [(out + (c - p) / s * .35 + V3((0, 0, .15))).normalized() for c in P]; quad('Hedge Leaf', P, nn, [(0, 0), (1, 0), (1, 1), (0, 1)])

def beam(m, a, b, w, w2=None, sides=3):
    w2 = w if w2 is None else w2; u = (b - a).normalized(); v = u.cross(V3((.31, .52, .79))).normalized(); n = u.cross(v); d = [(v * math.cos(q) + n * math.sin(q)) * 1.3 for q in (2 * math.pi * i / sides for i in range(sides))]
    for i in range(sides): c, e = d[i], d[(i + 1) % sides]; o = (c + e).normalized(); quad(m, [a + c * w, a + e * w, b + e * w2, b + c * w2], [o] * 4)
    if sides > 3: quad(m, [b + c * w2 for c in d], [u] * sides)

def cane(k, s):
    x = R.uniform(-1.1, 1.1); p = V3((x, s * (T + .02), R.uniform(1.3, 3.2))); d = V3((R.uniform(-.8, .8), s * R.uniform(.15, .45), R.uniform(.2, .8)))
    for i in range(5):
        q = p + d * .28; d.z -= .3; d.y *= .8; beam('Estate Wood', p, q, .013 - .001 * i, .012 - .001 * i); t = p.lerp(q, .5); i % 2 or beam('Estate Wood', t, t + V3((R.uniform(-.05, .05), s * .04, .06)), .008, .001); p = q
    if R.random() < .4:
        for i in range(5): a = i * 1.257; o = V3((math.cos(a), s * .5, math.sin(a))).normalized(); c = p + o * .035; beam('Estate Apple', p, c + o * .02, .022, .034)

def length(k):
    global CUR
    piece('Leaf_%d' % k)
    for s in (-1, 1):
        for _ in range(int(L * HI * 17)):
            z = .2 + R.random() ** .9 * (HI - .3)
            if z < .55 and R.random() < .6: continue                                # thin at the foot, where the stems show
            x = R.uniform(-L / 2, L / 2); w = 1 if z < 2.6 else 1 - .22 * (z - 2.6); leaves(V3((x, s * (T * w + wob(x, z, k + s) + R.uniform(-.12, .06)), z)), V3((R.uniform(-.2, .2), s, .25 + .3 * (z > 2.8))).normalized(), .6)
    for _ in range(int(L * 1.1 * 17)): x, y = R.uniform(-L / 2, L / 2), R.uniform(-.55, .55); leaves(V3((x, y, top(x, k) - .25 * y * y + R.random() ** 3 * .35)), V3((R.uniform(-.3, .3), y * .8, 1)).normalized(), .62)

for k in range(4): length(k)
piece('Leaf_End')
for _ in range(74): z = .2 + R.random() ** .9 * (HI - .25); y = R.uniform(-.5, .5); leaves(V3((R.uniform(-.02, .12), y, z)), V3((1, y * .8, .25)).normalized(), .58)


# ---- the maze: every length in its place (on the estate's plan, y toward the river; Blender's y is minus that)
def end():
    w = [(-.1, .45), (.3, .52), (2.6, .5), (3.35, .3)]                    # the end stands at x 0 and looks along +x
    for (z0, a), (z1, b) in zip(w, w[1:]): quad('Hedge Core', [V3((.02, -a, z0)), V3((.02, a, z0)), V3((.02, b, z1)), V3((.02, -b, z1))], [V3((1, 0, .1)).normalized()] * 4)

ROWS_OUT = []
def place(name, x, y, a, sx, *parts):
    """Runs `parts` (which add faces to the piece `name`) turned and moved into place."""
    piece(name); keep = len(CUR); [p() for p in parts]; c, s = math.cos(a), math.sin(a)
    for i in range(keep, len(CUR)):
        m, P, N, uv = CUR[i]; CUR[i] = (m, [V3((p.x * sx * c - p.y * s + x, p.x * sx * s + p.y * c - y, p.z)) for p in P], [V3((n.x * c - n.y * s, n.x * s + n.y * c, n.z)) for n in N], uv)

n = 0
for x0, y0, x1, y1 in runs():
    d = math.dist((x0, y0), (x1, y1)); u = ((x1 - x0) / d, (y1 - y0) / d); a = math.atan2(-u[1], u[0]); full = d + 2 * T; k = max(1, round(full / L)); sx = full / k / L
    chunk = 'Maze_%d%d' % (min(int(((x0 + x1) / 2 - MX) // (COLS * CELL / 3)), 2), min(int(((y0 + y1) / 2 - MY) // (ROWS * CELL / 2)), 1))
    for i in range(k):
        t = -T + full * (i + .5) / k; v = R.randrange(4); b = a + math.pi * (R.random() < .5); x, y = x0 + u[0] * t, y0 + u[1] * t
        place(chunk, x, y, b, sx, lambda: body(v), lambda: trims(n)); ROWS_OUT.append((x, y, -math.degrees(b), sx, v)); n += 1
    for q, t in ((math.pi, -T), (0, d + T)): x, y = x0 + u[0] * t, y0 + u[1] * t; place(chunk, x, y, a + q, 1, end); ROWS_OUT.append((x, y, -math.degrees(a + q), 1, 4))

artkit.clear_scene(); obs = []
for n, F in PIECES.items():
    A = [p for f in F for p in f[1]]; i = 0; B = []
    for f in F: B.append(tuple(range(i, i + len(f[1])))); i += len(f[1])
    me = bpy.data.meshes.new('Hedge_' + n); me.from_pydata(A, [], B); names = list(dict.fromkeys(f[0] for f in F))
    for m in names: me.materials.append(artkit.material(m))
    me.polygons.foreach_set('material_index', [names.index(f[0]) for f in F]); me.polygons.foreach_set('use_smooth', [True] * len(F)); uv = me.uv_layers.new(name='UV') if n.startswith('Leaf') else None
    if uv: uv.data.foreach_set('uv', [c for f in F for q in f[3] for c in q])
    me.normals_split_custom_set([tuple(q) for f in F for q in f[2]])
    o = bpy.data.objects.new('Hedge_' + n, me); bpy.context.scene.collection.objects.link(o); obs.append(o)
if __name__ == '__main__':
    out = os.path.join(HERE, '..', '..', 'Assets', 'WaterRoad', 'Scripts', 'Runtime', 'World', 'HedgeLayout.Data.cs')
    with open(out, 'w', newline='\n') as f:
        f.write('// Written by Art/Blender/hedges.py. Do not edit.\nnamespace WaterRoad.World\n{\n    /// <summary>Where each set of leaves goes on the estate\'s hedges: x, y on the plan, turn (degrees), stretch along the hedge,\n    /// and which set (4 = an end).</summary>\n    public static class HedgeLayout\n    {\n        public static readonly float[] Leaves =\n        {\n')
        for i in range(0, len(ROWS_OUT), 6): f.write('            ' + ' '.join('%.2ff, %.2ff, %.0ff, %.3ff, %d,' % (x, y, d % 360, s, v) for x, y, d, s, v in ROWS_OUT[i:i + 6]) + '\n')
        f.write('        };\n    }\n}\n')
    print({o.name[6:]: artkit.tris([o]) for o in obs}); f = artkit.export(obs, 'Hedges.fbx'); print(f, os.path.getsize(f) // 1024, 'KB')
