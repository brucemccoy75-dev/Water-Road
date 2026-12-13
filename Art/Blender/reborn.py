# The Reborn town for Water Road: seamless welded-iron houses, a longhall, a watch tower, plate
# fences with spiked tops, the great gate, the stairs into the hill, braziers, a cage and a banner.
# Run in Blender 5.x (by hand, through the MCP, or headless with the bpy module); it rebuilds the
# scene and writes Assets/WaterRoad/Art/Reborn.fbx (set WR_ART to export somewhere else).
#
# Look: everyone else builds in wood, reed and hide, a little crooked. The Reborn build in one piece
# of dark iron, too clean and too heavy, as if each house was poured whole: no plank, no bolt, only
# bright weld beads where no weld was needed and slit windows lit ember red from inside.
# Every model stands on its origin; doors and the gate face Blender -Y.
import bpy, math, os, sys, importlib
HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Users\bruce\water-road\Art\Blender"
sys.path.insert(0, HERE)
import artkit
importlib.reload(artkit)
from artkit import Kit, clear_scene, export, tris

clear_scene()
TAU = math.pi * 2
IRON, WELD, RUST, EMBER, PURPLE = "Reborn Iron", "Reborn Weld", "Reborn Rust", "Reborn Ember", "Reborn Purple"


def slab(k, outline, z0, z1, mat, shrink=0.0):
    """Extrude a convex 2D outline (counter-clockwise, x/y) from z0 to z1; the top may shrink inwards."""
    cx = sum(p[0] for p in outline) / len(outline)
    cy = sum(p[1] for p in outline) / len(outline)
    top = [(cx + (x - cx) * (1 - shrink), cy + (y - cy) * (1 - shrink)) for x, y in outline]
    n = len(outline)
    verts = [(x, y, z0) for x, y in outline] + [(x, y, z1) for x, y in top]
    faces = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    faces.append(list(range(n))[::-1])
    faces.append(list(range(n, 2 * n)))
    k.poly(verts, faces, mat)


def chamfer_rect(w, d, c):
    """A rectangle with its corners cut: the 'poured' footprint."""
    x, y = w / 2, d / 2
    return [(-x + c, -y), (x - c, -y), (x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c)]


def weld_ring(k, w, d, c, z, t=0.07):
    """A bright weld bead running round a chamfered footprint at height z."""
    pts = chamfer_rect(w + t, d + t, c)
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        k.box((mx, my, z), (L + 0.04, t, t), WELD, rot=(0, 0, math.atan2(b[1] - a[1], b[0] - a[0])), jitter=0.01)


def slit(k, x, y, z, h, face_rot, depth=0.08):
    """A narrow window lit from inside: ember glass in a weld frame."""
    k.box((x, y, z), (0.16, depth, h), EMBER, rot=(0, 0, face_rot))
    k.box((x, y, z + h / 2 + 0.06), (0.34, depth + 0.04, 0.08), WELD, rot=(0, 0, face_rot))
    k.box((x, y, z - h / 2 - 0.06), (0.34, depth + 0.04, 0.08), WELD, rot=(0, 0, face_rot))


def door(k, y, w=1.3, h=2.3, z=0.35):
    """A heavy plate door, set into the -Y face, with a bar across it."""
    k.box((0, y - 0.06, z + h / 2), (w + 0.3, 0.12, h + 0.2), WELD)
    k.box((0, y - 0.1, z + h / 2), (w, 0.12, h), RUST, jitter=0.01)
    k.box((0, y - 0.18, z + h * 0.55), (w + 0.5, 0.1, 0.16), IRON)


# ------------------------------------------------------------------ Houses
def house(name, seed, w=5.2, d=4.2, h=3.0):
    """A one-piece iron house: a plinth, a slab of wall with chamfered corners, a heavy hipped lid."""
    k = Kit(seed)
    c = 0.55
    slab(k, chamfer_rect(w + 0.5, d + 0.5, c + 0.2), -0.4, 0.3, "Stone")
    slab(k, chamfer_rect(w, d, c), 0.3, 0.3 + h, IRON, shrink=0.04)
    weld_ring(k, w, d, c, 0.32)
    weld_ring(k, w * 0.96, d * 0.96, c * 0.96, 0.3 + h * 0.55)
    # The lid: overhanging, then a low hip, then a flat cap.
    slab(k, chamfer_rect(w + 0.7, d + 0.7, c + 0.3), 0.3 + h, 0.55 + h, IRON)
    slab(k, chamfer_rect(w + 0.5, d + 0.5, c + 0.25), 0.55 + h, 1.35 + h, IRON, shrink=0.45)
    weld_ring(k, w + 0.7, d + 0.7, c + 0.3, 0.55 + h, 0.06)
    door(k, -d / 2)
    for sx in (-1, 1):
        slit(k, sx * w * 0.3, -d / 2 - 0.02, 0.3 + h * 0.62, 0.8, 0)
        slit(k, sx * (w / 2 + 0.02), 0, 0.3 + h * 0.62, 0.8, math.pi / 2)
    # A pipe up through the lid that breathes a little red.
    k.prism((w * 0.25, d * 0.2, 0.9 + h), 0.16, 0.14, 1.1, 8, IRON)
    k.prism((w * 0.25, d * 0.2, 2.0 + h), 0.12, 0.12, 0.08, 8, EMBER)
    return k.to_object(name)


