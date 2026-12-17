# The temple ruins on the Reborn side of the river, and the Plains' hoodoos, for Water Road (Bruce 12-17).
# Run in Blender 5.x (by hand or headless with the bpy module); it rebuilds the scene and writes
# Assets/WaterRoad/Art/Ruins.fbx (set WR_ART to export somewhere else).
#
# Look: older than anyone in the valley, built by someone nobody remembers. Stepped platforms in the
# old style of the southern Americas: each tier a sloping base wall (talud) under an upright framed
# panel (tablero) with a cornice, steep stairs between balustrades ending in carved serpent heads,
# shrines on top. Nothing is clean: facing stones are gone in places and the darker rubble core shows,
# corners have slumped into scree, stairs are missing treads, roofs have fallen in, moss takes every
# ledge and vines hang down the walls, traces of red and turquoise plaster survive in the panels.
# Every model stands on its origin with its stair (front) facing Blender -Y (Unity +Z).
# Empties named Grow_* mark ledges where the world builder puts the game's own bushes and trees.
import bpy, bmesh, math, os, sys, importlib, random
from mathutils import Vector, Matrix, noise
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Users\bruce\water-road\Art\Blender"
sys.path.insert(0, HERE)
import artkit
importlib.reload(artkit)
from artkit import Kit, clear_scene, export, tris

for name, spec in {
    "Ruin Stone": ("#8C8574", 0.9, 0), "Ruin Stone Dark": ("#6B665B", 0.9, 0), "Ruin Block": ("#A39983", 0.85, 0),
    "Ruin Moss": ("#58733B", 0.95, 0), "Ruin Moss Dark": ("#3D5A2D", 0.95, 0), "Ruin Paint": ("#8E4A36", 0.9, 0),
    "Ruin Paint Teal": ("#4C7A74", 0.9, 0), "Ruin Earth": ("#866848", 0.95, 0), "Ruin Root": ("#5A4431", 0.9, 0),
    "Ruin Vine": ("#3F5B2B", 0.95, 0), "Ruin Stone Warm": ("#978A70", 0.9, 0), "Ruin Lichen": ("#A6A68A", 0.9, 0),
    "Badland Rust": ("#A8603A", 0.95, 0), "Badland Ochre": ("#B97A4C", 0.95, 0), "Badland Cream": ("#CBA676", 0.95, 0),
    "Badland Deep": ("#8F543A", 0.95, 0), "Badland Cap": ("#6E5A4A", 0.9, 0),
}.items():
    artkit.PALETTE[name] = spec

clear_scene()
STONE, DARK, BLOCK, MOSS, MOSSD = "Ruin Stone", "Ruin Stone Dark", "Ruin Block", "Ruin Moss", "Ruin Moss Dark"
PAINT, TEAL, EARTH, ROOT, VINE = "Ruin Paint", "Ruin Paint Teal", "Ruin Earth", "Ruin Root", "Ruin Vine"
STEP_RISE, STEP_RUN = 0.26, 0.32          # climbable: under a person's step (CharacterController step offset 0.3); 0.28 with
                                          # jittered treads made risers up to 0.33 and walkers stuck partway up (12-17)
OUT = []
GROW = []


def hexa(k, pts, mat):
    """Eight corners (bottom four then top four, counter-clockwise from above) as a closed block."""
    faces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]]
    return k.poly(pts, faces, mat)


def side_frame(side, w, d):
    """For side 0..3 (front -Y, right +X, back +Y, left -X): (origin on that edge's left end, along, outward)."""
    hw, hd = w / 2, d / 2
    return [(Vector((-hw, -hd, 0)), Vector((1, 0, 0)), Vector((0, -1, 0)), w),
            (Vector((hw, -hd, 0)), Vector((0, 1, 0)), Vector((1, 0, 0)), d),
            (Vector((hw, hd, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0)), w),
            (Vector((-hw, hd, 0)), Vector((0, -1, 0)), Vector((-1, 0, 0)), d)][side]


