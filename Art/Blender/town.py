# The new town near Ruth (Bruce 12-24): every era builds its own. A timbered house, a Roman villa, a Victorian brick
# house, a modern lean-to of doors, tin and tarpaulin, hide tents, a thatched roundhouse, a gate, a watch tower,
# market stalls, and what lies about between them. Placed by Editor/WorldBuilder.Town.cs.
# Headless with the bpy module:  python3 town.py   writes Assets/WaterRoad/Art/Town.fbx (WR_ART to change).
# Every piece stands on its own origin with its front toward Blender -Y, which is Unity's +Z. A piece called X_Col is
# the plain shape X is walked into. Faces are wound outward by hand (away from a solid's middle).
import bpy, sys, math, random, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
os.environ.setdefault('WR_ART', os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'WaterRoad', 'Art')))
import artkit
from mathutils import Vector, Matrix

# The same colours are in Editor/WorldBuilder.Town.cs (TownPalette), which makes the game's materials.
TOWN = {
    'Town Wood': '#6E5238', 'Town Wood B': '#5D4530', 'Town Beam': '#3F3026', 'Town Pale': '#927657', 'Town Plaster': '#C4B392',
    'Town Stone': '#8A8478', 'Town Brick': '#8E4B3B', 'Town Shingle': '#6B5545', 'Town Shingle B': '#5A483B',
    'Town Thatch': '#B09556', 'Town Thatch B': '#9C8248', 'Town Tile': '#A9573A', 'Town Tile B': '#934A32', 'Town Slate': '#565E68',
    'Town Slate B': '#4A515A', 'Town Hide': '#A98A69', 'Town Hide B': '#957657', 'Town Tarp': '#3A6A96', 'Town Tin': '#8D8A85',
    'Town Rust': '#83553F', 'Town Bone': '#CDC4AB', 'Town Dark': '#17130F', 'Town Red': '#A2413A', 'Town Gold': '#C09A4A',
    'Town Teal': '#4A7D7D', 'Town Cream': '#CFC6AE',
}
artkit.PALETTE.update({k: (v, .9, 0) for k, v in TOWN.items()})
artkit.PALETTE.update({'Town Window': ('#FFB45E', .5, 1.4), 'Town Lamp': ('#FFC070', .5, 5)})
WOOD, WOODB, BEAM, PALE, PLAS, STONE, BRICK = 'Town Wood', 'Town Wood B', 'Town Beam', 'Town Pale', 'Town Plaster', 'Town Stone', 'Town Brick'
SHIN, THAT, TILE, SLAT, HIDE = (('Town ' + n, 'Town ' + n + ' B') for n in ('Shingle', 'Thatch', 'Tile', 'Slate', 'Hide'))
TARP, TIN, RUST, BONE, DARK, WIN, LAMP, ROPE = 'Town Tarp', 'Town Tin', 'Town Rust', 'Town Bone', 'Town Dark', 'Town Window', 'Town Lamp', 'Rope'
CLOTH = ['Town Red', 'Town Gold', 'Town Teal', 'Town Cream']
R = random.Random(7); pi = math.pi; V3 = Vector
PIECES = {}; CUR = None; F0 = Matrix.Identity(4); FR = F0

def piece(name):
    global CUR, FR
    CUR = PIECES.setdefault(name, ([], [], [])); FR = F0

def frame(x=0, y=0, z=0, deg=0):
    global FR
    FR = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(deg), 4, 'Z')

def face(m, pts, out=None):
    """One face; `out` is the way it should look."""
    P = [V3(p) for p in pts]
    n = (P[1] - P[0]).cross(P[2] - P[0])
    if n.length < 1e-9 and len(P) > 3: n = (P[2] - P[0]).cross(P[3] - P[0])
    if out is not None and n.dot(V3(out)) < 0: P.reverse()
    A, B, M = CUR; k = len(A); A += [FR @ p for p in P]; B.append(tuple(range(k, k + len(P)))); M.append(m)

def sheet(m, pts): face(m, pts); face(m, pts[::-1])                                # cloth: seen from both sides

def solid(m, P, faces):
    P = [V3(p) for p in P]; c = sum(P, V3()) / len(P)
    for f in faces: q = [P[i] for i in f]; face(m, q, sum(q, V3()) / len(q) - c)

HEX = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]

