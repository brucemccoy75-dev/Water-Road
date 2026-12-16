# Water Road weapons: a slim sword, a flanged mace and a gnarled staff, low-poly and flat shaded.
# Each stands along +Z (Unity +Y) with the middle of its grip at the origin, so it drops straight
# onto the blade mount. Run: blender -b -P Art/Blender/weapons.py  -> Assets/WaterRoad/Art/Weapons.fbx
# (WorldBuilder.BuildWeaponPrefabs makes Resources/Weapons/{Sword,Mace,Staff} from it).
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import artkit
from artkit import Kit

artkit.PALETTE.update({
    "Weapon Steel":   ("#8E918D", 0.42, 0),   # worn, matte steel: not chrome
    "Weapon Edge":    ("#B4B6AE", 0.38, 0),   # the honed bevel, a touch lighter
    "Weapon Iron":    ("#4F4C48", 0.6, 0),    # blackened iron fittings
    "Weapon Bronze":  ("#7A5E3A", 0.5, 0),    # guard and pommel accent
    "Weapon Leather": ("#5A3D29", 0.9, 0),
    "Weapon Cord":    ("#A88F58", 0.95, 0),   # dry-grass twine
    "Weapon Wood":    ("#6E4E33", 0.85, 0),
    "Weapon Ash":     ("#8C7457", 0.85, 0),   # paler haft wood
    "Staff Stone":    ("#7FD6CF", 0.3, 0.9),
    "Weapon Fuller":  ("#737670", 0.45, 0),  # river stone with a faint inner light
})


def frames(points):
    """Parallel-transport frames along a polyline: (tangent, normal, binormal) per point."""
    pts = [Vector(p) for p in points]
    tans = []
    for i in range(len(pts)):
        a = pts[max(i - 1, 0)]; b = pts[min(i + 1, len(pts) - 1)]
        tans.append((b - a).normalized())
    n = tans[0].orthogonal().normalized()
    out = []
    for i, t in enumerate(tans):
        if i:
            n = (n - t * n.dot(t)).normalized()
        out.append((t, n, t.cross(n)))
    return pts, out


def tube(k, points, radii, sides, mat, jitter=0.0, twist=0.0, cap0=True, cap1=True, tip=None):
    """A tube through points with a radius per point; tip=True closes the end in a point."""
    pts, fr = frames(points)
    verts = []
    for p, (t, n, b), r in zip(pts, fr, radii):
        for s in range(sides):
            a = twist + s * 2 * math.pi / sides
            rr = r * (1 + k.jit(jitter))
            verts.append(tuple(p + (n * math.cos(a) + b * math.sin(a)) * rr))
    faces = []
    L = len(pts)
    for i in range(L - 1):
        for s in range(sides):
            a = i * sides + s; bb = i * sides + (s + 1) % sides
            faces.append([a, bb, bb + sides, a + sides])
    if cap0:
        faces.append(list(range(sides))[::-1])
    if tip is not None:
        verts.append(tuple(Vector(tip)))
        top = len(verts) - 1
        for s in range(sides):
            faces.append([(L - 1) * sides + s, (L - 1) * sides + (s + 1) % sides, top])
    elif cap1:
        faces.append([(L - 1) * sides + s for s in range(sides)])
    return k.poly(verts, faces, mat)


def ring(k, z, r, h, mat, sides=8):
    k.prism((0, 0, z - h / 2), r, r, h, sides, mat, twist=math.pi / sides)