def tier(k, c, w, d, z0, talud, tablero, rng, ruin=0.15, gap=None, seg=4.2, paint=0.12, grow=True):
    """One talud-tablero tier, w x d at its foot, standing on z0. gap=(side, half-width) leaves room for a stair.
    Returns the size of the platform on top."""
    batter = talud / math.tan(math.radians(62))
    inset = batter + 0.35
    top_w, top_d = w - 2 * inset, d - 2 * inset
    zt = z0 + talud
    # The rubble core: what shows where facing stones have fallen.
    k.box((c.x, c.y, z0 + (talud + tablero) / 2 - 0.05), (w - 2 * inset - 0.4, d - 2 * inset - 0.4, talud + tablero - 0.1), DARK)
    k.box((c.x, c.y, z0 + talud / 2), (w - 2 * batter - 0.6, d - 2 * batter - 0.6, talud), DARK)
    for side in range(4):
        o, a, out, L = side_frame(side, w, d)
        n = max(2, int(L / seg))
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            if gap and gap[0] == side and any(abs((t0 + t1) / 2 * L - L / 2 - cx) < gap[1] for cx in (gap[2] if len(gap) > 2 else (0.0,))):
                continue
            p0 = o + a * (t0 * L) + Vector((c.x, c.y, 0)); p1 = o + a * (t1 * L) + Vector((c.x, c.y, 0))
            r = rng.random()
            if r < ruin * 0.55:          # gone: the core shows, the stones lie at the foot
                for j in range(rng.randint(1, 3)):
                    m = p0.lerp(p1, rng.random()) + out * rng.uniform(1.0, 4.5)
                    s = rng.uniform(0.7, 1.6)
                    k.box((m.x, m.y, z0 + s * 0.3), (s * 1.3, s, s * 0.7), BLOCK if rng.random() < 0.5 else STONE,
                          rot=(rng.uniform(-.4, .4), rng.uniform(-.4, .4), rng.uniform(0, 3)), jitter=0.12)
                continue
            sag = rng.uniform(0.3, 1.2) if r < ruin else 0.0
            jt = 0.05
            # talud: a sloping slab
            b0 = p0 + Vector((0, 0, z0 - sag)); b1 = p1 + Vector((0, 0, z0 - sag))
            back = -out * (batter + 0.9)
            pts = [b0, b1, b1 + back, b0 + back,
                   b0 - out * batter + Vector((0, 0, talud)), b1 - out * batter + Vector((0, 0, talud)),
                   b1 + back + Vector((0, 0, talud)), b0 + back + Vector((0, 0, talud))]
            pts = [tuple(v + Vector((k.jit(jt), k.jit(jt), k.jit(jt)))) for v in pts]
            hexa(k, pts, STONE)
            # tablero: an upright panel standing a little proud of the talud's top, framed, with a cornice
            if r < ruin and rng.random() < 0.5:
                continue
            q0 = p0 - out * (batter - 0.25) + Vector((0, 0, zt - sag)); q1 = p1 - out * (batter - 0.25) + Vector((0, 0, zt - sag))
            mid = (q0 + q1) / 2; ln = (q1 - q0).length
            yaw = math.atan2(a.y, a.x)
            th = 0.9
            # frame: bottom band, two posts, cornice; recessed panel between
            k.box(mid - out * (th / 2) + Vector((0, 0, 0.25)), (ln + 0.02, th, 0.5), BLOCK, rot=(0, 0, yaw), jitter=0.03)
            k.box(mid - out * (th / 2 + 0.25) + Vector((0, 0, tablero / 2)), (ln, th, tablero), STONE, rot=(0, 0, yaw), jitter=0.03)
            panel = PAINT if rng.random() < paint else (TEAL if rng.random() < paint * 0.35 else STONE)
            k.box(mid - out * 0.08 + Vector((0, 0, tablero / 2 + 0.1)), (ln * 0.78, 0.2, tablero - 1.0), panel, rot=(0, 0, yaw), jitter=0.02)
            k.box(mid + out * 0.05 + Vector((0, 0, tablero - 0.25)), (ln + 0.25, th + 0.5, 0.5), BLOCK, rot=(0, 0, yaw), jitter=0.04)
            if grow and rng.random() < 0.18:
                g = mid - out * (inset + 0.6); GROW.append(Vector((g.x, g.y, z0 + talud + tablero)))
    return top_w, top_d, z0 + talud + tablero


