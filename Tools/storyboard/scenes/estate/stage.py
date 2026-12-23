"""The estate arrives: the set and its shots. The stage uses the estate's own plan (Art/Blender/estate_data.py):
stage x = plan x, stage y = -plan y, so the back fence is at y 0 and the river lies south of the gate at y -200."""
import math, os, random, sys
from previs import *
sys.path.insert(0, os.path.join(ROOT, 'Art', 'Blender'))
import estate_data as D

DUSK = Mood(sky=0x3C4A66, horizon=0xC98A6A, sun=0xFFB48C, sun_from=250, sun_height=9, sun_power=3.0, fill=0.62, haze=0x7C7480, haze_density=0.0035)
ABOVE = Mood(sky=0x46587A, horizon=0xC98A6A, sun=0xFFB48C, sun_from=205, sun_height=24, sun_power=4.2, fill=0.95, haze=0x7C7480, haze_density=0.002)
BEFORE = Mood(sky=0x8FA6B8, horizon=0xD8D2C0, sun=0xFFF0D8, sun_from=235, sun_height=24, sun_power=3.4, fill=0.8, haze=0xBFC4C4, haze_density=0.0022)
STONE = (52, -24)
OPEN = (76, -36)
UP = .6                     # the yard stands this far over the plan's zero, clear of the wet sand by the river
HOUSE = ('House_West', 'House_Back', 'House_East', 'House_Tower', 'House_Iron', 'House_Roots', 'House_Crown', 'Court')
FENCES = ['Fence_%d' % i for i in range(14)] + ['Fence_Inner']
N = 'Nature/Models/'


def bank(x): return -222 + 3 * math.sin(x / 31) + 1.4 * math.sin(x / 11)


def height(x, y):
    d = y - bank(x)
    if d < 0: return max(-3.0, -1.2 + d * .12)
    far = max(0, y - 12) + max(0, -14 - x) * .5 + max(0, x - 204) * .5
    return -1.2 + (1.2 + UP) * min(1, d / 9) + .05 * far + .14 * math.sin(x / 7.3) * math.cos(y / 9.1) * min(1, d / 20)


def land(step=2.0, lit=None):
    if lit: mat('Estate Window*', 0xFFB458, glow=lit)
    ground(height, -170, 360, -240, 210, step)
    water(-900, 1100, -1100, -200, -1.0)


def woods(back=90, side=60):
    T = [N + 'Pine_%d.fbx' % i for i in (1, 2, 4)] + [N + 'TwistedTree_%d.fbx' % i for i in (1, 3)]
    scatter(T, back, (-60, 260, 12, 100), (13, 22), z=height, gap=5)
    scatter(T, side, (-100, -14, -190, 20), (12, 20), z=height, gap=5)
    scatter(T, side, (206, 300, -190, 20), (12, 20), z=height, gap=5)


def grass(x, y, r, n, keep=lambda a, b: True, h=(.2, .5)):
    scatter([N + 'Grass_Common_Tall.fbx', N + 'Grass_Wispy_Tall.fbx'], n, (x - r, x + r, y - r, y + r), h, keep, height)


def est(name, x=0, y=0, turn=0, z=None):
    return put('Estate.fbx', x, y, (height(x, y) if x or y else UP) if z is None else z, turn, part='Estate_' + name)


def graves(skip=(), some=1.0):
    r = random.Random(5)
    for i in range(6):
        for j in range(4):
            x, y = 50 + i * 5.8 + r.uniform(-.7, .7), -23 - j * 5.4 + r.uniform(-.6, .6)
            k, t, keep = r.choice(('Grave_A', 'Grave_B', 'Grave_C', 'Grave_Cross')), r.uniform(-9, 9), r.random()
            if math.dist((x, y), OPEN) < 4.5 or math.dist((x, y), (79, -21.5)) < 5 or math.dist((x, y), STONE) < 3 or keep > some * .88: continue
            est(k, x, y, t)
    est('Grave_Big', 79, -21.5)