# ---------------------------------------------------------------- sword
def sword():
    k = Kit(seed=3)
    # Blade: lenticular section (two edges, two flats), slim and long, ~76 cm.
    z0, z1 = 0.105, 0.865
    stations = [(0.0, 0.0215), (0.06, 0.0215), (0.45, 0.019), (0.78, 0.0165), (0.93, 0.0105)]
    t = 0.0042
    loops = []
    for f, w in stations:
        z = z0 + (z1 - z0) * f
        loops.append([(w, 0, z), (w * 0.42, t, z), (-w * 0.42, t, z), (-w, 0, z), (-w * 0.42, -t, z), (w * 0.42, -t, z)])
    verts = [v for l in loops for v in l] + [(0, 0, z1)]
    faces = []
    for i in range(len(loops) - 1):
        for s in range(6):
            a = i * 6 + s; b = i * 6 + (s + 1) % 6
            faces.append([a, b, b + 6, a + 6])
    tipi = len(verts) - 1
    last = (len(loops) - 1) * 6
    for s in range(6):
        faces.append([last + s, last + (s + 1) % 6, tipi])
    faces.append(list(range(6))[::-1])
    k.poly(verts, faces, "Weapon Steel")
    # Fuller: a slightly darker groove strip down the first half, both faces.
    for sgn in (1, -1):
        zz = (z0 + 0.03, z0 + 0.38)
        k.poly([(0.0045, sgn * (t + 0.0003), zz[0]), (-0.0045, sgn * (t + 0.0003), zz[0]),
                (-0.003, sgn * (t + 0.0003), zz[1]), (0.003, sgn * (t + 0.0003), zz[1])],
               [[0, 1, 2, 3] if sgn > 0 else [3, 2, 1, 0]], "Weapon Fuller")
    # Guard: a slim bar whose ends sweep a little toward the blade.
    pts = [(x, 0, 0.092 + 0.016 * (abs(x) / 0.105) ** 2) for x in [-0.105, -0.07, -0.035, 0, 0.035, 0.07, 0.105]]
    tube(k, pts, [0.0075, 0.0095, 0.011, 0.012, 0.011, 0.0095, 0.0075], 6, "Weapon Bronze", twist=math.pi / 6)
    k.box((0, 0, 0.096), (0.04, 0.03, 0.026), "Weapon Bronze")
    # Grip: wrapped leather with cord bands, flared a touch at each end.
    k.prism((0, 0, -0.082), 0.0165, 0.0145, 0.164, 8, "Weapon Leather", twist=math.pi / 8)
    for z in (-0.06, -0.02, 0.02, 0.06):
        ring(k, z, 0.0168, 0.007, "Weapon Cord")
    # Pommel: a faceted wheel.
    k.prism((0, 0, -0.094), 0.011, 0.013, 0.01, 8, "Weapon Bronze")
    k.prism((0, -0.012, -0.112), 0.019, 0.019, 0.024, 8, "Weapon Bronze", rot=(math.pi / 2, 0, 0), twist=math.pi / 8)
    k.prism((0, -0.0135, -0.112), 0.009, 0.009, 0.027, 8, "Weapon Iron", rot=(math.pi / 2, 0, 0), twist=math.pi / 8)
    return k.to_object("Weapon_Sword")


# ---------------------------------------------------------------- mace
def mace():
    k = Kit(seed=5)
    # Ash haft with an iron butt cap; leather grip with cord bands.
    k.prism((0, 0, -0.19), 0.0155, 0.0145, 0.62, 8, "Weapon Ash", twist=math.pi / 8)
    k.prism((0, 0, -0.205), 0.021, 0.019, 0.03, 8, "Weapon Iron", twist=math.pi / 8)
    k.prism((0, 0, -0.165), 0.0185, 0.0175, 0.23, 8, "Weapon Leather", twist=math.pi / 8)
    for z in (-0.15, 0.055):
        ring(k, z, 0.0195, 0.01, "Weapon Cord")
    # Langets: iron straps nailed down the haft under the head.
    for a in range(4):
        ang = a * math.pi / 2
        c = Vector((math.cos(ang) * 0.0158, math.sin(ang) * 0.0158, 0.37))
        k.box(tuple(c), (0.003, 0.009, 0.09), "Weapon Iron", rot=(0, 0, ang))
    # Head: an iron core with seven flanged blades and a short crown spike.
    ring(k, 0.418, 0.024, 0.022, "Weapon Iron")
    k.prism((0, 0, 0.428), 0.026, 0.026, 0.16, 7, "Weapon Iron")
    prof = [(0.022, 0.432), (0.04, 0.445), (0.062, 0.5), (0.066, 0.545), (0.04, 0.578), (0.022, 0.588)]
    th = 0.0065
    for i in range(7):
        ang = i * 2 * math.pi / 7 + math.pi / 7
        R = Matrix.Rotation(ang, 3, "Z")
        side = []
        for sgn in (1, -1):
            for r, z in prof:
                # Thicker at the root, thin at the striking edge.
                tt = th * (1.0 - 0.55 * (r - 0.022) / 0.044)
                side.append(tuple(R @ Vector((r, sgn * tt, z))))
        n = len(prof)
        faces = [list(range(n))[::-1], list(range(n, 2 * n))]
        for j in range(n - 1):
            faces.append([j, j + 1, n + j + 1, n + j])
        faces.append([n - 1, 0, n, 2 * n - 1])
        k.poly(side, faces, "Weapon Steel")
    k.prism((0, 0, 0.588), 0.028, 0.018, 0.018, 7, "Weapon Iron")
    k.cone((0, 0, 0.606), 0.017, 0.05, 7, "Weapon Steel")
    return k.to_object("Weapon_Mace")