def longhall(name, seed, w=12.0, d=7.0, h=4.2):
    """The longhall: a long iron hull with buttress fins down both sides and a ridge of spikes."""
    k = Kit(seed)
    c = 0.9
    slab(k, chamfer_rect(w + 0.8, d + 0.8, c + 0.3), -0.5, 0.35, "Stone")
    slab(k, chamfer_rect(w, d, c), 0.35, 0.35 + h, IRON, shrink=0.03)
    weld_ring(k, w, d, c, 0.37)
    weld_ring(k, w * 0.97, d * 0.97, c, 0.35 + h * 0.5)
    # A steep gable lid as one piece: two sloped slabs and the ridge.
    top = 0.35 + h
    rise = 2.6
    for s in (-1, 1):
        k.poly([(-w / 2 - 0.4, s * (d / 2 + 0.5), top - 0.2), (w / 2 + 0.4, s * (d / 2 + 0.5), top - 0.2),
                (w / 2 + 0.4, 0, top + rise), (-w / 2 - 0.4, 0, top + rise),
                (-w / 2 - 0.4, s * (d / 2 + 0.5), top), (w / 2 + 0.4, s * (d / 2 + 0.5), top),
                (w / 2 + 0.4, 0, top + rise + 0.22), (-w / 2 - 0.4, 0, top + rise + 0.22)],
               [[0, 1, 2, 3] if s < 0 else [3, 2, 1, 0], [4, 7, 6, 5] if s < 0 else [5, 6, 7, 4],
                [0, 4, 5, 1] if s < 0 else [1, 5, 4, 0]], IRON)
    for sx in (-1, 1):   # gable ends
        x = sx * (w / 2 - 0.02)
        k.poly([(x, -d / 2, top - 0.05), (x, d / 2, top - 0.05), (x, 0, top + rise - 0.1)], [[0, 1, 2] if sx > 0 else [2, 1, 0]], IRON)
    k.box((0, 0, top + rise + 0.25), (w + 0.9, 0.16, 0.16), WELD)
    for i in range(9):
        x = -w / 2 + 0.6 + i * (w - 1.2) / 8
        k.cone((x, 0, top + rise + 0.3), 0.12, 0.7 + (i % 2) * 0.35, 5, IRON)
    # Buttress fins.
    for i in range(5):
        x = -w / 2 + 1.4 + i * (w - 2.8) / 4
        for s in (-1, 1):
            k.poly([(x - 0.12, s * d / 2, 0.35), (x + 0.12, s * d / 2, 0.35), (x + 0.12, s * (d / 2 + 1.1), 0.35), (x - 0.12, s * (d / 2 + 1.1), 0.35),
                    (x - 0.12, s * d / 2, top), (x + 0.12, s * d / 2, top), (x + 0.12, s * (d / 2 + 0.2), top), (x - 0.12, s * (d / 2 + 0.2), top)],
                   [[0, 1, 2, 3][::-1], [4, 5, 6, 7], [0, 4, 7, 3][::s] if s > 0 else [3, 7, 4, 0], [1, 2, 6, 5], [2, 3, 7, 6], [0, 1, 5, 4]], IRON)
            if i < 4:
                slit(k, x + (w - 2.8) / 8, s * (d / 2 + 0.02), 0.35 + h * 0.65, 1.2, 0)
    # Double doors in the -Y side, under a hood.
    door(k, -d / 2, w=2.6, h=3.0)
    k.box((0, -d / 2 - 0.5, 3.75), (3.8, 1.0, 0.18), IRON)
    k.box((0, -d / 2 - 0.98, 3.65), (3.9, 0.08, 0.32), WELD)
    return k.to_object(name)


