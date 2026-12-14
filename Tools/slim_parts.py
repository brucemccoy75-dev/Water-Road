"""Triangle reduction for the Quaternius modular-human parts (test, branch modular-humans).

Run with Blender in the background:
    blender --background --factory-startup --python Tools/slim_parts.py -- <Slim dir> [--only key,key]

Reads <Slim>/src/*.json (dumped by ModularHumansBuilder.ExportSources, Unity mesh space, Unity's
per-corner vertex splits) and writes <Slim>/out/L1..L3/*.json in the same format:
  L1 "mid" (~8k a character), L2 "game" (~4.5k), L3 "far" (~1.8k).
Each part has a triangle budget per level (BUDGET below, by slot); faces and hands get more than
cloth and are also shielded inside the decimation by a vertex group (weight on head/neck/hand/finger
bones), so a sleeve loses triangles before the fingers do. Collapse decimation on the welded mesh keeps
UV seams (they are edges whose corners disagree, which the collapser treats as boundaries), symmetric
across the rig's left-right axis. Bone weights travel as vertex groups and are cut back to the four
largest per vertex on the way out; bone order is the source's, so the bind poses stay valid.
"""
import bpy, bmesh, json, os, sys, math, glob, time
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
WORK = argv[0]
ONLY = None
if "--only" in argv:
    ONLY = set(argv[argv.index("--only") + 1].split(","))

# Triangles per level (mid, game, far) by slot.
BUDGET = {
    "Head":      (1500, 850, 360),
    "Hands":     (1100, 600, 220),
    "Eyes":      (240, 120, 48),
    "Brows":     (220, 110, 40),
    "Hair":      (900, 450, 170),
    "Beard":     (420, 220, 90),
    "Hood":      (750, 420, 160),
    "Torso":     (1250, 720, 280),
    "Belt":      (420, 230, 80),
    "Arms":      (900, 520, 200),   # carries hands on most outfits
    "Bracers":   (520, 280, 100),
    "Shoulders": (420, 230, 90),
    "Legs":      (780, 450, 170),
    "Kneepads":  (260, 140, 50),
    "Feet":      (720, 400, 260),
}

# Parts that come apart at their slot's far budget: the ranger boots are 7k triangles of straps and
# buckles, and at 260 the shell tore into shards; at 400 (the game level's count) they hold.
OVERRIDE = {"M_Ranger_Feet": (720, 400, 400), "F_Ranger_Feet": (720, 400, 400)}

PROTECT = ("Head", "neck_", "hand_", "index_", "middle_", "ring_", "pinky_", "thumb_")


def slot_of(key):
    if key.startswith("Hair_Beard"):
        return "Beard"
    if key.startswith("Hair_"):
        return "Hair"
    return key.split("_")[-1]