def stair(k, c, front_y, z0, z1, width, rng, missing=0.05, heads=True, alfarda=True):
    """A stair running up toward +Y from front_y (its foot) to height z1, between two balustrades."""
    n = max(2, int(round((z1 - z0) / STEP_RISE)))
    rise = (z1 - z0) / n
    for i in range(n):
        y = front_y + i * STEP_RUN + STEP_RUN / 2
        z = z0 + i * rise + rise / 2
        if rng.random() < missing and 2 < i < n - 3:
            # A broken tread: the stone is gone from one end and the rubble core shows in the hole. The rest
            # of the tread stays, so there is always a lane up the middle: a whole missing tread is a 0.56 m
            # step, more than a person climbs (CharacterController step offset 0.3), and walkers stuck there.
            hole = width * rng.uniform(0.2, 0.38)
            side = rng.choice((-1, 1))
            keep = width - hole
            k.box((c.x - side * hole / 2, y + 0.6, z - 0.6), (keep, STEP_RUN + 1.2, rise + 1.2), BLOCK if i % 7 else STONE)
            k.box((c.x + side * (width / 2 - hole / 2), y, z - rise * 0.8), (hole, STEP_RUN, rise * 0.6), DARK, jitter=0.05)
            continue
        # Worn but level: tread tops are never jittered up or down (every riser stays exactly one rise).
        k.box((c.x + k.jit(0.04), y + 0.6, z - 0.6), (width + k.jit(0.08), STEP_RUN + 1.2, rise + 1.2), BLOCK if i % 7 else STONE)
    run = n * STEP_RUN
    if alfarda:
        # balustrades: sloping, then near the top they turn steep and end in a block (the old style)
        for s in (-1, 1):
            x = c.x + s * (width / 2 + 0.7)
            top_break = 0.86
            yb, zb = front_y + run * top_break, z0 + (z1 - z0) * top_break
            pts = [Vector((x - 0.7, front_y - 0.2, z0)), Vector((x + 0.7, front_y - 0.2, z0)), Vector((x + 0.7, yb, z0)), Vector((x - 0.7, yb, z0)),
                   Vector((x - 0.7, front_y - 0.2, z0 + 1.3)), Vector((x + 0.7, front_y - 0.2, z0 + 1.3)), Vector((x + 0.7, yb, zb + 1.3)), Vector((x - 0.7, yb, zb + 1.3))]
            hexa(k, [tuple(p) for p in pts], STONE)
            k.box((x, yb + (run * (1 - top_break)) / 2, (zb + z1) / 2 + 1.0), (1.5, run * (1 - top_break) + 0.4, (z1 - zb) + 2.2), BLOCK, jitter=0.05)
            if heads:
                serpent_head(k, Vector((x, front_y - 1.1, z0)), rng, broken=rng.random() < 0.3)
    return run


def serpent_head(k, at, rng, broken=False, s=1.0):
    """A big carved serpent head at a balustrade's foot, jaws open toward -Y."""
    x, y, z = at
    k.box((x, y + 0.4 * s, z + 0.7 * s), (1.5 * s, 2.0 * s, 1.4 * s), BLOCK, jitter=0.06)            # skull
    if broken:
        k.box((x + 0.3, y - 1.4 * s, z + 0.3 * s), (1.0 * s, 1.0 * s, 0.6 * s), BLOCK, rot=(0.3, 0.2, 0.6), jitter=0.1)
        return
    k.box((x, y - 0.9 * s, z + 1.05 * s), (1.4 * s, 1.2 * s, 0.55 * s), BLOCK, rot=(-0.12, 0, 0), jitter=0.04)   # upper jaw
    k.box((x, y - 0.8 * s, z + 0.3 * s), (1.3 * s, 1.1 * s, 0.4 * s), STONE, jitter=0.04)                       # lower jaw
    for sx in (-0.45, 0.45):
        k.prism((x + sx * s, y - 1.3 * s, z + 0.55 * s), 0.12 * s, 0.0, 0.45 * s, 4, BLOCK)                 # fangs
        k.box((x + sx * s * 1.3, y + 0.1 * s, z + 1.5 * s), (0.45 * s, 0.8 * s, 0.35 * s), STONE, jitter=0.03)   # brow
    k.prism((x, y + 1.6 * s, z + 0.9 * s), 0.55 * s, 0.25 * s, 0.6 * s, 6, STONE, rot=(math.pi / 2, 0, 0))     # curl of the body


def shrine(k, c, z, w, d, rng, collapse=0.4):
    """A shrine on a summit: walls, a doorway with two posts toward -Y, a fallen-in roof, a broken roof comb."""
    wall_h, t = 4.2, 0.9
    k.box((c.x, c.y, z + 0.3), (w + 1.2, d + 1.2, 0.6), BLOCK, jitter=0.04)
    for side in range(4):
        o, a, out, L = side_frame(side, w, d)
        n = max(2, int(L / 1.6))
        for i in range(n):
            u = (i + 0.5) / n * L
            p = o + a * u + Vector((c.x, c.y, 0)) - out * (t / 2)
            if side == 0 and abs(u - L / 2) < w * 0.18:
                continue                                     # the doorway
            h = wall_h * (1 - rng.random() * collapse * (0.4 if side == 0 else 1)) if rng.random() < 0.55 else wall_h
            yaw = math.atan2(a.y, a.x)
            k.box((p.x, p.y, z + 0.6 + h / 2), (L / n + 0.03, t, h), STONE if rng.random() > 0.12 else PAINT, rot=(0, 0, yaw), jitter=0.04)
    for sx in (-1, 1):
        k.box((c.x + sx * w * 0.18, c.y - d / 2 + 0.2, z + 0.6 + wall_h / 2), (0.8, 0.9, wall_h), BLOCK, jitter=0.03)
    k.box((c.x, c.y - d / 2 + 0.2, z + 0.6 + wall_h + 0.3), (w * 0.5, 1.0, 0.6), BLOCK, jitter=0.03)   # lintel
    # the roof: only the back half still on, the front fallen inside as slabs
    k.box((c.x, c.y + d * 0.22, z + 0.6 + wall_h + 0.45), (w + 0.6, d * 0.56, 0.9), STONE, jitter=0.06)
    for j in range(4):
        k.box((c.x + k.jit(w * 0.3), c.y - d * 0.1 + k.jit(d * 0.15), z + 1.0 + j * 0.3), (rng.uniform(1.5, 3), rng.uniform(1, 2), 0.5),
              DARK, rot=(rng.uniform(-.4, .4), rng.uniform(-.4, .4), rng.uniform(0, 3)), jitter=0.08)
    # roof comb: a tall pierced crest, its top broken off
    cy = c.y + d * 0.3
    for i in range(5):
        x = c.x + (i - 2) * w * 0.18
        h = 3.5 - abs(i - 2) * 0.6 - rng.random() * 1.6
        k.box((x, cy, z + 0.6 + wall_h + 0.9 + h / 2), (w * 0.12, 0.7, h), BLOCK, jitter=0.05)
    k.box((c.x, cy, z + 0.6 + wall_h + 1.3), (w * 0.95, 0.75, 0.6), BLOCK, jitter=0.04)
    GROW.append(Vector((c.x - w * 0.6, c.y + d * 0.3, z + 0.6)))
    GROW.append(Vector((c.x + w * 0.55, c.y - d * 0.2, z + 0.6)))