def tower(name, seed, base=3.4, h=10.0):
    """A watch tower: a tapered iron shaft, a crown platform with a parapet of teeth, an ember lamp."""
    k = Kit(seed)
    slab(k, chamfer_rect(base + 0.8, base + 0.8, 0.5), -0.5, 0.3, "Stone")
    slab(k, chamfer_rect(base, base, 0.45), 0.3, 0.3 + h, IRON, shrink=0.25)
    for z in (1.5, 4.5, 7.5):
        f = 1 - 0.25 * (z / h)
        weld_ring(k, base * f, base * f, 0.45 * f, z)
    top = 0.3 + h
    slab(k, chamfer_rect(base + 1.4, base + 1.4, 0.6), top, top + 0.35, IRON)
    pts = chamfer_rect(base + 1.3, base + 1.3, 0.6)
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        for t in (0.25, 0.75):
            x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            k.box((x, y, top + 0.95), (0.4, 0.4, 1.2), IRON, rot=(0, 0, math.atan2(b[1] - a[1], b[0] - a[0])))
            k.cone((x, y, top + 1.55), 0.18, 0.5, 4, IRON, twist=math.pi / 4)
    k.prism((0, 0, top + 0.35), 0.5, 0.35, 0.9, 8, IRON)
    k.blob((0, 0, top + 1.55), (0.75, 0.75, 0.75), EMBER, subdiv=1, jitter=0.05, flat_bottom=False)
    door(k, -base / 2, w=1.1, h=2.1)
    slit(k, 0, -base * 0.4 - 0.02, 6.0, 1.0, 0)
    return k.to_object(name)


# ------------------------------------------------------------------ Fences and the gate
def wall(name, seed, length=6.0, h=4.6):
    """One fence plate: a single sheet with ribs, a weld line, a row of uneven teeth along the top."""
    k = Kit(seed)
    # Three courses of plate, each a little proud of the one above, joined by bright weld seams.
    k.box((0, 0, h / 6 - 0.3), (length + 0.06, 0.42, h / 3 + 0.6), IRON, jitter=0.01)
    k.box((0, 0, h / 2), (length + 0.04, 0.34, h / 3), IRON, jitter=0.01)
    k.box((0, 0, 5 * h / 6), (length + 0.02, 0.28, h / 3), IRON, jitter=0.01)
    for z, t in ((h / 3, 0.21), (2 * h / 3, 0.17)):
        for sy in (-1, 1):
            k.box((0, sy * t, z), (length + 0.04, 0.06, 0.08), WELD)
    # One broad rib in the middle, and rust crept up from the ground.
    for sy in (-1, 1):
        k.box((0, sy * 0.22, h / 2 - 0.3), (0.5, 0.14, h + 0.4), IRON)
        k.box((k.rng.uniform(-1.5, 1.5), sy * 0.215, 0.35), (2.2 + k.rng.uniform(0, 1.2), 0.02, 0.7), RUST)
    teeth = 9
    for i in range(teeth):
        x = -length / 2 + (i + 0.5) * length / teeth
        tall = 0.55 + k.rng.uniform(0, 0.55)
        k.poly([(x - 0.3, -0.12, h - 0.02), (x + 0.3, -0.12, h - 0.02), (x + 0.3, 0.12, h - 0.02), (x - 0.3, 0.12, h - 0.02),
                (x + k.jit(0.08), 0, h + tall)],
               [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4], [3, 2, 1, 0]], IRON)
    return k.to_object(name)


def post(name, seed, h=5.6):
    """A thick post between fence plates, capped with a spike."""
    k = Kit(seed)
    slab(k, chamfer_rect(1.1, 1.1, 0.25), -0.6, h, IRON)
    weld_ring(k, 1.1, 1.1, 0.25, h * 0.42)
    k.cone((0, 0, h), 0.45, 1.3, 4, IRON, twist=math.pi / 4)
    return k.to_object(name)