def build(d):
    v = d["v"]; uv = d["uv"]; tris = d["tris"]; sub = d["sub"]
    nv = len(v) // 3
    # Weld Unity's split vertices back together by position.
    weld, pos = {}, []
    remap = [0] * nv
    for i in range(nv):
        k = (round(v[i * 3], 5), round(v[i * 3 + 1], 5), round(v[i * 3 + 2], 5))
        if k not in weld:
            weld[k] = len(pos)
            pos.append((v[i * 3], v[i * 3 + 1], v[i * 3 + 2]))
        remap[i] = weld[k]
    faces, corners, mats = [], [], []
    seen = set()
    doubled = [0]
    ntri = len(tris) // 3
    bounds = list(sub) + [ntri]
    for s in range(len(sub)):
        for t in range(bounds[s], bounds[s + 1]):
            a, b, c = tris[t * 3], tris[t * 3 + 1], tris[t * 3 + 2]
            f = (remap[a], remap[b], remap[c])
            if len(set(f)) < 3:
                continue
            key = tuple(sorted(f))
            if key in seen:
                doubled[0] += 1
                continue
            seen.add(key)
            faces.append(f)
            corners.append((a, b, c))
            mats.append(s)
    me = bpy.data.meshes.new(d["name"])
    me.from_pydata(pos, [], faces)
    me.update()
    uvl = me.uv_layers.new(name="UV")
    for fi, poly in enumerate(me.polygons):
        for j, li in enumerate(poly.loop_indices):
            o = corners[fi][j]
            uvl.data[li].uv = (uv[o * 2], uv[o * 2 + 1])
    for p in me.polygons:
        p.use_smooth = True
    for i in range(len(sub)):
        me.materials.append(bpy.data.materials.get("sub%d" % i) or bpy.data.materials.new("sub%d" % i))
    me.polygons.foreach_set("material_index", mats)
    ob = bpy.data.objects.new(d["name"], me)
    # Two-sided pieces (the same triangle twice, wound both ways) cannot be held as such in Blender:
    # decimate one side and write the back faces out again.
    ob["two_sided"] = doubled[0] > 0.3 * len(faces)
    bpy.context.scene.collection.objects.link(ob)
    # Bone weights as vertex groups (by bone name; a name repeated in the list shares one group).
    groups = {}
    for name in d["bones"]:
        if name not in groups:
            groups[name] = ob.vertex_groups.new(name=name or "_none")
    bi, bw = d["bi"], d["bw"]
    done = set()
    for i in range(nv):
        w = remap[i]
        if w in done:
            continue
        done.add(w)
        for k in range(4):
            wt = bw[i * 4 + k]
            if wt > 0:
                groups[d["bones"][bi[i * 4 + k]]].add([w], wt, "ADD")
    # Shield faces and hands. In collapse mode a vertex group says how freely each vertex may go
    # (a vertex outside the group is held almost fixed), so every vertex is in it: 1 for cloth, down to
    # 0.2 for one wholly on a head or hand bone.
    prot = ob.vertex_groups.new(name="_protect")
    done.clear()
    for i in range(nv):
        w = remap[i]
        if w in done:
            continue
        done.add(w)
        s = sum(bw[i * 4 + k] for k in range(4) if d["bones"][bi[i * 4 + k]].startswith(PROTECT))
        prot.add([w], 1.0 - 0.8 * min(1.0, s), "REPLACE")
    return ob