def vines(k, c, ledges, rng, count, tier_h):
    """Vines hanging down the walls from the tier edges (the tablero faces), and roots over the edges."""
    for _ in range(count):
        side = rng.randrange(1, 4) if rng.random() < 0.8 else 0
        lw, ld, lz = rng.choice(ledges)
        o, a, out, L = side_frame(side, lw + 1.0, ld + 1.0)
        u = rng.uniform(0.08, 0.92) * L
        if side == 0 and abs(u - L / 2) < 8:
            continue
        p = o + a * u + Vector((c.x, c.y, 0)) + out * 0.25
        top = lz - 0.1
        ln = rng.uniform(1.5, tier_h * (1.6 if rng.random() < 0.3 else 0.9))
        yaw = math.atan2(a.y, a.x)
        k.box((p.x, p.y, top - ln / 2), (rng.uniform(0.5, 1.3), 0.14, ln), VINE, rot=(0, 0, yaw), jitter=0.12)
        if rng.random() < 0.35:
            k.prism((p.x, p.y, top - 0.2), 0.16, 0.06, rng.uniform(2, 4), 5, ROOT, rot=(math.pi * 0.85, 0, yaw + rng.uniform(-.4, .4)), jitter=0.04)


def weather(k, seed):
    """Moss on what faces up, damp at the foot, green streaks down the walls, by a 3D noise."""
    bm = k.bm
    mi = {name: k.mi(name) for name in (STONE, DARK, BLOCK, MOSS, MOSSD, PAINT, TEAL, "Ruin Stone Warm", "Ruin Lichen")}
    off = Vector((seed * 13.1, seed * 7.7, seed * 3.3))
    bm.normal_update()
    for f in bm.faces:
        m = f.material_index
        if m not in (mi[STONE], mi[BLOCK], mi[PAINT], mi[TEAL]):
            continue
        cen = f.calc_center_median()
        nz = f.normal.z
        nv = noise.noise(cen * 0.11 + off)
        nv2 = noise.noise(cen * 0.37 + off * 2)
        if nz > 0.6 and nv + nv2 * 0.4 > -0.15:
            f.material_index = mi[MOSS] if nv2 > -0.2 else mi[MOSSD]
        elif nz > 0.2 and nv > 0.1:
            f.material_index = mi[MOSS]
        elif abs(nz) < 0.35 and nv > 0.42:
            f.material_index = mi[MOSSD]
        elif abs(nz) < 0.35 and cen.z < 2.2 and nv2 > 0.0:
            f.material_index = mi[DARK]
        elif m == mi[STONE] and nv2 < -0.3:
            f.material_index = mi["Ruin Stone Warm"]
        elif m == mi[STONE] and nv2 > 0.45:
            f.material_index = mi["Ruin Lichen"]


def finish(k, name, seed):
    weather(k, seed)
    ob = k.to_object(name)
    for i, g in enumerate(GROW):
        e = bpy.data.objects.new(f"Grow_{i}", None)
        bpy.context.scene.collection.objects.link(e)
        e.location = g
        e.parent = ob
        OUT.append(e)
    GROW.clear()
    OUT.append(ob)
    return ob