def gate_frame(name, seed, gap=8.0, h=9.0):
    """The great gate's frame: two pylons, a lintel of teeth, ember eyes high on each pylon."""
    k = Kit(seed)
    pw = 2.4
    for s in (-1, 1):
        x = s * (gap / 2 + pw / 2)
        slab(k, [(x - pw / 2, -1.4), (x + pw / 2, -1.4), (x + pw / 2, 1.4), (x - pw / 2, 1.4)], -0.6, h, IRON, shrink=0.12)
        for z in (2.2, 5.0):
            k.box((x, -1.36, z), (pw * 0.95, 0.06, 0.08), WELD)
        k.box((x, -1.38, h - 1.7), (0.3, 0.08, 0.3), EMBER)
        k.cone((x, 0, h), 0.9, 2.2, 4, IRON, twist=math.pi / 4)
    # The lintel: a beam across, and teeth hanging down from it like a portcullis that never closes.
    k.box((0, 0, h - 0.9), (gap + 1.0, 1.6, 1.4), IRON)
    k.box((0, -0.82, h - 1.2), (gap + 1.0, 0.06, 0.08), WELD)
    for i in range(11):
        x = -gap / 2 + 0.35 + i * (gap - 0.7) / 10
        L = 0.7 + (0.5 if i % 2 else 0) + k.rng.uniform(0, 0.3)
        k.poly([(x - 0.22, -0.5, h - 1.6), (x + 0.22, -0.5, h - 1.6), (x + 0.22, 0.5, h - 1.6), (x - 0.22, 0.5, h - 1.6), (x, 0, h - 1.6 - L)],
               [[1, 0, 4], [2, 1, 4], [3, 2, 4], [0, 3, 4], [0, 1, 2, 3]], IRON)
    # A sigil over the gap: an eye, ember.
    k.prism((0, -0.85, h - 0.9), 0.55, 0.55, 0.06, 10, WELD, rot=(math.pi / 2, 0, 0), ry=0.55)
    k.prism((0, -0.9, h - 0.9), 0.2, 0.2, 0.06, 8, EMBER, rot=(math.pi / 2, 0, 0))
    return k.to_object(name)


def gate_leaf(name, seed, w=4.0, h=7.0):
    """One leaf of the gate, hinged at its origin, swinging out along +X: a single plate, ribbed and banded."""
    k = Kit(seed)
    k.box((w / 2, 0, h / 2), (w, 0.35, h), IRON, jitter=0.015)
    for z in (1.2, h / 2, h - 1.2):
        k.box((w / 2, -0.22, z), (w - 0.1, 0.1, 0.4), IRON)
        k.box((w / 2, -0.28, z), (w - 0.1, 0.04, 0.06), WELD)
    for x in (0.25, w - 0.25):
        k.box((x, -0.22, h / 2), (0.3, 0.1, h - 0.2), IRON)
    teeth = 6
    for i in range(teeth):
        x = (i + 0.5) * w / teeth
        k.cone((x, 0, h), 0.2, 0.6 + (i % 2) * 0.4, 4, IRON, twist=math.pi / 4)
    k.box((w - 0.6, -0.3, 3.2), (0.18, 0.18, 0.9), RUST)   # a ring pull nobody has pulled
    return k.to_object(name)


# ------------------------------------------------------------------ The stairs into the hill
def stairs(name, seed, width=2.6, steps=14, rise=0.28, run=0.55):
    """Plain stone stairs going down into a cut in the hill along +Y, walled each side with rough stone,
    ending at a low iron lintel over the dark. Nothing says what is down there. Origin = top step."""
    k = Kit(seed)
    depth = steps * rise
    for i in range(steps):
        y = i * run
        z = -i * rise
        k.box((0, y + run / 2, z - 0.25), (width, run + 0.02, 0.5), "Stone", jitter=0.03)
    end = steps * run
    # The landing at the bottom and the doorway.
    k.box((0, end + 0.9, -depth - 0.25), (width, 1.8, 0.5), "Stone", jitter=0.02)
    # Retaining walls: broad stone banks either side, their tops at ground level, thick enough (3.3 m)
    # to hide where the terrain is cut away beneath them; rougher blocks along the inner edge.
    wall_w = 3.3
    for s in (-1, 1):
        for i in range(0, steps + 4):
            y = i * run
            zb = -min(i, steps) * rise - 0.6
            hgt = 0.4 - zb
            k.box((s * (width / 2 + wall_w / 2), y + run / 2, zb + hgt / 2), (wall_w, run + 0.06, hgt), "Rock", jitter=0.03)
            k.box((s * (width / 2 + 0.35), y + run / 2, 0.48), (0.7, run - 0.04, 0.2), "Stone", jitter=0.05)
    # The doorway: a low lintel of the same iron, set into a wall of stone. You stoop to get in.
    zf = -depth
    k.box((0, end + 2.4, zf + 3.0), (width + 2 * 3.3, 1.8, 6.0), "Rock", jitter=0.05)   # face of the hill
    k.box((0, end + 1.5, zf + 1.05), (width - 0.6, 0.2, 2.1), "Charcoal")                 # the dark
    for s in (-1, 1):
        k.box((s * (width / 2 - 0.15), end + 1.45, zf + 1.1), (0.3, 0.4, 2.2), IRON)
    k.box((0, end + 1.45, zf + 2.3), (width + 0.2, 0.45, 0.35), IRON)
    k.box((0, end + 1.2, zf + 2.3), (width + 0.2, 0.06, 0.07), WELD)
    k.box((0, end + 1.22, zf + 2.3), (0.22, 0.05, 0.22), EMBER)
    return k.to_object(name)