def box(m, x0, y0, z0, x1, y1, z1, j=0, skip=()):
    w = lambda: R.uniform(-j, j) if j else 0
    P = [(x + w(), y + w(), z + w()) for x, y, z in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
    solid(m, P, [f for i, f in enumerate(HEX) if i not in skip])

def beam(m, a, b, w=.12, d=None, caps=True):
    a, b = V3(a), V3(b); u = (b - a).normalized(); v = V3((1, 0, 0)) if abs(u.z) > .95 else u.cross(V3((0, 0, 1))).normalized(); n = u.cross(v).normalized(); d = d or w
    P = [a - v * w - n * d, a + v * w - n * d, a + v * w + n * d, a - v * w + n * d]; solid(m, P + [p + (b - a) for p in P], HEX if caps else HEX[2:])

def cone(m, x, y, z, r0, r1, h, n=8, a0=0, cap=True):
    ring = lambda r, zz: [(x + max(r, .004) * math.cos(a0 + 2 * pi * i / n), y + max(r, .004) * math.sin(a0 + 2 * pi * i / n), zz) for i in range(n)]
    F = [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    solid(m, ring(r0, z) + ring(r1, z + h), F + ([tuple(range(n, 2 * n))] if cap and r1 > .02 else []))

def lantern(x, y, z):
    cone(BEAM, x, y, z + .3, .17, .04, .14, 4, pi / 4); box(LAMP, x - .085, y - .085, z, x + .085, y + .085, z + .3); box(BEAM, x - .11, y - .11, z - .04, x + .11, y + .11, z)

def roof(w, d, z, h, m, over=.55, course=.5, sl=.62):
    """Courses of single shingles, the ridge along x. Only the faces you can see are made."""
    hw = d / 2 + over; k = h / (d / 2); L = math.hypot(hw, hw * k); n = round(L / course); W = w / 2 + over
    for s in (-1, 1):
        up = V3((0, s * k, 1)).normalized()
        face(BEAM, [(-W, 0, z + h - .08), (W, 0, z + h - .08), (W, s * hw, z + h - hw * k - .08), (-W, s * hw, z + h - hw * k - .08)], -up)      # the underside of the eaves
        face(m[1], [(-W, 0, z + h), (W, 0, z + h), (W, s * hw, z + h - hw * k), (-W, s * hw, z + h - hw * k)], up)
        for i in range(n):
            t0, t1 = i / n, (i + 1.12) / n; x = -W - (R.uniform(.1, .5) * sl)
            while x < W - .02:
                a, b = max(x, -W), min(x + sl * R.uniform(.8, 1.2), W); x = b if b > x else x + sl
                if b - a < .08: continue
                j = R.uniform(-.03, .05); T = min(t1 + j * .3, 1.03); lift = R.uniform(.07, .13)
                p = lambda u, t, o: (u, s * hw * t, z + h - hw * k * t + o)
                A, B, C, D = p(a, t0, .015), p(b - .012, t0, .015), p(b - .012, T, lift), p(a, T, lift); mm = m[0] if R.random() < .62 else m[1]
                face(mm, [A, B, C, D], up); face(mm, [D, C, p(b - .012, T, 0), p(a, T, 0)], (0, s, -.2))
    box(m[1], -W, -.17, z + h - .02, W, .17, z + h + .13)
    for s in (-1, 1):                                                               # the barge boards on the gable ends
        for q in (-1, 1): beam(BEAM, (s * W, 0, z + h - .06), (s * W, q * hw, z + h - hw * k - .06), .05, .14)

def gable_ends(w, d, z, h, m):
    for s in (-1, 1): face(m, [(s * w / 2, -d / 2, z), (s * w / 2, d / 2, z), (s * w / 2, 0, z + h)], (s, 0, 0))

def at_wall(x, y, z, ax):
    """A frame on a wall: x along it, -y out of it."""
    global FR
    keep = FR; FR = FR @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.atan2(ax[1], ax[0]) + pi / 2, 4, 'Z'); return keep

def window(x, y, z, ax, w=.8, h=1., fm=BEAM, lit=True):
    global FR
    keep = at_wall(x, y, z, ax)
    face(WIN if lit else DARK, [(-w / 2, -.03, 0), (w / 2, -.03, 0), (w / 2, -.03, h), (-w / 2, -.03, h)], (0, -1, 0))
    for a in ((-w / 2 - .12, -.13, -.12, w / 2 + .12, 0, 0), (-w / 2 - .1, -.1, h, w / 2 + .1, 0, h + .12), (-w / 2 - .1, -.1, 0, -w / 2, 0, h), (w / 2, -.1, 0, w / 2 + .1, 0, h), (-.03, -.07, 0, .03, 0, h), (-w / 2, -.07, h * .5 - .03, w / 2, 0, h * .5 + .03)): box(fm, *a, skip=(4,))
    FR = keep

def door(x, y, ax, w=1.15, h=2.15, m=WOOD, z=.05):
    global FR
    keep = at_wall(x, y, z, ax)
    for i in range(5): box(m if i % 2 else (WOODB if m == WOOD else m), -w / 2 + i * w / 5 + .01, -.09, 0, -w / 2 + (i + 1) * w / 5 - .01, -.02, h, skip=(4,))
    for a in ((-w / 2 - .14, -.14, 0, -w / 2, 0, h), (w / 2, -.14, 0, w / 2 + .14, 0, h), (-w / 2 - .2, -.16, h, w / 2 + .2, 0, h + .18)): box(BEAM, *a, skip=(4,))
    for zz in (.4, h - .5): box(DARK, -w / 2 + .05, -.11, zz, w / 2 - .25, -.08, zz + .07)
    box(DARK, w / 2 - .22, -.15, 1.0, w / 2 - .14, -.08, 1.14); box(STONE, -w / 2 - .35, -.95, -.35, w / 2 + .35, -.05, .06)
    FR = keep

def chimney(x, y, z, m=STONE, w=.45):
    n = int(z / .45)
    for i in range(n // 2, n): box(m, x - w - R.uniform(0, .06), y - w - R.uniform(0, .06), i * .45, x + w, y + w, i * .45 + .44)
    box(m, x - w - .12, y - w - .12, n * .45, x + w + .12, y + w + .12, n * .45 + .2); cone(BRICK, x, y, n * .45 + .2, .2, .17, .4, 7)

def footing(w, d, m=STONE):
    for s in (-1, 1):
        n = round(w / .8)
        for i in range(n): box(m, -w / 2 + i * w / n - .05, s * d / 2 - .16, -.4, -w / 2 + (i + 1) * w / n - .04, s * d / 2 + .16, .55, .035)
        n = round(d / .8)
        for i in range(n): box(m, s * w / 2 - .16, -d / 2 + i * d / n, -.4, s * w / 2 + .16, -d / 2 + (i + 1) * d / n - .03, .55, .035)

def collider(name, w, d, H, rh, over=.4):
    """Walls and a plain gable roof."""
    piece(name + '_Col'); box(DARK, -w / 2 - .15, -d / 2 - .15, -.4, w / 2 + .15, d / 2 + .15, H, skip=(0,)); hw = d / 2 + over; z1 = H - over * rh / (d / 2); W = w / 2 + over
    solid(DARK, [(-W, -hw, z1), (W, -hw, z1), (W, hw, z1), (-W, hw, z1), (-W, 0, H + rh), (W, 0, H + rh)], [(0, 3, 2, 1), (0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5)])

def frame_house(name, w=8, d=6, h=2.9, rh=3.4, wall=PLAS, rf=SHIN, two=False, timber=True):
    piece(name); H = h * (2 if two else 1); box(wall, -w / 2, -d / 2, .2, w / 2, d / 2, H, skip=(0, 1)); footing(w, d)
    nx, ny = round(w / 2), round(d / 2)
    for s in (-1, 1):
        if timber:
            for i in range(nx + 1): X = -w / 2 + i * w / nx; beam(BEAM, (X, s * (d / 2 + .03), .5), (X, s * (d / 2 + .03), H), .11, caps=False)
            for i in range(ny + 1): Y = -d / 2 + i * d / ny; beam(BEAM, (s * (w / 2 + .03), Y, .5), (s * (w / 2 + .03), Y, H + rh * (1 - abs(Y) / (d / 2)) - .05), .11, caps=False)
            for q in (-1, 1): beam(BEAM, (q * w / 2, s * (d / 2 + .04), .7), (q * (w / 2 - w / nx), s * (d / 2 + .04), h - .1), .08)
        for z in ([.6, h, H] if two else [.6, H]) if timber else ([h, H] if two else [H]):
            beam(BEAM if timber else STONE, (-w / 2, s * (d / 2 + .04), z), (w / 2, s * (d / 2 + .04), z), .12); beam(BEAM if timber else STONE, (s * (w / 2 + .04), -d / 2, z), (s * (w / 2 + .04), d / 2, z), .12)
    gable_ends(w, d, H, rh, wall); roof(w, d, H, rh, rf); door(-w * .12, -d / 2 - .02, (0, -1)); tr = BEAM if timber else STONE
    for X in (w * .27, -w * .36): window(X, -d / 2 - .02, 1.1, (0, -1), fm=tr)
    for s in (-1, 1): window(s * (w / 2 + .02), 0 if d < 5 else -.95, 1.1, (s, 0), fm=tr); window(s * w * .22, d / 2 + .02, 1.1, (0, 1), fm=tr, lit=s > 0)
    if two:
        for X in (-w * .3, 0, w * .3): window(X, -d / 2 - .02, h + .9, (0, -1), fm=tr, lit=X >= 0)
        for s in (-1, 1): window(s * (w / 2 + .02), 0, h + .9, (s, 0), fm=tr); window(s * w * .22, d / 2 + .02, h + .9, (0, 1), fm=tr, lit=False)
    for s in (-1, 1): window(s * (w / 2 + .03), 0, H + rh * .22, (s, 0), .6, .75, tr)
    chimney(w * .3, d * .12, H + rh + .7, STONE if timber else BRICK); lantern(-w * .12 + 1.05, -d / 2 - .4, 2.1); beam(BEAM, (-w * .12 + 1.05, -d / 2 - .45, 2.58), (-w * .12 + 1.05, -d / 2, 2.58), .035)
    collider(name, w, d, H, rh)

def villa(name, w=10, d=6, h=3.1, rh=1.7):
    piece(name); box(STONE, -w / 2 - .5, -d / 2 - 2.6, -.4, w / 2 + .5, d / 2 + .4, .28); box(STONE, -1.6, -d / 2 - 3.1, -.4, 1.6, -d / 2 - 2.6, .14)
    box(PLAS, -w / 2, -d / 2, .28, w / 2, d / 2, h, skip=(0, 1)); box('Town Red', -w / 2 - .02, -d / 2 - .02, .28, w / 2 + .02, d / 2 + .02, 1.05, skip=(0,)); gable_ends(w, d, h, rh, PLAS)
    roof(w, d, h, rh, TILE, .4, .42, .36)
    for i in range(6):
        X = -w / 2 + .3 + i * (w - .6) / 5; box(PLAS, X - .3, -d / 2 - 2.4, .28, X + .3, -d / 2 - 1.8, .42); cone('Town Cream', X, -d / 2 - 2.1, .42, .23, .18, 2.2, 10, cap=False); box(PLAS, X - .3, -d / 2 - 2.4, 2.6, X + .3, -d / 2 - 1.8, 2.8)
    box(PLAS, -w / 2, -d / 2 - 2.35, 2.8, w / 2, -d / 2 - 1.85, 3)
    n = 24                                                                          # the porch roof: half-round tiles
    for i in range(n):
        a = -w / 2 - .2 + i * (w + .4) / n; b = (w + .4) / n; m = TILE[R.random() < .4]
        P = [(a, -d / 2 - 2.8, 2.98), (a + b * .5, -d / 2 - 2.8, 3.13), (a + b, -d / 2 - 2.8, 2.98), (a, -d / 2, 3.72), (a + b * .5, -d / 2, 3.87), (a + b, -d / 2, 3.72)]
        face(m, [P[0], P[1], P[4], P[3]], (-.6, 0, 1)); face(m, [P[1], P[2], P[5], P[4]], (.6, 0, 1)); face(m, [P[0], P[1], P[2]], (0, -1, 0))
    face(BEAM, [(-w / 2 - .2, -d / 2 - 2.8, 2.97), (w / 2 + .2, -d / 2 - 2.8, 2.97), (w / 2 + .2, -d / 2, 3.7), (-w / 2 - .2, -d / 2, 3.7)], (0, 0, -1))
    door(0, -d / 2 - .03, (0, -1), 1.3, 2.3, z=.28)
    for X in (-3.4, 3.4): window(X, -d / 2 - .03, 1.25, (0, -1), .8, 1.1, PLAS)
    for s in (-1, 1): window(s * (w / 2 + .03), 0, 1.4, (s, 0), .8, 1, PLAS); lantern(s * 1.75, -d / 2 - 2.1, 2.05); beam(BEAM, (s * 1.75, -d / 2 - 2.1, 2.5), (s * 1.75, -d / 2 - 2.1, 2.85), .02); cone('Town Tile', s * 2.6, -d / 2 - .7, .28, .22, .34, .6, 9); cone('Leaves', s * 2.6, -d / 2 - .7, .88, .42, .1, .7, 7)
    collider(name, w, d, h, rh, .3); box(DARK, -w / 2 - .5, -d / 2 - 2.6, -.4, w / 2 + .5, d / 2 + .4, .28)
    solid(DARK, [(-1.6, -d / 2 - 3.6, -.3), (1.6, -d / 2 - 3.6, -.3), (1.6, -d / 2 - 2.6, -.3), (-1.6, -d / 2 - 2.6, -.3), (-1.6, -d / 2 - 2.7, .28), (1.6, -d / 2 - 2.7, .28), (1.6, -d / 2 - 2.6, .28), (-1.6, -d / 2 - 2.6, .28)], HEX)
    for i in range(6): X = -w / 2 + .3 + i * (w - .6) / 5; box(DARK, X - .25, -d / 2 - 2.35, .28, X + .25, -d / 2 - 1.85, 2.8)

def round_hut(name, r=3.3):
    piece(name)
    for i in range(1, 20):
        a = math.radians(i * 18 - 90); c, s = math.cos(a), math.sin(a); t = V3((-s, c, 0)) * .56
        P = [V3((r * c, r * s, 0)) + o for o in (-t, t)]; o = V3((c, s, 0)) * .13; m = [PLAS, WOOD, WOODB][i % 3] if i % 3 else PLAS
        q = [P[0] - o, P[1] - o, P[1] + o, P[0] + o]; solid(PLAS, [p + V3((0, 0, -.3)) for p in q] + [p + V3((0, 0, 2.3)) for p in q], HEX[2:])
        b = math.radians(i * 18 - 81); beam(BEAM, ((r + .12) * math.cos(b), (r + .12) * math.sin(b), -.2), ((r + .12) * math.cos(b), (r + .12) * math.sin(b), 2.25), .1, caps=False)
    for k in range(3):                                                              # withies woven round the wall
        for i in range(1, 20):
            a, b = math.radians(i * 18 - 99), math.radians(i * 18 - 81); z = .5 + k * .65; q = r + .16; beam(WOODB, (q * math.cos(a), q * math.sin(a), z), (q * math.cos(b), q * math.sin(b), z), .035, .05, caps=False)
    n = 18
    for k in range(7):
        t = k / 7; r0, r1 = (r + 1.1) * (1 - t), (r + 1.1) * (1 - t - .2); z = 1.8 + t * 3.7
        for i in range(n):                                                          # ragged tufts, each course over the one below
            a, b = 2 * pi * (i + k * .5) / n, 2 * pi * (i + 1 + k * .5) / n; rr = r0 + R.uniform(-.04, .12); dz = R.uniform(-.1, .04)
            p = lambda ang, rad, zz: (rad * math.cos(ang), rad * math.sin(ang), zz)
            mid = (a + b) / 2; m = THAT[R.random() < .4]; q1 = max(r1, .05)
            face(m, [p(a, rr, z + dz), p(b, rr, z + dz), p(b, q1, z + .98), p(a, q1, z + .98)], (math.cos(mid), math.sin(mid), 1)); face(m, [p(a, rr, z + dz), p(b, rr, z + dz), p(b, rr - .25, z + dz - .04), p(a, rr - .25, z + dz - .04)], (0, 0, -1))
    cone(DARK, 0, 0, 2.05, r + .9, r + .2, .02, n); cone(THAT[1], 0, 0, 5.5, .42, .05, .75, 8)
    door(0, -r - .02, (0, -1), 1.15, 2.0); lantern(1.05, -r - .55, 1.75)
    piece(name + '_Col'); cone(DARK, 0, 0, -.3, r + .15, r + .15, 2.4, 12); cone(DARK, 0, 0, 2.1, r + 1, .1, 4.4, 12)

def hide_tent(name, r=2.8, h=4.6):
    piece(name); n = 12
    for i in range(n):
        a, b = 2 * pi * (i - .5) / n - pi / 2, 2 * pi * (i + .5) / n - pi / 2; mid = (a + b) / 2; m = HIDE[(i * 7 // 3) % 2]
        P = lambda q, t, e=.05: ((r + e) * (1 - t) * math.cos(q), (r + e) * (1 - t) * math.sin(q), h * t - .05)
        beam(PALE, (r * math.cos(a), r * math.sin(a), -.1), (-.5 * math.cos(a), -.5 * math.sin(a), h * 1.18), .05)
        if i == 0:
            face(DARK, [P(a, 0, -.12), P(b, 0, -.12), P(b, .6, -.12), P(a, .6, -.12)], (0, -1, .5)); face(m, [P(a, .55), P(b, .55), P(b, .96), P(a, .96)], (0, -1, .5))
            for s, q in ((-1, a), (1, b)): e = V3(P(q, 0)) + V3((s * .75, -.35, .1)); sheet(m, [P(q, 0), e, P(q, .58)])      # the flaps tied back
            continue
        for t0, t1 in ((0, .3), (.3, .64), (.64, .96)): j = .03 * (t0 > 0); face(HIDE[(i + (t0 > 0) + (t0 > .5)) % 2], [P(a, t0, .05 + j), P(b, t0, .05 + j), P(b, t1, .05 + j), P(a, t1, .05 + j)], (math.cos(mid), math.sin(mid), .5))
        cone(PALE, (r + .15) * math.cos(a), (r + .15) * math.sin(a), -.1, .04, .02, .4, 5)
    for s in (-1, 1):                                                               # tusks at the door
        T = [V3((s * (1.25 + .4 * math.sin(k * .5)), -r - .5 - .06 * k, k * .5 - .1)) for k in range(6)]
        for k in range(5): beam(BONE, T[k], T[k + 1], .13 - .023 * k)
    for k in range(5): a = k * 1.3 + .4; cone(STONE, (r + .3) * math.cos(a), (r + .3) * math.sin(a), -.1, .24, .15, .3, 6, k)
    piece(name + '_Col'); cone(DARK, 0, 0, -.2, r + .1, .15, h + .3, 12)

def modern(name, w=7.5, d=5, h=2.7):
    piece(name)
    for s in (-1, 1):
        x = -w / 2
        while x < w / 2 - .05:                                                      # old doors, pallets, tin and boards side by side
            q = min(R.choice((.45, .6, .9)), w / 2 - x); m = R.choice((PALE, WOOD, 'Town Teal', TIN, RUST, PALE)); top = (h + 1.05 if s < 0 else h - .2) + R.uniform(-.06, .06)
            box(m, x, s * d / 2 - .06, -.2, x + q - .03, s * d / 2 + .06, top); x += q
        for i in range(8): y0, y1 = -d / 2 + i * d / 8, -d / 2 + (i + 1) * d / 8 - .03; t = lambda y: h + 1.05 - 1.25 * (y + d / 2) / d; solid(TIN if i % 3 else WOOD, [(s * w / 2 + e, y, z) for e in (-.06, .06) for y, z in ((y0, -.2), (y1, -.2), (y1, t(y1)), (y0, t(y0)))], [(0, 1, 2, 3), (4, 5, 6, 7), (3, 2, 6, 7), (0, 3, 7, 4), (1, 2, 6, 5)])
    n = 20                                                                          # corrugated roof
    for i in range(n):
        b = (w + 1) / n; a = -w / 2 - .5 + i * b; m = RUST if R.random() < .28 else TIN; y0, y1, z0, z1 = -d / 2 - .8, d / 2 + .5, h + 1.2, h - .25
        for c, e, o, u in ((a, a + b / 2, 0, .1), (a + b / 2, a + b, .1, 0)): sheet(m, [(c, y0, z0 + o), (e, y0, z0 + u), (e, y1, z1 + u), (c, y1, z1 + o)])
    for x, y in ((-2.6, .6), (.4, -1.4), (2.4, .9)): z = h + 1.2 - 1.45 * (y + d / 2 + .8) / (d + 1.3); cone(DARK, x, y, z + .06, .36, .36, .18, 10); cone(DARK, x, y, z + .06, .18, .18, .2, 8)     # tyres holding it down
    P = lambda i, j: (-3.4 + i * 1.1, -d / 2 - .2 - j * .85, h + .5 - j * .33 - .28 * math.sin(pi * i / 6) * math.sin(pi * j / 4))
    for i in range(6):
        for j in range(4): sheet(TARP, [P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)])
    for X in (-3.4, 3.2): beam(PALE, (X, -d / 2 - 3.6, -.2), (X, -d / 2 - 3.6, h - .75), .07); beam(ROPE, (X, -d / 2 - 3.6, h - .8), (X, -d / 2 - 5, 0), .015)
    door(1.7, -d / 2 - .07, (0, -1), m=TIN); window(-1.2, -d / 2 - .07, 1, (0, -1), 1.9, 1.1, TIN)
    lantern(0, -d / 2 - 2.2, 1.7); beam(ROPE, (0, -d / 2 - 2.2, 2.1), (0, -d / 2 - 2.2, 2.45), .012)
    cone(TIN, 3.1, d / 2 + .9, -.1, .45, .45, 1.2, 10); cone('Town Teal', 3.1, d / 2 + .9, 1.05, .47, .47, .06, 10)      # a rain barrel
    piece(name + '_Col'); solid(DARK, [(-w / 2 - .1, -d / 2 - .1, -.3), (w / 2 + .1, -d / 2 - .1, -.3), (w / 2 + .1, d / 2 + .1, -.3), (-w / 2 - .1, d / 2 + .1, -.3), (-w / 2 - .1, -d / 2 - .1, h + 1.2), (w / 2 + .1, -d / 2 - .1, h + 1.2), (w / 2 + .1, d / 2 + .1, h - .1), (-w / 2 - .1, d / 2 + .1, h - .1)], HEX)
    for X in (-3.4, 3.2): box(DARK, X - .12, -d / 2 - 3.72, -.2, X + .12, -d / 2 - 3.48, h - .8)

def stall(name, c):
    piece(name)
    for X in (-1.5, 1.5):
        for Y, h in ((-1, 2.2), (1, 2.7)): beam(WOOD, (X, Y, -.2), (X, Y, h), .06)
    for i in range(8):
        a, b = -1.8 + i * 3.6 / 8, -1.8 + (i + 1) * 3.6 / 8; m = CLOTH[c] if i % 2 else 'Town Cream'
        sheet(m, [(a, -1.4, 2.12), (b, -1.4, 2.12), (b, -.1, 2.36), (a, -.1, 2.36)]); sheet(m, [(a, -.1, 2.36), (b, -.1, 2.36), (b, 1.2, 2.82), (a, 1.2, 2.82)]); sheet(m, [(a, -1.4, 2.12), (b, -1.4, 2.12), ((a + b) / 2, -1.43, 1.84)])
    for i in range(4): box(WOOD if i % 2 else PALE, -1.55, -.95 + i * .21, .86, 1.55, -.75 + i * .21, .94)
    for x in (-1.4, 1.4): box(WOODB, x - .05, -.85, -.1, x + .05, -.2, .86)
    face(CLOTH[c], [(-1.4, -.93, .25), (1.4, -.93, .25), (1.4, -.93, .84), (-1.4, -.93, .84)], (0, -1, 0))
    for i in range(10):
        x, y = -1.3 + i * .29, -.55 + R.uniform(-.18, .18); k = R.random(); m = R.choice(CLOTH + [PALE, 'Town Tile'])
        if k < .45: cone(m, x, y, .94, .12, .08, R.uniform(.14, .3), 7)
        elif k < .75: cone(m, x, y, .94, .13, .16, .1, 8); [cone(R.choice(CLOTH), x + .06 * math.cos(q), y + .06 * math.sin(q), 1.02, .05, .03, .06, 5) for q in (0, 2, 4)]
        else: box(m, x - .12, y - .1, .94, x + .12, y + .1, 1.06, .02)
    lantern(1.25, -1.05, 1.62); beam(ROPE, (1.25, -1.05, 2.0), (1.25, -1.05, 2.2), .012)
    piece(name + '_Col'); box(DARK, -1.6, -1., -.2, 1.6, .15, 1.1)

def tower(name, h=7.5):
    piece(name)
    for a in (-1, 1):
        for b in (-1, 1): beam(BEAM, (a * 1.7, b * 1.7, -.4), (a * 1.25, b * 1.25, h + 2.3), .16)
        for z in (0, h / 2):
            k0, k1 = 1.7 - .45 * (z + .3) / (h + 2.3), 1.7 - .45 * (z + h / 2) / (h + 2.3)
            beam(WOOD, (a * k0, -k0, z + .3), (a * k1, k1, z + h / 2), .08); beam(WOOD, (-k0, a * k0, z + .3), (k1, a * k1, z + h / 2), .08)
        beam(WOOD, (a * 1.5, -1.5, h / 2 + .1), (a * 1.5, 1.5, h / 2 + .1), .08); beam(WOOD, (-1.5, a * 1.5, h / 2 + .1), (1.5, a * 1.5, h / 2 + .1), .08)
    for i in range(9): box(WOOD if i % 3 else PALE, -1.8 + i * .4, -1.8, h, -1.42 + i * .4, 1.8, h + .1)
    for s in (-1, 1):
        for z in (.45, .95): box(WOOD, -1.8, s * 1.72 - .05, h + z, 1.8, s * 1.72 + .05, h + z + .17); box(WOOD, s * 1.72 - .05, -1.8, h + z, s * 1.72 + .05, 1.8, h + z + .17)
    for s in (-.3, .3): beam(PALE, (s, -2.35, -.2), (s, -1.75, h + .9), .05)          # the ladder
    for i in range(int(h / .45)): t = (i + .5) / (h / .45); y = -2.35 + .5 * t; beam(PALE, (-.3, y, t * h), (.3, y, t * h), .035)
    roof(3.2, 3.2, h + 2.3, 1.7, SHIN, .5, .45, .5); lantern(0, 0, h + 1.5); beam(ROPE, (0, 0, h + 1.9), (0, 0, h + 3.8), .012)
    piece(name + '_Col'); box(DARK, -1.85, -1.85, -.4, 1.85, 1.85, h + .1); box(DARK, -1.6, -1.6, h + .1, 1.6, 1.6, h + 4)

def gate(name, w=5):
    piece(name)
    for s in (-1, 1):
        beam(BEAM, (s * w / 2, 0, -.5), (s * w / 2, 0, 5.2), .28); beam(BEAM, (s * w / 2, 0, 3.4), (s * (w / 2 - 1.1), 0, 4.5), .12); beam(BEAM, (s * w / 2, -.7, 3.4), (s * w / 2, 0, 3.4), .05); lantern(s * w / 2, -.65, 2.9)
        for k in range(5): a = k * 1.25; cone(STONE, s * w / 2 + .5 * math.cos(a), .5 * math.sin(a), -.2, .3, .2, .5, 6, k)
        for i in range(9): x = s * (w / 2 + .5 + i * .36); cone([WOOD, WOODB][i % 2], x, R.uniform(-.05, .05), -.3, .19, .17, 2.5 - i * .14 + R.uniform(-.12, .12), 6); cone(PALE, x, 0, 2.1 - i * .14, .17, .01, .45, 6)
    beam(BEAM, (-w / 2 - .9, 0, 4.6), (w / 2 + .9, 0, 4.6), .24); roof(w + 1.6, 1.6, 5.1, 1, SHIN, .3, .4, .5)
    box(WOOD, -1.5, -.4, 3.55, 1.5, -.32, 4.2); [beam(ROPE, (x, -.36, 4.2), (x, -.36, 4.6), .015) for x in (-1.2, 1.2)]
    # the board: a painted river with a dot on the bank
    for i in range(10): x = -1.2 + i * .25; z = 3.8 + .1 * math.sin(i * .9); box('Town Cream', x, -.42, z, x + .25, -.4, z + .07)
    cone('Town Red', .3, -.42, 4.0, .07, .07, .06, 8)
    piece(name + '_Col')
    for s in (-1, 1): box(DARK, s * w / 2 - .4, -.4, -.4, s * w / 2 + .4, .4, 5); box(DARK, min(s * (w / 2 + .3), s * (w / 2 + 3.6)), -.25, -.3, max(s * (w / 2 + .3), s * (w / 2 + 3.6)), .25, 2.2)

def crates(name, seed):
    global FR
    piece(name); r = random.Random(seed); at = []
    for _ in range(40):
        if len(at) == 5: break
        x, y, s = r.uniform(-1.2, 1.2), r.uniform(-.9, .9), r.uniform(.3, .44)
        if all(math.hypot(x - a, y - b) > s + q + .12 for a, b, q in at): at.append((x, y, s))
    for i, (x, y, s) in enumerate(at):
        frame(x, y, 0, r.uniform(0, 90))
        if i % 2: cone(WOOD, 0, 0, -.1, s * .85, s, .55, 10, cap=False); cone(WOOD, 0, 0, .45, s, s * .85, .5, 10); cone(DARK, 0, 0, .12, s * 1.0, s * 1.02, .06, 10); cone(DARK, 0, 0, .72, s * 1.02, s, .06, 10)
        else:
            box(PALE, -s, -s, -.1, s, s, 2 * s)
            for a in (-1, 1):
                for b in (-1, 1): box(WOODB, a * s - .05, b * s - .05, -.1, a * s + .05, b * s + .05, 2 * s + .03)
    frame(); piece(name + '_Col'); [cone(DARK, x, y, -.1, s, s, 1, 8) for x, y, s in at]

def log(m, end, a, b, r, n=9):
    """A round log from a to b, its sawn ends another colour."""
    a, b = V3(a), V3(b); u = (b - a).normalized(); v = u.cross(V3((0, 0, 1))).normalized(); w = u.cross(v)
    ring = lambda c, q: [c + v * math.cos(2 * pi * i / n) * q + w * math.sin(2 * pi * i / n) * q for i in range(n)]
    A, B = ring(a, r), ring(b, r * .93)
    for i in range(n):
        j = (i + 1) % n; face(m, [A[i], A[j], B[j], B[i]], tuple(A[i] + A[j] - a * 2))
    face(end, A, tuple(-u)); face(end, B, tuple(u))

def hearth(name, b=1.15):
    """The ring, the logs in it and the seats; the fire itself is the game's."""
    piece(name)
    for i in range(15): a = 2 * pi * i / 15; cone(STONE, 2 * b * math.cos(a), 2 * b * math.sin(a), -.15, .42, .27, .55 + R.uniform(-.06, .08), 6, i)
    cone('Ash', 0, 0, -.1, 1.8 * b, 1.6 * b, .16, 14)
    for i in range(7): a = 2 * pi * i / 7; beam('Charcoal', (1.1 * b * math.cos(a), 1.1 * b * math.sin(a), .05), (.1 * math.cos(a + 2), .1 * math.sin(a + 2), 1.7 * b), .12)
    for i in range(6): a = 2 * pi * i / 6 + .3; c, s = math.cos(a), math.sin(a); log([WOODB, WOOD][i % 2], PALE, (4.6 * c - s, 4.6 * s + c, .22), (4.6 * c + s, 4.6 * s - c, .22), .27)
    piece(name + '_Col'); cone(DARK, 0, 0, -.2, 2.6, 2.4, .9, 12)
    for i in range(6): a = 2 * pi * i / 6 + .3; c, s = math.cos(a), math.sin(a); beam(DARK, (4.6 * c - s, 4.6 * s + c, .2), (4.6 * c + s, 4.6 * s - c, .2), .25, .25)

def light_pole(name): piece(name); beam(BEAM, (0, 0, -.4), (0, 0, 5.2), .09); cone(STONE, 0, 0, -.1, .35, .2, .3, 7); cone(DARK, 0, 0, 5.2, .13, .02, .15, 6)

def lamp_post(name): piece(name); beam(BEAM, (0, 0, -.4), (0, 0, 2.3), .08); beam(BEAM, (0, 0, 2.2), (0, -.5, 2.2), .045); lantern(0, -.45, 1.72)

def half_wall(name):
    """Maud's work: a timber frame going up, a course of stone under half of it, and her stacked logs."""
    piece(name)
    for i in range(6): box(STONE, -3 + i * .8, -.2, -.3, -3 + i * .8 + .76, .2, .5 if i < 5 else .2, .04); 
    for i in range(4): box(STONE, -2.7 + i * .8, -.18, .5, -2.7 + i * .8 + .76, .18, .9, .04)
    for x in (-3.1, -1, 1.1, 3.2): beam(WOOD, (x, .35, -.3), (x, .35, 2.7), .1)
    beam(WOOD, (-3.3, .35, 2.75), (1.4, .35, 2.75), .1); beam(PALE, (1.1, .35, .4), (3.2, .35, 2.4), .07)
    for r in range(3):
        for i in range(4 - r): cone([WOOD, WOODB, PALE][(i + r) % 3], 0, 0, 0, .01, .01, .01, 3) if False else beam([WOOD, WOODB, PALE][(i + r) % 3], (1.6 + i * .34 + r * .17, 1.2, .15 + r * .3), (1.6 + i * .34 + r * .17, 4.2, .15 + r * .3), .15, .14)
    box(PALE, -2.4, 1.6, .75, -.4, 2.3, .83); [beam(WOODB, (x, y, -.1), (x, y, .75), .05) for x in (-2.3, -.5) for y in (1.7, 2.2)]; box(STONE, -1.7, 1.8, .83, -1.35, 2.05, 1.0, .02); beam(WOOD, (-1.1, 1.75, .88), (-.7, 2.1, .88), .03)
    piece(name + '_Col'); box(DARK, -3.2, -.25, -.3, 3.3, .45, 1.6); box(DARK, 1.4, 1.1, -.2, 3, 4.3, 1); box(DARK, -2.4, 1.6, -.1, -.4, 2.3, .85)

frame_house('House', 8.4, 6.2, 2.9, 3.9, PLAS, SHIN, True); frame_house('Brick', 6.6, 6, 2.9, 2.8, BRICK, SLAT, True, timber=False)
frame_house('Cottage', 6.8, 5, 2.6, 3.0, PLAS, THAT); villa('Villa'); modern('Modern'); round_hut('Round'); hide_tent('Tent'); hide_tent('Tent_Small', 2.4, 4.0)
tower('Tower'); gate('Gate'); [stall('Stall_%d' % i, i) for i in range(3)]; [crates('Crates_%d' % i, 30 + i) for i in range(3)]
hearth('Hearth'); light_pole('Pole'); lamp_post('Lamp_Post'); half_wall('Half_Wall')

artkit.clear_scene(); obs = []
for n, (A, B, M) in PIECES.items():
    me = bpy.data.meshes.new('Town_' + n); me.from_pydata(A, [], B); names = list(dict.fromkeys(M))
    for m in names: me.materials.append(artkit.material(m))
    me.polygons.foreach_set('material_index', [names.index(m) for m in M]); o = bpy.data.objects.new('Town_' + n, me); bpy.context.scene.collection.objects.link(o); obs.append(o)
if __name__ == '__main__':
    print({o.name[5:]: artkit.tris([o]) for o in obs}, 'total', artkit.tris(obs)); f = artkit.export(obs, 'Town.fbx'); print(f, os.path.getsize(f) // 1024, 'KB')