def stepped_pyramid(name, base_w, base_d, tiers, tier_h, seed, stair_w, shrine_w=None, twin=False, ruin=0.15,
                    slump_corner=None, buried=None, round_shrine=False):
    rng = random.Random(seed)
    k = Kit(seed)
    c = Vector((0, 0, 0))
    w, d, z = base_w, base_d, 0.0
    talud, tablero = tier_h * 0.58, tier_h * 0.42
    stairs_x = [-base_w * 0.2, base_w * 0.2] if twin else [0.0]
    gaps_half = (stair_w / 2 + 1.6)
    ledges = []
    for i in range(tiers):
        gap = (0, gaps_half, stairs_x)   # clear the front segments under each stair
        tw, td, zt = tier(k, c, w, d, z, talud, tablero, rng, ruin=ruin * (1 + i * 0.15), gap=gap)
        ledges.append((tw, td, zt))
        w, d, z = tw, td, zt
    top_w, top_d, top_z = w, d, z
    k.box((0, 0, top_z - 0.25), (top_w, top_d, 0.5), BLOCK, jitter=0.05)
    # stairs: from in front of the base up the front face to the summit
    for sx in stairs_x:
        n = int(round(top_z / STEP_RISE))
        run = n * STEP_RUN
        foot = -top_d / 2 - run + 0.5
        stair(k, Vector((sx, 0, 0)), foot, 0.0, top_z, stair_w, rng, missing=0.04 + ruin * 0.2)
        # a solid ramp core under the steps so nothing shows through
        pts = [Vector((sx - stair_w / 2, foot, 0)), Vector((sx + stair_w / 2, foot, 0)), Vector((sx + stair_w / 2, -top_d / 2, 0)), Vector((sx - stair_w / 2, -top_d / 2, 0)),
               Vector((sx - stair_w / 2, foot, 0.1)), Vector((sx + stair_w / 2, foot, 0.1)), Vector((sx + stair_w / 2, -top_d / 2, top_z - 0.6)), Vector((sx - stair_w / 2, -top_d / 2, top_z - 0.6))]
        hexa(k, [tuple(p) for p in pts], DARK)
    # shrines
    if twin:
        for j, sx in enumerate(stairs_x):
            if j == 1:   # one shrine is only a ruin of stubs and slabs
                for q in range(10):
                    k.box((sx + rng.uniform(-4, 4), rng.uniform(-3, 3), top_z + 0.5), (rng.uniform(1, 2.6), rng.uniform(0.8, 1.6), rng.uniform(0.6, 2.2)),
                          STONE, rot=(rng.uniform(-.3, .3), rng.uniform(-.3, .3), rng.uniform(0, 3)), jitter=0.1)
                GROW.append(Vector((sx, 0, top_z)))
            else:
                shrine(k, Vector((sx, top_d * 0.05, 0)), top_z, top_w * 0.34, top_d * 0.55, rng)
    elif round_shrine:
        # a round shrine (the wind temples of the old style): a drum, its conical roof long gone
        k.prism((0, top_d * 0.05, top_z), top_w * 0.32, top_w * 0.32, 0.6, 16, BLOCK)
        for i in range(16):
            a = i / 16 * math.tau
            if abs(a - math.pi * 1.5) < 0.45:
                continue
            h = 4.0 - (rng.random() * 2.5 if rng.random() < 0.5 else 0)
            r = top_w * 0.3
            k.box((math.cos(a) * r, top_d * 0.05 + math.sin(a) * r, top_z + 0.6 + h / 2), (r * 0.42, 0.9, h), STONE, rot=(0, 0, a + math.pi / 2), jitter=0.04)
        GROW.append(Vector((0, top_d * 0.05, top_z + 0.6)))
    else:
        shrine(k, Vector((0, top_d * 0.06, 0)), top_z, shrine_w or top_w * 0.62, top_d * 0.6, rng)
    # a slumped corner: the tiers there have slid into a scree slope
    if slump_corner is not None:
        sx, sy = slump_corner
        for q in range(int(base_w * 1.2)):
            t = rng.random()
            r = base_w * 0.5 * (0.55 + 0.6 * t)
            x = sx * r + rng.uniform(-6, 6); y = sy * r + rng.uniform(-6, 6)
            zz = max(0.3, top_z * (1 - t) * 0.6 * rng.uniform(0.4, 1.0))
            s = rng.uniform(0.9, 2.4)
            k.box((x, y, zz * 0.5), (s * 1.4, s, s * 0.8), STONE if rng.random() < 0.6 else BLOCK,
                  rot=(rng.uniform(-.5, .5), rng.uniform(-.5, .5), rng.uniform(0, 3)), jitter=0.15)
        # an earthen scree wedge over that corner
        cx, cy = sx * base_w * 0.42, sy * base_d * 0.42
        k.blob((cx, cy, top_z * 0.18), (base_w * 0.55, base_d * 0.55, top_z * 0.7), EARTH, subdiv=2, jitter=0.12, top_mat=MOSS, top_dot=0.55)
    if buried is not None:
        # half buried: earth drifts banked against one side and the back
        bx, by, frac = buried
        k.blob((bx * base_w * 0.45, by * base_d * 0.45, 0), (base_w * 1.1, base_d * 0.9, top_z * frac * 2), EARTH, subdiv=2, jitter=0.1, top_mat=MOSS, top_dot=0.6)
    vines(k, c, ledges, rng, int(base_w * 0.9), tier_h)
    # ledge greenery
    for i in range(int(base_w * 0.25)):   # on a tier's top edge, never in the air
        lw, ld, lz = ledges[rng.randrange(len(ledges) - 1)] if len(ledges) > 1 else ledges[0]
        side = rng.randrange(1, 4); o, a, out, L = side_frame(side, lw + 0.5, ld + 0.5)
        GROW.append(o + a * rng.uniform(0.1, 0.9) * L + Vector((0, 0, lz)))
    return finish(k, name, seed)