# ---------------------------------------------------------------- staff
def staff():
    k = Kit(seed=11)
    rng = random.Random(7)
    # A gnarled shaft: a slow wander with knots, thicker near the head.
    n = 22
    zb, zt = -0.66, 0.98
    pts, radii = [], []
    ox = oy = 0.0
    for i in range(n):
        f = i / (n - 1)
        z = zb + (zt - zb) * f
        ox = 0.010 * math.sin(f * 5.3 + 0.6) + 0.004 * math.sin(f * 13.1)
        oy = 0.008 * math.sin(f * 4.1 + 2.0)
        pts.append((ox, oy, z))
        r = 0.0175 + 0.004 * f + (0.004 if i in (5, 12, 17) else 0.0) + 0.006 * max(0.0, f - 0.85) / 0.15
        radii.append(r)
    tube(k, pts, radii, 7, "Weapon Wood", jitter=0.12)
    top = Vector(pts[-1])
    # Iron ferrule at the foot.
    k.prism((pts[0][0], pts[0][1], zb - 0.025), 0.016, 0.0185, 0.05, 7, "Weapon Iron")
    # Three roots rise from the head and curl in around a river stone.
    stone_c = top + Vector((0, 0, 0.115))
    for j in range(3):
        a = j * 2 * math.pi / 3 + 0.4
        d = Vector((math.cos(a), math.sin(a), 0))
        path, rr = [], []
        for s in range(8):
            f = s / 7
            out = 0.012 + 0.05 * math.sin(f * math.pi * 0.95)
            path.append(tuple(top + d * out + Vector((0, 0, -0.01 + 0.2 * f)) + d.cross(Vector((0, 0, 1))) * 0.012 * f))
            rr.append(0.016 * (1 - f) + 0.004)
        tube(k, path, rr, 5, "Weapon Wood", jitter=0.08, tip=tuple(Vector(path[-1]) + Vector((0, 0, 0.012)) - d * 0.008))
    k.blob(tuple(stone_c), (0.07, 0.065, 0.085), "Staff Stone", subdiv=2, jitter=0.03, flat_bottom=False)
    # Wraps: a leather grip and a cord binding under the head.
    def along(za, zb2, m=4):
        out = []
        for q in range(m):
            z = za + (zb2 - za) * q / (m - 1)
            f = (z - zb) / (zt - zb) * (n - 1)
            i0 = min(int(f), n - 2); u = f - i0
            out.append(tuple(Vector(pts[i0]).lerp(Vector(pts[i0 + 1]), u)))
        return out
    gp = along(-0.12, 0.14, 5)
    tube(k, [(x, y, z) for x, y, z in gp], [0.0225] * len(gp), 8, "Weapon Leather")
    hp = along(0.86, 0.95, 3)
    tube(k, hp, [0.0285] * len(hp), 8, "Weapon Cord")
    # A cord hanging from the binding with two carved beads and a feather.
    anchor = Vector(hp[0]) + Vector((0.026, 0, 0))
    strand = [tuple(anchor + Vector((0.006 * s, 0.002 * s, -0.035 * s))) for s in range(5)]
    tube(k, strand, [0.0022] * 5, 4, "Weapon Cord")
    for s, mat in ((2, "Weapon Bronze"), (3, "Weapon Iron")):
        k.blob(strand[s], (0.012, 0.012, 0.014), mat, subdiv=1, jitter=0.02, flat_bottom=False)
    end = Vector(strand[-1])
    fv = [end, end + Vector((0.012, 0.0, -0.05)), end + Vector((0.004, 0.0, -0.1)), end + Vector((-0.008, 0.0, -0.045))]
    k.poly([tuple(v + Vector((0, 0.0012, 0))) for v in fv] + [tuple(v - Vector((0, 0.0012, 0))) for v in fv],
           [[0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]], "Weapon Leather")
    return k.to_object("Weapon_Staff")


def build():
    artkit.clear_scene()
    return [sword(), mace(), staff()]


if __name__ == "__main__":
    obs = build()
    for o in obs:
        print(o.name, artkit.tris([o]), "tris", tuple(round(d, 3) for d in o.dimensions))
    print("exported", artkit.export(obs, "Weapons.fbx"))