def blocks(points, size=(.05, .2), colour=None, glow=6):
    """A cloud of download blocks in one mesh."""
    vs, fs = [], []
    for p in points:
        s, k = random.uniform(*size) / 2, len(vs)
        vs += [(p[0] + a * s, p[1] + b * s, p[2] + c * s) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)]
        fs += [tuple(k + i for i in f) for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3))]
    me = bpy.data.meshes.new('blocks'); me.from_pydata(vs, [], fs); me.materials.append(mat('block%g' % glow, colour or PAL['Cyan'], glow=glow))
    return link(me, 'blocks')


def lines(segs, r, glow=4):
    """Glowing lines, one mesh: segs = [(a, b)]."""
    vs, fs = [], []
    for a, b in segs:
        a, b = Vector(a), Vector(b); d = (b - a)
        if d.length < 1e-4: continue
        d.normalize(); u = d.cross(Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))).normalized(); w = d.cross(u); k = len(vs)
        for p in (a, b): vs += [p + u * r, p + w * r, p - u * r, p - w * r]
        fs += [(k + i, k + (i + 1) % 4, k + 4 + (i + 1) % 4, k + 4 + i) for i in range(4)]
    me = bpy.data.meshes.new('lines'); me.from_pydata(vs, [], fs); me.materials.append(mat('line%g' % glow, PAL['Cyan'], glow=glow))
    return link(me, 'lines')


def half(objs, at, normal=(0, 0, 1), wire=.05, reach=1e9, blocks_n=300, spread=3.0, size=(.08, .35), glow=3):
    """Models half arrived: solid on the near side of a plane, bare cyan lines beyond it (as far as reach), blocks along the cut."""
    at, normal = Vector(at), Vector(normal).normalized(); segs, cut = [], []
    for o in objs:
        M = o.matrix_world; bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(M)
        side = [(v.co - at).dot(normal) for v in bm.verts]
        if min(side) > 0 or max(side) > 0:
            seen = set()
            for e in bm.edges:                                      # hard edges only, and one line where two walls meet
                if len(e.link_faces) == 2 and e.calc_face_angle(0) < .35: continue
                a, b = e.verts[0].co.copy(), e.verts[1].co.copy()
                da, db = (a - at).dot(normal), (b - at).dot(normal)
                if da <= 0 and db <= 0 or min(da, db) > reach: continue
                if da < 0: a = a.lerp(b, da / (da - db))
                if db < 0: b = b.lerp(a, db / (db - (a - at).dot(normal))) if db != da else b
                k = tuple(sorted((tuple(round(c, 1) for c in a), tuple(round(c, 1) for c in b))))
                if k in seen or (a - b).length < .35: continue
                seen.add(k); segs.append((a, b))
            r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=at, plane_no=normal, clear_outer=True)
            cut += [e.verts[0].co.lerp(e.verts[1].co, k / 6) for e in r['geom_cut'] if isinstance(e, bmesh.types.BMEdge) for k in range(7)]
        me = o.data.copy(); bm.to_mesh(me); bm.free()
        link(me, 'solid'); bpy.data.objects.remove(o)
    if segs: lines(segs, wire, glow)
    if cut:
        blocks([random.choice(cut) + normal * abs(random.gauss(0, spread)) + Vector([random.gauss(0, spread * .15) for _ in 'xyz']) for _ in range(blocks_n)], size)


def house(): return [o for n in HOUSE for o in est(n)]


def you(x, y, **k): return Person(x, y, height(x, y), hair='parted', hair_col=0x3A281C, cloth=0x9FB6C8, **k)


def reaching(face, hand):
    x, y = STONE[0] + .28, STONE[1] - .8
    p = you(x, y, turn=heading((x, y), STONE), bones=dict(lean=12, look=10))
    p.reach('r', (STONE[0] - .02, STONE[1] - .1, height(*STONE) + 1.66))
    return p


def undertaker(x, y, to, size=1.12):
    h = robed(x, y, height(x, y), heading((x, y), to), 0x0E0D11, size=size, hands=[(.34, .3, 1.05), (-.3, .16, .95)], eyes=0)
    t = heading((x, y), to)
    put('Estate.fbx', h[0].x, h[0].y, height(x, y), t + 200, part='Estate_Scythe')
    return h