def ballcourt(name, seed):
    """An I-shaped court between two long sloping walls, a stone ring set high in each."""
    rng = random.Random(seed); k = Kit(seed)
    L, gap = 36.0, 10.0
    for s in (-1, 1):
        x = s * (gap / 2 + 3.5)
        # the sloping bench and the upright wall behind
        for i in range(9):
            y0 = -L / 2 + i * L / 9; y1 = y0 + L / 9
            if rng.random() < 0.12:
                continue
            xi = s * gap / 2
            pts = [Vector((xi, y0, 0)), Vector((xi, y1, 0)), Vector((xi + s * 4, y1, 0)), Vector((xi + s * 4, y0, 0)),
                   Vector((xi + s * 2.4, y0, 2.4)), Vector((xi + s * 2.4, y1, 2.4)), Vector((xi + s * 4, y1, 2.4)), Vector((xi + s * 4, y0, 2.4))]
            if s > 0:
                pts = [pts[3], pts[2], pts[1], pts[0], pts[7], pts[6], pts[5], pts[4]]
            hexa(k, [tuple(p + Vector((k.jit(0.05), k.jit(0.05), k.jit(0.05)))) for p in pts], STONE)
            h = 5.0 - (rng.random() * 2.5 if rng.random() < 0.3 else 0)
            k.box((xi + s * 5.0, (y0 + y1) / 2, h / 2), (2.2, L / 9 + 0.02, h), STONE, jitter=0.05)
        # the ring, high on the wall, facing across the court
        rx = s * (gap / 2 + 3.9)
        for i in range(12):
            a = i / 12 * math.tau
            k.box((rx, math.cos(a) * 0.9, 4.0 + math.sin(a) * 0.9), (0.5, 0.55, 0.55), BLOCK, rot=(a, 0, 0))
    for s in (-1, 1):   # end zones: low platforms
        k.box((0, s * (L / 2 + 4), 0.7), (gap + 15, 8, 1.4), STONE, jitter=0.06)
    for q in range(26):
        k.box((rng.uniform(-12, 12), rng.uniform(-L / 2, L / 2), 0.25), (rng.uniform(0.6, 1.5),) * 2 + (0.5,), BLOCK,
              rot=(rng.uniform(-.4, .4), rng.uniform(-.4, .4), rng.uniform(0, 3)), jitter=0.1)
    for i in range(8):
        GROW.append(Vector((rng.choice((-1, 1)) * rng.uniform(9, 11), rng.uniform(-L / 2, L / 2), 2.5)))
    return finish(k, name, seed)