# ------------------------------------------------------------------ Props
def brazier(name, seed):
    k = Kit(seed)
    for i in range(3):
        a = i * TAU / 3
        k.prism((math.cos(a) * 0.45, math.sin(a) * 0.45, 0), 0.06, 0.05, 1.25, 5, IRON, rot=(math.sin(a) * 0.3, -math.cos(a) * 0.3, 0))
    k.prism((0, 0, 1.0), 0.25, 0.6, 0.4, 10, IRON)
    k.blob((0, 0, 1.4), (0.75, 0.75, 0.35), EMBER, subdiv=1, jitter=0.12, flat_bottom=True)
    return k.to_object(name)


def cage(name, seed):
    """A tall iron cage on a post: big enough for a person. Empty, mostly."""
    k = Kit(seed)
    k.prism((0, 0, 0), 0.16, 0.13, 4.2, 6, IRON)
    k.box((0.75, 0, 4.1), (1.7, 0.18, 0.18), IRON)
    k.prism((1.45, 0, 1.4), 0.55, 0.55, 0.08, 8, IRON)
    k.prism((1.45, 0, 3.3), 0.55, 0.3, 0.08, 8, IRON)
    for i in range(8):
        a = i * TAU / 8
        k.box((1.45 + math.cos(a) * 0.52, math.sin(a) * 0.52, 2.37), (0.05, 0.05, 1.9), IRON)
    k.box((1.45, 0, 3.75), (0.04, 0.04, 0.8), RUST)
    return k.to_object(name)


def banner(name, seed, h=5.5):
    k = Kit(seed)
    k.prism((0, 0, 0), 0.09, 0.07, h, 6, IRON)
    k.box((0.55, 0, h - 0.15), (1.3, 0.08, 0.08), IRON)
    cloth = [(0, h - 0.2), (1.2, h - 0.2), (1.2, h - 2.6), (0.6, h - 2.1), (0, h - 2.6)]
    vs = [(x, -0.02, z) for x, z in cloth] + [(x, 0.03, z) for x, z in cloth]
    k.poly(vs, [[0, 1, 2, 3, 4], [9, 8, 7, 6, 5]] + [[i, 5 + i, 5 + (i + 1) % 5, (i + 1) % 5] for i in range(5)], PURPLE)
    k.prism((0.6, -0.01, h - 1.0), 0.22, 0.22, 0.02, 8, EMBER, rot=(math.pi / 2, 0, 0))
    return k.to_object(name)


def plate_slab(name, seed):
    """A floor plate for the square, warm underfoot."""
    k = Kit(seed)
    slab(k, chamfer_rect(3.2, 3.2, 0.5), -0.1, 0.08, IRON)
    weld_ring(k, 3.2, 3.2, 0.5, 0.06, 0.05)
    return k.to_object(name)


houses = [house("Reborn_House_A", 31), house("Reborn_House_B", 32, w=6.0, d=4.6, h=3.4), house("Reborn_House_C", 33, w=4.4, d=4.0, h=2.8)]
big = [longhall("Reborn_Hall", 41), tower("Reborn_Tower", 42)]
fence = [wall("Reborn_Wall", 51), post("Reborn_Post", 52)]
gate = [gate_frame("Reborn_GateFrame", 61), gate_leaf("Reborn_GateLeaf", 62),
        gate_frame("Reborn_BackGate", 63, gap=4.0, h=6.5), gate_leaf("Reborn_BackLeaf", 64, w=2.0, h=4.8)]
below = [stairs("Reborn_Stairs", 71)]
props = [brazier("Reborn_Brazier", 81), cage("Reborn_Cage", 82), banner("Reborn_Banner", 83), plate_slab("Reborn_Plate", 84)]
everything = houses + big + fence + gate + below + props
result = {"fbx": export(everything, "Reborn.fbx"), "tris": tris(everything), "objects": [o.name for o in everything]}
print(result)