# ---------------------------------------------------------------- the shots (ids match scene.json)

def yard(front=True):
    for n in FENCES: est(n)
    for x, y in D.YEWS: est('Yew', x, -y)


def stone_static(c, n=90, up=0.0):
    z = height(*c)
    pts = [(c[0] + random.uniform(-.42, .42), c[1] + random.choice((-.14, .14)), z + random.uniform(.2, 1.6)) for _ in range(n)]
    blocks(pts, (.01, .036), glow=5)
    light((c[0], c[1] - .5, z + 1.1), PAL['Cyan'], 14, .3)


def cam_at_stone(): return dict(pos=(STONE[0] - 1.9, STONE[1] + 1.35, height(*STONE) + .85), look=(STONE[0] + 1.75, STONE[1] - 1.9, height(*STONE) + 1.85), lens=20)


def s1():
    land(lit=2.5); woods(0, 40); yard(); house(); graves(); est('Grave_Cross', *STONE); stone_static(STONE)
    p = reaching(0, 0); grass(*STONE, 9, 260, lambda a, b: math.dist((a, b), STONE) > .8)
    h, e = p.at('hand_r', True), p.at('upperarm_r')
    blocks([h.lerp(e, random.random() ** 1.6) + Vector([random.gauss(0, .05) for _ in 'xyz']) for _ in range(90)], (.01, .035), glow=6)
    return cam_at_stone()


def s2():
    land(); woods(0, 40); yard(); graves(some=.45); est('Grave_Cross', *STONE); stone_static(STONE, 160)
    half(house(), (0, 0, 13), wire=.045, reach=26, blocks_n=1300, spread=6, size=(.12, .5), glow=1.8)
    p = reaching(0, 0); grass(*STONE, 9, 260, lambda a, b: math.dist((a, b), STONE) > .8)
    h, e = p.at('hand_r', True), p.at('upperarm_l')
    blocks([h.lerp(e, random.random()) + Vector([random.gauss(0, .1) for _ in 'xyz']) for _ in range(90)], (.01, .03), glow=6)
    return cam_at_stone()


def s3():
    land(); far_bank()
    at = (97, -128)
    undertaker(*at, (101, -98))
    grass(100, -118, 24, 2400, h=(.3, .8))
    scatter([N + 'Bush_Common.fbx'], 12, (50, 160, -200, -135), (.8, 1.6), z=height)
    return dict(pos=(103, -96, height(103, -96) + 5.2), look=(92.5, -165, 3.4), lens=42)


def far_bank():
    me = bpy.data.meshes.new('far'); me.from_pydata([(-900, -470, -1.2), (1100, -470, -1.2), (1100, -900, 60), (-900, -900, 60)], [], [(3, 2, 1, 0)])
    me.materials.append(mat('far', 0x46602F)); link(me, 'far')
    scatter([N + 'Pine_%d.fbx' % i for i in (1, 2, 4)], 170, (-140, 330, -560, -478), (14, 26), z=lambda x, y: (-470 - y) * .14 - 1.2, gap=4)


def s4():
    land(3.0); woods(90, 60)
    z = UP + .3
    lines([((a, -b, z), (c, -d, z)) for a, b, c, d in D.runs()] + [((a[0], -a[1], z), (b[0], -b[1], z)) for a, b in zip(D.FENCE, D.FENCE[1:] + D.FENCE[:1])] + [((a[0], -a[1], z), (b[0], -b[1], z)) for a, b in D.INNER], .16, 3)
    plan = [(100, 34, 114, 78), (114, 36, 150, 50), (150, 34, 164, 72), D.GRAVES, D.GLASS, D.CARRIAGE, D.ORCHARD]
    lines([(p, q) for a, b, c, d in plan for p, q in zip(((a, -b, z), (c, -b, z), (c, -d, z), (a, -d, z)), ((c, -b, z), (c, -d, z), (a, -d, z), (a, -b, z)))], .16, 3)
    ring = lambda x, y, r: lines([((x + r * math.cos(i / 24 * 6.283), y + r * math.sin(i / 24 * 6.283), z), (x + r * math.cos((i + 1) / 24 * 6.283), y + r * math.sin((i + 1) / 24 * 6.283), z)) for i in range(24)], .16, 3)
    ring(106, -84, 9); ring(65, -77, 17)
    maze = put('Estate.fbx', 0, 0, UP)
    keep = [o for o in maze if o.name.startswith('Estate_Maze_') or o.name.startswith('Estate_Fence_')]
    for o in maze:
        if o not in keep: bpy.data.objects.remove(o)
    half(keep, (72, -166, 0), (-.8, .6, 0), wire=.05, reach=14, blocks_n=1100, spread=6, size=(.2, .7), glow=2)
    return dict(pos=(196, -262, 58), look=(84, -128, 0), lens=30)