def small_pieces():
    rng = random.Random(77)
    # a square pillar with carved bands
    k = Kit(11)
    k.box((0, 0, 0.3), (1.6, 1.6, 0.6), BLOCK, jitter=0.03)
    for i in range(5):
        k.box((0, 0, 0.6 + i * 1.2 + 0.55), (1.15 - (i % 2) * 0.08, 1.15 - (i % 2) * 0.08, 1.1), STONE if i % 2 else BLOCK, jitter=0.03)
    k.box((0, 0, 6.9), (1.7, 1.7, 0.7), BLOCK, jitter=0.04)
    finish(k, "Ruin_Column", 11)
    k = Kit(12)
    k.box((0, 0, 0.3), (1.6, 1.6, 0.6), BLOCK, jitter=0.03)
    for i in range(2):
        k.box((0, 0, 0.6 + i * 1.2 + 0.55), (1.15, 1.15, 1.1), STONE, jitter=0.06)
    k.box((0.2, 0.1, 3.0), (1.1, 1.0, 0.6), STONE, rot=(0.2, 0.15, 0.4), jitter=0.1)
    k.box((1.8, 0.6, 0.35), (1.2, 1.2, 1.1), BLOCK, rot=(0.6, 0.2, 0.5), jitter=0.06)
    finish(k, "Ruin_ColumnBroken", 12)
    k = Kit(13)
    for i in range(5):
        k.box((i * 1.22 + k.jit(0.15), k.jit(0.2), 0.58), (1.12, 1.15, 1.15), STONE if i % 2 else BLOCK, rot=(0, 0, k.jit(0.12)), jitter=0.05)
    k.box((-1.0, 0.3, 0.3), (1.6, 1.6, 0.6), BLOCK, rot=(0, 0, 0.4), jitter=0.04)
    finish(k, "Ruin_ColumnFallen", 13)
    # a carved stela: a tall slab with figures in low relief
    k = Kit(14)
    k.box((0, 0, 2.0), (1.6, 0.6, 4.0), STONE, jitter=0.03)
    for j in range(6):
        k.box((k.jit(0.4), -0.33, 0.6 + j * 0.55), (rng.uniform(0.4, 1.2), 0.12, 0.35), BLOCK, jitter=0.02)
    k.box((0, 0, 4.15), (1.75, 0.7, 0.3), BLOCK)
    k.box((0, 0, 0.15), (2.2, 1.4, 0.3), BLOCK, jitter=0.03)
    finish(k, "Ruin_Stela", 14)
    # a lone serpent head on its own plinth (a guardian at the causeway's end)
    k = Kit(15)
    k.box((0, 0.6, 0.5), (2.6, 3.4, 1.0), STONE, jitter=0.04)
    serpent_head(k, Vector((0, 0.2, 1.0)), rng, s=1.6)
    finish(k, "Ruin_SerpentHead", 15)
    # a causeway segment: 8 m of paving between curbs, some slabs tipped or gone
    k = Kit(16)
    for i in range(4):
        for j in range(3):
            if rng.random() < 0.08:
                continue
            tip = (rng.uniform(-.06, .06), rng.uniform(-.06, .06), 0) if rng.random() < 0.2 else (0, 0, 0)
            k.box(((j - 1) * 2.35, (i - 1.5) * 2.0, 0.15 + k.jit(0.05)), (2.3, 1.95, 0.4), BLOCK if (i + j) % 3 else STONE, rot=tip, jitter=0.03)
    for s in (-1, 1):
        k.box((s * 3.9, 0, 0.35), (0.7, 8.0, 0.7), STONE, jitter=0.05)
    finish(k, "Ruin_CausewaySeg", 16)
    # a broken court wall on a sloping base
    k = Kit(17)
    for i in range(6):
        h = max(0.6, 3.6 * (0.55 + 0.45 * math.sin(i * 1.3 + 0.5)) * rng.uniform(0.6, 1.1))
        if rng.random() < 0.15:
            continue
        k.box((i * 2.1 - 5.2, 0, 0.45), (2.1, 2.4, 0.9), STONE, jitter=0.05)
        k.box((i * 2.1 - 5.2, 0, 0.9 + h / 2), (2.05, 1.2, h), STONE, jitter=0.06)
    for q in range(7):
        k.box((rng.uniform(-6, 6), rng.uniform(1.2, 3.2) * rng.choice((-1, 1)), 0.3), (rng.uniform(.6, 1.3),) * 2 + (0.55,), BLOCK,
              rot=(rng.uniform(-.4, .4), rng.uniform(-.4, .4), rng.uniform(0, 3)), jitter=0.08)
    GROW.append(Vector((rng.uniform(-4, 4), 0, 1.0)))
    finish(k, "Ruin_Wall", 17)
    # a low altar platform with a stair on each side
    k = Kit(18)
    tier(k, Vector((0, 0, 0)), 9, 9, 0.0, 1.0, 0.8, rng, ruin=0.2, seg=3.0, paint=0.25, grow=False)
    for side in range(4):
        R = Matrix.Rotation(side * math.pi / 2, 3, "Z")
        for i in range(6):
            p = R @ Vector((0, -4.9 + i * 0.34, i * 0.3 + 0.15))
            k.box(tuple(p), (2.4, 0.4, 0.3) if side % 2 == 0 else (0.4, 2.4, 0.3), BLOCK, jitter=0.02)
    GROW.append(Vector((2.5, 2.5, 1.8)))
    finish(k, "Ruin_Altar", 18)
    # rubble heaps
    k = Kit(19)
    for q in range(22):
        s = rng.uniform(0.6, 1.9)
        k.box((rng.gauss(0, 2.2), rng.gauss(0, 2.2), s * 0.3 + rng.random() * 0.8), (s * 1.3, s, s * 0.7), STONE if q % 3 else BLOCK,
              rot=(rng.uniform(-.5, .5), rng.uniform(-.5, .5), rng.uniform(0, 3)), jitter=0.12)
    finish(k, "Ruin_Rubble", 19)