def symmetry_axis(ob):
    """The axis the part is mirrored across: the one whose mirror image lands back on the mesh."""
    from mathutils.kdtree import KDTree
    vs = [v.co for v in ob.data.vertices]
    kd = KDTree(len(vs))
    for i, c in enumerate(vs):
        kd.insert(c, i)
    kd.balance()
    best, err = "X", 1e9
    step = max(1, len(vs) // 400)
    for ax in range(3):
        e = 0.0
        for c in vs[::step]:
            m = c.copy(); m[ax] = -m[ax]
            e += kd.find(m)[2]
        if e < err:
            best, err = "XYZ"[ax], e
    return best, err / max(1, len(vs[::step]))


def drop_small_islands(ob, size):
    """Delete loose pieces whose bounding box is under `size` metres across (buckles, studs, rivets):
    at the far level the decimator otherwise spends the budget on them and tears the shell they sit on."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    seen, kill = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, island = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop(); island.append(x)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index); stack.append(o)
        lo = Vector((min(p.co.x for p in island), min(p.co.y for p in island), min(p.co.z for p in island)))
        hi = Vector((max(p.co.x for p in island), max(p.co.y for p in island), max(p.co.z for p in island)))
        if (hi - lo).length < size:
            kill += island
    total = len(bm.faces)
    if kill:
        bmesh.ops.delete(bm, geom=kill, context="VERTS")
    left = len(bm.faces)
    if left > total * 0.5:
        bm.to_mesh(ob.data)
    bm.free()
    return total - left if left > total * 0.5 else 0


def decimate(ob, ratio, axis, protect, far=False):
    dup = ob.copy(); dup.data = ob.data.copy()
    bpy.context.scene.collection.objects.link(dup)
    if far:
        n = drop_small_islands(dup, 0.05)
        if n:
            ratio = ratio * len(ob.data.polygons) / max(1, len(ob.data.polygons) - n)
    m = dup.modifiers.new("dec", "DECIMATE")
    m.decimate_type = "COLLAPSE"
    m.ratio = max(0.005, min(1.0, ratio))
    m.use_collapse_triangulate = True
    if axis:
        m.use_symmetry = True
        m.symmetry_axis = axis
    if protect:
        m.vertex_group = "_protect"
        m.vertex_group_factor = 3.0
    return dup


def dump(ob, d, path, two_sided):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = ev.to_mesh()
    me.calc_loop_triangles()
    uvl = me.uv_layers.active.data
    cn = me.corner_normals
    gnames = {g.index: g.name for g in ob.vertex_groups}
    bone_index = {}
    for i, n in enumerate(d["bones"]):
        bone_index.setdefault(n or "_none", i)
    out_v, out_n, out_uv, out_bi, out_bw = [], [], [], [], []
    per_sub = {}
    keymap = {}
    vweights = []
    for v in me.vertices:
        ws = sorted(((g.weight, gnames[g.group]) for g in v.groups if gnames[g.group] in bone_index and g.weight > 1e-4), reverse=True)[:4]
        tot = sum(w for w, _ in ws) or 1.0
        ws = [(w / tot, bone_index[n]) for w, n in ws]
        while len(ws) < 4:
            ws.append((0.0, 0))
        vweights.append(ws)
    for lt in me.loop_triangles:
        tri = []
        for li in lt.loops:
            vi = me.loops[li].vertex_index
            u = uvl[li].uv
            n = cn[li].vector
            k = (vi, round(u[0], 5), round(u[1], 5), round(n[0], 3), round(n[1], 3), round(n[2], 3))
            if k not in keymap:
                keymap[k] = len(out_v) // 3
                co = me.vertices[vi].co
                out_v += [co.x, co.y, co.z]
                out_n += [n[0], n[1], n[2]]
                out_uv += [u[0], u[1]]
                for w, b in vweights[vi]:
                    out_bi.append(b); out_bw.append(w)
            tri.append(keymap[k])
        per_sub.setdefault(lt.material_index, []).extend(tri)
        if two_sided:
            back = []
            for j in (0, 2, 1):
                t = tri[j]
                bk = ("back", t)
                if bk not in keymap:
                    keymap[bk] = len(out_v) // 3
                    out_v += out_v[t * 3:t * 3 + 3]
                    out_n += [-x for x in out_n[t * 3:t * 3 + 3]]
                    out_uv += out_uv[t * 2:t * 2 + 2]
                    out_bi += out_bi[t * 4:t * 4 + 4]
                    out_bw += out_bw[t * 4:t * 4 + 4]
                back.append(keymap[bk])
            per_sub[lt.material_index].extend(back)
    tris, sub = [], []
    for s in range(len(d["sub"])):
        sub.append(len(tris) // 3)
        tris += per_sub.get(s, [])
    ev.to_mesh_clear()
    o = {"name": d["name"], "bones": d["bones"], "v": out_v, "n": out_n, "uv": out_uv, "bi": out_bi, "bw": out_bw, "tris": tris, "sub": sub}
    with open(path, "w") as f:
        json.dump(o, f, separators=(",", ":"))
    return len(tris) // 3, len(out_v) // 3


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    report = {}
    for p in sorted(glob.glob(os.path.join(WORK, "src", "*.json"))):
        key = os.path.splitext(os.path.basename(p))[0]
        if ONLY and key not in ONLY:
            continue
        with open(p) as f:
            d = json.load(f)
        t0 = time.time()
        ob = build(d)
        # Drop vertices no triangle uses (the head and hands are cuts of the whole body's vertex list).
        bm = bmesh.new(); bm.from_mesh(ob.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.to_mesh(ob.data); bm.free()
        src_tris = len(ob.data.polygons)
        axis, err = symmetry_axis(ob)
        sym = axis if err < 0.002 else None
        slot = slot_of(key)
        budget = OVERRIDE.get(key) or BUDGET.get(slot, (1000, 500, 200))
        protect = slot not in ("Head", "Hands", "Eyes", "Brows", "Hair", "Beard")
        row = {"two_sided": bool(ob.get("two_sided")), "src": src_tris, "axis": axis, "sym_err": round(err, 5), "levels": []}
        for l in range(3):
            # A two-sided piece is written twice: half the budget per side.
            ratio = budget[l] / (2 if ob.get("two_sided") else 1) / src_tris
            dup = decimate(ob, ratio, sym, protect, far=(l == 2 and slot not in ("Eyes", "Brows"))) if ratio < 1 else ob
            os.makedirs(os.path.join(WORK, "out", "L%d" % (l + 1)), exist_ok=True)
            nt, nv = dump(dup, d, two_sided=bool(ob.get("two_sided")), path=os.path.join(WORK, "out", "L%d" % (l + 1), key + ".json"))
            row["levels"].append((nt, nv))
            if dup is not ob:
                bpy.data.objects.remove(dup)
        bpy.data.objects.remove(ob)
        row["sec"] = round(time.time() - t0, 1)
        report[key] = row
        print("SLIM", key, json.dumps(row), flush=True)
    with open(os.path.join(WORK, "out", "report.json"), "w") as f:
        json.dump(report, f, indent=1)


main()
