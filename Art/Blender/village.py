# Huts, the dock, rocks and two curios for Water Road. Run in Blender 5.x (by hand or through the MCP);
# it rebuilds the scene and writes four FBX files to Assets/WaterRoad/Art.
# Human and natural things are slightly irregular (jittered); only architect things are clean.
# Every model stands on its origin; doors and the dock's water end face Blender -Y.
import bpy, math, sys, importlib
sys.path.insert(0, r"C:\Users\bruce\water-road\Art\Blender")
import artkit
importlib.reload(artkit)
from artkit import Kit, clear_scene, export, tris

clear_scene()
TAU = math.pi * 2

# ------------------------------------------------------------------ Huts
def round_hut(name, seed, r=2.9):
    """A wattle-and-daub roundhouse: a stone footing, a woven wall with a door gap, a deep conical thatch."""
    k = Kit(seed)
    sides = 10
    k.prism((0, 0, -0.2), r + 0.25, r + 0.15, 0.45, sides, "Stone", jitter=0.08)
    # The wall in segments, leaving the door segment (facing -Y) open with two posts.
    door = 3 * math.pi / 2
    for i in range(sides):
        a0, a1 = i * TAU / sides, (i + 1) * TAU / sides
        mid = (a0 + a1) / 2
        if abs(math.atan2(math.sin(mid - door), math.cos(mid - door))) < 0.3:
            continue
        p0 = (math.cos(a0) * r, math.sin(a0) * r)
        p1 = (math.cos(a1) * r, math.sin(a1) * r)
        cx, cy = (p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2
        length = math.hypot(p1[0] - p0[0], p1[1] - p0[1]) + 0.08
        k.box((cx, cy, 1.15), (length, 0.28, 2.3), "Driftwood" if i % 3 == 0 else "Bark",
              rot=(0, 0, mid + math.pi / 2), jitter=0.05)
    for s in (-1, 1):
        a = door + s * 0.33
        k.prism((math.cos(a) * r, math.sin(a) * r, 0), 0.14, 0.12, 2.6, 6, "Bark", jitter=0.02)
    k.box((0, -r, 2.35), (1.6, 0.3, 0.22), "Bark", jitter=0.03)            # lintel
    k.box((0, 0, 0.02), (2 * r - 0.4, 2 * r - 0.4, 0.04), "Charcoal")     # the dark inside the door
    # Thatch: a cone with a ragged overhang ring, a smoke hole collar on top.
    k.prism((0, 0, 2.15), r + 0.9, r - 0.2, 0.5, 14, "Thatch", jitter=0.12)
    k.cone((0, 0, 2.6), r - 0.2, 2.6, 14, "Thatch", jitter=0.1)
    k.prism((0, 0, 4.9), 0.42, 0.3, 0.45, 7, "Bark", jitter=0.03)
    # A hide hung across most of the doorway.
    k.box((0.25, -r - 0.02, 1.2), (1.0, 0.05, 2.1), "Tent Hide", rot=(0, 0.05, 0), jitter=0.04)
    return k.to_object(name)

def longhouse(name, seed, w=6.6, d=4.6):
    """A log longhouse: stacked logs, corner posts, a steep gable of thatch, a door on the long side (-Y)."""
    k = Kit(seed)
    k.box((0, 0, 0.12), (w + 0.4, d + 0.4, 0.3), "Stone", jitter=0.06)
    logs = 7
    for row in range(logs):
        z = 0.38 + row * 0.3
        k.prism((-w / 2 - 0.15, d / 2, z), 0.16, 0.16, w + 0.3, 6, "Bark", rot=(0, math.pi / 2, 0), jitter=0.02, twist=row)
        k.prism((-w / 2 + 0.05, -d / 2, z), 0.16, 0.16, w / 2 - 0.65, 6, "Bark", rot=(0, math.pi / 2, 0), jitter=0.02)
        k.prism((0.6, -d / 2, z), 0.16, 0.16, w / 2 - 0.45, 6, "Bark", rot=(0, math.pi / 2, 0), jitter=0.02)
        for sx in (-1, 1):
            k.prism((sx * w / 2, -d / 2 - 0.15, z), 0.16, 0.16, d + 0.3, 6, "Driftwood" if row % 2 else "Bark",
                    rot=(-math.pi / 2, 0, 0), jitter=0.02)
    wall_top = 0.38 + logs * 0.3
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.prism((sx * w / 2, sy * d / 2, 0), 0.2, 0.18, wall_top + 0.2, 6, "Driftwood", jitter=0.02)
        # Gable ends: a triangle of planks.
        k.poly([(sx * w / 2, -d / 2, wall_top), (sx * w / 2, d / 2, wall_top), (sx * w / 2, 0, wall_top + 2.1)],
               [[0, 1, 2] if sx > 0 else [2, 1, 0]], "Bark")
    k.box((0.0, -d / 2, wall_top - 0.15), (1.5, 0.36, 0.25), "Bark")       # lintel over the door gap
    k.box((0, 0, 0.3), (w - 0.3, d - 0.3, 0.04), "Charcoal")
    # Roof: two thatch slabs meeting at the ridge, overhanging.
    pitch = math.atan2(2.1, d / 2)
    slope = math.hypot(2.1, d / 2) + 0.9
    for sy in (-1, 1):
        k.box((0, sy * (d / 4 + 0.22), wall_top + 1.05 - 0.15), (w + 1.2, slope, 0.32), "Thatch",
              rot=(sy * -pitch, 0, 0), jitter=0.08)
    k.prism((-w / 2 - 0.7, 0, wall_top + 2.15), 0.17, 0.15, w + 1.4, 6, "Bark", rot=(0, math.pi / 2, 0))   # ridge pole
    # A drying rack by the door with a hide on it.
    k.prism((-w / 2 + 0.6, -d / 2 - 1.3, 0), 0.06, 0.05, 1.7, 5, "Bark")
    k.prism((-w / 2 + 2.2, -d / 2 - 1.3, 0), 0.06, 0.05, 1.7, 5, "Bark")
    k.prism((-w / 2 + 0.5, -d / 2 - 1.3, 1.62), 0.05, 0.05, 1.8, 5, "Bark", rot=(0, math.pi / 2, 0))
    k.box((-w / 2 + 1.4, -d / 2 - 1.3, 1.15), (1.1, 0.04, 0.95), "Tent Hide", jitter=0.06)
    return k.to_object(name)

def workshop(name, seed, w=5.4, d=4.2):
    """An open-fronted workshop: four posts, a lean-to thatch roof, a half wall, a workbench and a log seat."""
    k = Kit(seed)
    k.box((0, 0, 0.06), (w + 0.2, d + 0.2, 0.16), "Stone", jitter=0.05)
    hb, hf = 3.0, 2.3                                     # roof height at the back, at the open front (-Y)
    for sx in (-1, 1):
        k.prism((sx * w / 2, d / 2, 0), 0.18, 0.16, hb, 6, "Bark", jitter=0.03)
        k.prism((sx * w / 2, -d / 2, 0), 0.18, 0.16, hf, 6, "Bark", jitter=0.03)
        # Side half walls of wattle.
        k.box((sx * w / 2, d / 4, 0.65), (0.22, d / 2, 1.3), "Driftwood", jitter=0.05)
    k.box((0, d / 2, 0.9), (w, 0.24, 1.8), "Bark", jitter=0.05)                  # back wall
    tilt = math.atan2(hb - hf, d)
    k.box((0, 0, (hb + hf) / 2 + 0.2), (w + 1.0, math.hypot(d, hb - hf) + 1.2, 0.3), "Thatch",
          rot=(tilt, 0, 0), jitter=0.08)
    # Workbench with a stone, a hammer, cord.
    k.box((-0.6, d / 2 - 0.7, 0.85), (2.4, 0.8, 0.12), "Driftwood", jitter=0.02)
    for sx in (-1.6, 0.4):
        for sy in (d / 2 - 1.0, d / 2 - 0.4):
            k.box((sx, sy, 0.42), (0.12, 0.12, 0.85), "Bark")
    k.blob((-1.2, d / 2 - 0.7, 1.0), (0.45, 0.35, 0.22), "Stone", jitter=0.05)
    k.box((0.0, d / 2 - 0.6, 0.95), (0.6, 0.06, 0.06), "Bark", rot=(0, 0, 0.4))
    k.box((0.3, d / 2 - 0.6, 0.97), (0.14, 0.12, 0.12), "Stone", rot=(0, 0, 0.4))
    k.prism((0.9, d / 2 - 0.75, 0.91), 0.16, 0.16, 0.08, 8, "Rope")
    k.prism((1.2, -0.4, 0), 0.32, 0.3, 0.5, 7, "Bark", jitter=0.03)              # a stump seat
    # Firewood stack against the side.
    for row in range(3):
        for i in range(4 - row):
            k.prism((w / 2 + 0.45, -d / 2 + 0.6 + i * 0.3 + row * 0.15, 0.14 + row * 0.26), 0.13, 0.13, 1.1, 6, "Bark",
                    rot=(0, math.pi / 2, math.pi / 2), jitter=0.02)
    return k.to_object(name)

huts = [round_hut("Hut_Round", 11), longhouse("Hut_Long", 12), workshop("Hut_Workshop", 13)]

# ------------------------------------------------------------------ Dock
def dock(name, seed, length=14.0, width=2.6, post=4.2):
    """Planks on two rows of posts, running from the origin (the bank) out along -Y over the water."""
    k = Kit(seed)
    n = int(length / 0.42)
    for i in range(n):
        y = -0.21 - i * 0.42
        k.box((k.jit(0.05), y, -0.07), (width + k.jit(0.12), 0.38, 0.12), "Driftwood" if i % 4 else "Bark",
              rot=(0, k.jit(0.02), k.jit(0.025)))
    for side in (-1, 1):
        k.box((side * (width / 2 - 0.15), -length / 2, -0.2), (0.16, length, 0.16), "Bark")     # stringers
        for j in range(int(length / 2.8) + 1):
            y = -0.4 - j * 2.8
            k.prism((side * (width / 2 - 0.05), y, -post), 0.13, 0.12, post + (0.55 if j > 0 else 0.0), 6, "Bark", jitter=0.03)
    # The end: a T with two tall mooring posts, rope coiled on one.
    end = -length
    k.box((0, end + 0.1, -0.07), (width + 2.6, 1.3, 0.12), "Driftwood", jitter=0.03)
    for side in (-1, 1):
        k.prism((side * (width / 2 + 1.05), end + 0.1, -post), 0.16, 0.14, post + 1.0, 6, "Bark", jitter=0.03)
        k.prism((side * (width / 2 + 1.05), end + 0.1, 0.35), 0.2, 0.2, 0.18, 8, "Rope")
    # A fish basket and a coil of line on the deck.
    k.prism((0.7, end + 2.4, 0), 0.32, 0.4, 0.5, 9, "Thatch", jitter=0.03)
    k.prism((-0.8, end + 3.6, 0), 0.3, 0.3, 0.1, 10, "Rope")
    return k.to_object(name)

docks = [dock("Dock", 21)]

def canoe(name, seed, length=5.2, beam=0.75):
    """A dugout: a log hollowed out, slightly uneven, with a paddle across it. Long axis along Y."""
    k = Kit(seed)
    sections = 9
    ring = 8
    outer, inner = [], []
    for s in range(sections):
        t = s / (sections - 1)
        y = (t - 0.5) * length
        taper = math.sin(math.pi * (0.06 + 0.88 * t)) ** 0.6
        hw = beam / 2 * taper
        depth = 0.42 * (0.55 + 0.45 * taper)
        for i in range(ring):                      # a U from one gunwale under to the other
            a = math.pi + i * math.pi / (ring - 1)
            outer.append((math.cos(a) * hw + k.jit(0.01), y, 0.45 + math.sin(a) * depth))
            inner.append((math.cos(a) * hw * 0.78, y, 0.45 + math.sin(a) * depth * 0.72))
    verts = outer + inner
    O = len(outer)
    faces = []
    for s in range(sections - 1):
        for i in range(ring - 1):
            a, b = s * ring + i, s * ring + i + 1
            c, d = (s + 1) * ring + i + 1, (s + 1) * ring + i
            faces.append([a, d, c, b])                      # outside
            faces.append([O + a, O + b, O + c, O + d])      # inside
        for i in (0, ring - 1):                              # gunwale tops
            a, d = s * ring + i, (s + 1) * ring + i
            faces.append([a, O + a, O + d, d] if i == 0 else [a, d, O + d, O + a])
    for s, flip in ((0, False), (sections - 1, True)):       # end caps
        f = [s * ring + i for i in range(ring)] + [O + s * ring + i for i in range(ring)][::-1]
        faces.append(f[::-1] if flip else f)
    k.poly(verts, faces, "Bark")
    k.box((0.0, 0.3, 0.42), (0.95, 0.09, 0.05), "Driftwood", rot=(0, 0, 0.9))       # paddle shaft
    k.box((0.36, -0.1, 0.42), (0.18, 0.42, 0.03), "Driftwood", rot=(0, 0, 0.9))     # blade
    return k.to_object(name)

canoes = [canoe("Canoe", 31)]

# ------------------------------------------------------------------ Rocks
def rock(name, seed, size, moss=False, cluster=False):
    k = Kit(seed)
    k.blob((0, 0, size[2] * 0.3), size, "Rock", subdiv=2, jitter=0.07, top_mat="Leaves" if moss else None)
    if cluster:
        k.blob((size[0] * 0.55, size[1] * 0.25, size[2] * 0.12), (size[0] * 0.45, size[1] * 0.5, size[2] * 0.45), "Rock", jitter=0.2)
        k.blob((-size[0] * 0.4, -size[1] * 0.45, size[2] * 0.05), (size[0] * 0.3, size[1] * 0.35, size[2] * 0.28), "Rock", jitter=0.2)
    return k.to_object(name)

rocks = [rock("Rock_0", 41, (1.7, 1.3, 1.1)),
         rock("Rock_1", 42, (2.6, 1.9, 1.6), moss=True, cluster=True),
         rock("Rock_2", 43, (3.6, 2.5, 2.1), moss=True)]

# ------------------------------------------------------------------ Curios (the surprises)
def phone_cairn(name, seed):
    """Moderns stacked river stones by the Waking Stone and left their dead phones on it, like an offering.
    Someone brought a plastic lawn chair. Nobody knows where from."""
    k = Kit(seed)
    z = 0.0
    for i, (rx, ry, rz) in enumerate([(1.3, 1.1, 0.45), (1.05, 0.9, 0.4), (0.85, 0.75, 0.36), (0.66, 0.6, 0.3), (0.5, 0.44, 0.26), (0.34, 0.3, 0.22)]):
        k.blob((k.jit(0.06), k.jit(0.06), z + rz * 0.35), (rx, ry, rz), "Rock", jitter=0.1)
        z += rz * 0.7
    # Phones: thin slabs leaned against the base and one standing on top.
    for i in range(7):
        a = i * TAU / 7 + 0.3
        r = 0.7
        k.box((math.cos(a) * r, math.sin(a) * r, 0.2), (0.075, 0.008 + 0.006, 0.155), "Phone",
              rot=(0.35, 0, a + math.pi / 2))
        k.box((math.cos(a) * (r - 0.005), math.sin(a) * (r - 0.005), 0.205), (0.068, 0.004, 0.14), "Basalt",
              rot=(0.35, 0, a + math.pi / 2))
    k.box((0, 0, z + 0.08), (0.075, 0.012, 0.155), "Phone", rot=(0, 0, 0.3))
    # The lawn chair, facing the river (-Y), a step back from the cairn.
    cx, cy = 1.6, 0.6
    seat = 0.42
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box((cx + sx * 0.25, cy + sy * 0.24, seat / 2), (0.04, 0.04, seat), "Plastic")
        k.box((cx + sx * 0.27, cy - 0.02, seat + 0.2), (0.05, 0.5, 0.04), "Plastic")            # armrests
    k.box((cx, cy, seat), (0.56, 0.52, 0.04), "Plastic")
    k.box((cx, cy + 0.28, seat + 0.32), (0.56, 0.04, 0.62), "Plastic", rot=(-0.18, 0, 0))
    for i in range(4):                                                                           # slats in the back
        k.box((cx - 0.21 + i * 0.14, cy + 0.255, seat + 0.32), (0.06, 0.05, 0.55), "Phone", rot=(-0.18, 0, 0))
    return k.to_object(name)

def fallen_halo(name, seed):
    """A piece of something huge: five twelfths of an architect ring, radius 7 m, half sunk into the ground at a slant.
    Perfectly clean (architect work), its inner edge still faintly lit."""
    k = Kit(seed)
    R, thick, depth = 7.0, 1.1, 1.7
    segs = 14
    arc = TAU * 5 / 12
    for i in range(segs):
        a0, a1 = -arc / 2 + i * arc / segs, -arc / 2 + (i + 1) * arc / segs
        mid = (a0 + a1) / 2
        chord = 2 * R * math.sin((a1 - a0) / 2) + 0.02
        k.box((0, math.cos(mid) * R, math.sin(mid) * R), (depth, thick, chord), "Basalt", rot=(mid, 0, 0))
        k.box((0, math.cos(mid) * (R - thick / 2 - 0.015), math.sin(mid) * (R - thick / 2 - 0.015)),
              (depth * 0.3, 0.03, chord), "SignalCyan", rot=(mid, 0, 0))
        if i % 2 == 0:   # panel seams across the outer face
            k.box((0, math.cos(a0) * (R + thick / 2 + 0.01), math.sin(a0) * (R + thick / 2 + 0.01)), (depth + 0.02, 0.02, 0.05), "SignalCyan", rot=(a0, 0, 0))
    ob = k.to_object(name)
    # Stand it up: the ring plane vertical, the bottom of the arc buried, leaning a little.
    ob.data.transform(__import__("mathutils").Matrix.Rotation(math.pi / 2, 4, "X"))   # the arc now an arch, its middle highest
    ob.data.transform(__import__("mathutils").Matrix.Translation((0, 0, -R * 0.4)))
    ob.data.transform(__import__("mathutils").Matrix.Rotation(0.22, 4, "Y"))
    ob.data.update()
    return ob

curios = [phone_cairn("Phone_Cairn", 51), fallen_halo("Fallen_Halo", 52)]

out = {
    "huts": export(huts, "Huts.fbx"),
    "dock": export(docks + canoes, "Dock.fbx"),
    "rocks": export(rocks, "Rocks.fbx"),
    "curios": export(curios, "Curios.fbx"),
}
result = {"files": out, "tris": {o.name: tris([o]) for o in huts + docks + canoes + rocks + curios}}