def s5():
    land(lit=.6); woods(90, 0)
    half(house(), (0, 0, 21), wire=.03, blocks_n=1400, spread=4, size=(.12, .5), glow=1.6)
    light((106, -96, 26), PAL['Cyan'], 9000, 4)
    grass(120, -112, 16, 500)
    return dict(pos=(133, -128, height(133, -128) + 1.5), look=(120, -70, 20.5), lens=20)


def s6():
    land(lit=9); woods(60, 0); house()
    grass(128, -78, 14, 300, lambda a, b: abs(a - 132) > 2.5)
    for x, y in ((117, -58), (147, -56), (132, -53)): light((x, y, 5), 0xFFB060, 700, 1)
    return dict(pos=(133.5, -90, height(133, -90) + 1.7), look=(130, -50, 9), lens=22)


def s7():
    land(); woods(0, 0); graves()
    est('Open_Grave', *OPEN)
    x, y = OPEN[0], OPEN[1] + 1.9
    z = height(x, y)
    half(est('Grave_C', x, y), (0, 0, z + 1.02), wire=.006, blocks_n=170, spread=.16, size=(.012, .05), glow=5)
    c = bpy.data.curves.new('name', 'FONT'); c.body = 'YOUR NA'; c.size, c.align_x, c.extrude = .17, 'CENTER', .004
    o = bpy.data.objects.new('name', c); bpy.context.scene.collection.objects.link(o)
    lo = min(v.co.y for v in model('Estate.fbx', 'Estate_Grave_C')[0][0].vertices if v.co.z > 1)
    o.location, o.rotation_euler = (x - .04, y + lo - .004, z + .72), (math.radians(90), 0, 0)
    o.data.materials.append(mat('carved', 0x1C1A1A))
    blocks([(x + .33 + random.gauss(0, .025), y + lo - .02, z + .78 + random.gauss(0, .04)) for _ in range(26)], (.008, .022), glow=8)
    light((x + .4, y - .8, z + 1.5), PAL['Cyan'], 16, .25)
    grass(x, y - .5, 6, 240, lambda a, b: abs(a - x) > 1.3 or not -3.6 < b - y < .5, (.12, .32))
    return dict(pos=(x - 1.3, y - 4.3, z + 2.4), look=(x + .1, y - .6, z + .62), lens=38, fstop=4, focus=(x, y - .1, z + .7))


def s8():
    land(lit=2.5); woods(0, 40); yard(); house(); graves(); est('Grave_Cross', *STONE)
    p = reaching(0, 0); grass(*STONE, 9, 260, lambda a, b: math.dist((a, b), STONE) > .8)
    return dict(pos=(STONE[0] - 3.9, STONE[1] + 2.2, height(*STONE) + 1.6), look=(STONE[0] + 3, STONE[1] - 2.6, height(*STONE) + 2.7), lens=21)


SHOTS = {'d1': s1, 'd2': s2, 'd3': s3, 'd4': s4, 'd5': s5, 'd6': s6, 'd7': s7, 'd8': s8}


def render(shot, path, quality):
    begin({'d3': BEFORE, 'd4': ABOVE}.get(shot, DUSK), **quality)
    cam = SHOTS[shot]()
    shoot(path, **cam)