def hoodoos():
    """Rock pillars of the badlands: soft banded stone that flares at the foot, wears thin into a neck
    under a hard dark caprock, and leans a little. One continuous skin (rings every ~0.6 m with a smooth
    noise field on the radius), so it reads as eroded rock rather than stacked discs; the harder cream
    bands stand slightly proud, as they do in real hoodoos."""
    bands = ["Badland Rust", "Badland Ochre", "Badland Cream", "Badland Deep"]
    sides = 11
    for idx, (h, r) in enumerate([(12, 2.4), (16, 2.9), (9, 2.0), (19, 3.2), (14, 2.6)]):
        rng = random.Random(300 + idx); k = Kit(300 + idx)
        # Band sequence of uneven thickness, bottom to top.
        seq, zb = [], 0.0
        while zb < h:
            t = rng.uniform(0.5, 2.2)
            seq.append((zb, zb + t, bands[rng.randrange(len(bands))]))
            zb += t
        def band_at(z):
            for a, b, m in seq:
                if a <= z < b:
                    return m
            return seq[-1][2]
        n = max(8, int(h / 0.6))
        lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0)).normalized() * rng.uniform(0.02, 0.07)
        off = Vector((rng.uniform(0, 50), rng.uniform(0, 50), idx * 7.0))
        verts, rings = [], []
        for i in range(n + 1):
            t = i / n
            z = h * t
            # Profile: a flared foot, a body that tapers, a pinched neck just under the cap.
            prof = 1.0 + 0.55 * math.exp(-(t / 0.12) ** 2) - 0.25 * t - 0.38 * math.exp(-((t - 0.97) / 0.09) ** 2)
            if band_at(z) == "Badland Cream":
                prof *= 1.06
            centre = lean * z + Vector((noise.noise(off + Vector((0, 0, z * 0.15))) * 0.5,
                                        noise.noise(off + Vector((9, 0, z * 0.15))) * 0.5, 0))
            ring = []
            for j in range(sides):
                a = j * 2 * math.pi / sides + idx
                d = Vector((math.cos(a), math.sin(a), 0))
                wob = 1 + 0.16 * noise.noise(off + d * 1.3 + Vector((0, 0, z * 0.45)))
                p = centre + d * (r * prof * wob)
                ring.append(len(verts)); verts.append((p.x, p.y, z))
            rings.append(ring)
        vs = k.poly(verts, [], "Badland Rust")
        for i in range(n):
            m = k.mi(band_at(h * (i + 0.5) / n))
            for j in range(sides):
                a, b = rings[i][j], rings[i][(j + 1) % sides]
                c, d = rings[i + 1][(j + 1) % sides], rings[i + 1][j]
                k.bm.faces.new([vs[a], vs[b], vs[c], vs[d]]).material_index = m
        top = lean * h
        k.bm.faces.new([vs[q] for q in rings[-1]]).material_index = k.mi("Badland Deep")
        # Caprock: a wide, uneven slab, tipped a little, overhanging the neck.
        k.blob((top.x, top.y, h + 0.15), (r * 2.4, r * 2.1, 1.5), "Badland Cap", subdiv=1, jitter=0.25)
        # Talus of fallen bands at the foot.
        k.blob((0, 0, 0.2), (r * 3.4, r * 3.1, 1.3), "Badland Ochre", subdiv=1, jitter=0.25)
        for _ in range(3):
            a = rng.uniform(0, 2 * math.pi); dd = r * rng.uniform(1.4, 2.2)
            k.blob((math.cos(a) * dd, math.sin(a) * dd, 0.2), (rng.uniform(0.6, 1.3),) * 2 + (0.7,),
                   bands[rng.randrange(len(bands))], subdiv=1, jitter=0.2)
        ob = k.to_object(f"Hoodoo_{chr(65 + idx)}")
        OUT.append(ob)


# ---------------- build everything ----------------
stepped_pyramid("Ruin_GreatTemple", 58, 58, 5, 5.4, seed=101, stair_w=9.0, ruin=0.14, slump_corner=(1, 1))
stepped_pyramid("Ruin_TwinTemple", 66, 52, 4, 5.6, seed=102, stair_w=6.5, twin=True, ruin=0.22, buried=(1, 0.6, 0.45))
stepped_pyramid("Ruin_StepTemple", 34, 34, 4, 4.6, seed=103, stair_w=6.0, ruin=0.3, slump_corner=(-1, 1))
stepped_pyramid("Ruin_RoundTemple", 22, 22, 3, 3.8, seed=104, stair_w=4.5, ruin=0.18, round_shrine=True)
ballcourt("Ruin_Ballcourt", 105)
small_pieces()
hoodoos()

meshes = [o for o in OUT if o.type == "MESH"]
for o in meshes:
    print(f"{o.name}: {tris([o])} tris")
print("total tris", tris(meshes))
if "--no-export" not in sys.argv:
    print("wrote", export(OUT, "Ruins.fbx"))
