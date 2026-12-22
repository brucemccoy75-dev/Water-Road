"""Storyboard stills for Water Road cutscenes, rendered with the game's own models (Blender's Python, CPU only).

A scene's stage.py builds its set and one function per shot with the helpers here; render.py runs it.
Stage space: metres, x east, y north, z up. An actor faces -Y at heading 0; heading() turns it to look at a point.
Nothing here is shipped: these are drawings for approval, and the Timeline scene is built only after that.
"""
import bpy, bmesh, math, os, random      # bpy first: it provides bmesh
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
ART = os.path.join(ROOT, 'Assets', 'WaterRoad', 'Art')
Q, NATURE = os.path.join(ART, 'Quaternius'), os.path.join(ART, 'Nature')

PAL = dict(Basalt=0x2B2D33, SignalCyan=0x5FE3E0, Cyan=0x5EF2FF, EyeRed=0xE0402A, Paper=0xF2EBD8, Earth=0x6B5138,
           Moss=0x4F6B3A, Sand=0xA08A62, Water=0x2E5F63)


def lin(h, a=1.0):
    f = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (f(((h >> 16) & 255) / 255), f(((h >> 8) & 255) / 255), f((h & 255) / 255), a)


# ---------------------------------------------------------------- scene, light, haze

class Mood:
    """Sky, sun and haze for a scene. sun_from = the compass point the light comes from, in degrees (0 = north)."""
    def __init__(self, sky=0xB9C3C4, horizon=0xE8C9A0, sun=0xFFD2A0, sun_from=90, sun_height=14, sun_power=4.5,
                 fill=0.75, haze=0xC9C0B0, haze_density=0.009):
        self.__dict__.update({k: v for k, v in locals().items() if k != 'self'})


def begin(mood, width=1280, height=544, samples=48, seed=7):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    random.seed(seed)
    _haze.clear(); _parts.clear(); _mats.clear()
    _mood[0] = mood
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    c = sc.cycles
    c.device, c.samples, c.use_denoising = 'CPU', samples, True
    c.max_bounces, c.diffuse_bounces, c.glossy_bounces, c.transparent_max_bounces = 4, 2, 2, 40
    c.sample_clamp_indirect, c.use_adaptive_sampling, c.adaptive_threshold = 4, True, 0.04
    r = sc.render
    r.resolution_x, r.resolution_y, r.use_persistent_data = width, height, False
    r.image_settings.file_format, r.image_settings.quality = 'JPEG', 90
    sc.view_settings.view_transform = 'AgX'
    sc.view_settings.look = 'AgX - Medium High Contrast'
    # Sky: horizon colour low, sky colour high.
    w = bpy.data.worlds.new('Sky'); sc.world = w; w.use_nodes = True
    nt = w.node_tree; bg = nt.nodes['Background']
    geo, sep = nt.nodes.new('ShaderNodeNewGeometry'), nt.nodes.new('ShaderNodeSeparateXYZ')
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    neg = nt.nodes.new('ShaderNodeMath'); neg.operation = 'MULTIPLY'; neg.inputs[1].default_value = -1
    nt.links.new(geo.outputs['Incoming'], sep.inputs[0]); nt.links.new(sep.outputs['Z'], neg.inputs[0])
    nt.links.new(neg.outputs[0], ramp.inputs[0]); nt.links.new(ramp.outputs[0], bg.inputs['Color'])
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, lin(mood.horizon)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.4, lin(mood.sky)
    bg.inputs['Strength'].default_value = mood.fill
    a, e = math.radians(mood.sun_from), math.radians(mood.sun_height)
    d = Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))
    s = bpy.data.lights.new('Sun', 'SUN'); s.energy, s.angle, s.color = mood.sun_power, 0.03, lin(mood.sun)[:3]
    o = bpy.data.objects.new('Sun', s); sc.collection.objects.link(o)
    o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    return sc


_mood, _haze, _parts, _mats = [None], set(), {}, {}


def hazed(m):
    """Fade a material into the haze with camera distance (what the game's fog does)."""
    if m is None or m.name in _haze: return m
    _haze.add(m.name)
    if not m.use_nodes: m.use_nodes = True
    nt = m.node_tree
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None)
    if out is None or not out.inputs[0].links: return m
    src = out.inputs[0].links[0].from_socket
    cam, mul, ex = nt.nodes.new('ShaderNodeCameraData'), nt.nodes.new('ShaderNodeMath'), nt.nodes.new('ShaderNodeMath')
    mul.operation, mul.inputs[1].default_value = 'MULTIPLY', -_mood[0].haze_density
    ex.operation = 'EXPONENT'
    sub = nt.nodes.new('ShaderNodeMath'); sub.operation, sub.inputs[0].default_value = 'SUBTRACT', 1
    ray, fac = nt.nodes.new('ShaderNodeLightPath'), nt.nodes.new('ShaderNodeMath'); fac.operation = 'MULTIPLY'
    em, mix = nt.nodes.new('ShaderNodeEmission'), nt.nodes.new('ShaderNodeMixShader')
    em.inputs[0].default_value, em.inputs[1].default_value = lin(_mood[0].haze), _mood[0].fill
    L = nt.links.new
    L(cam.outputs['View Distance'], mul.inputs[0]); L(mul.outputs[0], ex.inputs[0]); L(ex.outputs[0], sub.inputs[1])
    L(sub.outputs[0], fac.inputs[0]); L(ray.outputs['Is Camera Ray'], fac.inputs[1]); L(fac.outputs[0], mix.inputs[0])
    # Haze under the cut-out, so leaf cards stay cut out.
    if src.node.type == 'MIX_SHADER' and src.node.get('cutout'):
        cut = src.node
        inner = cut.inputs[2].links[0].from_socket
        L(inner, mix.inputs[1]); L(em.outputs[0], mix.inputs[2]); L(mix.outputs[0], cut.inputs[2])
    else:
        L(src, mix.inputs[1]); L(em.outputs[0], mix.inputs[2]); L(mix.outputs[0], out.inputs[0])
    return m


def mat(name, col, rough=0.9, glow=0.0, tex=None, cut=False, tint=None):
    """A flat or textured material. tex = image path, cut = cut out by its alpha, glow = emission strength."""
    if name in _mats: return _mats[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value, b.inputs['Specular IOR Level'].default_value = rough, 0.2
    c = lin(col) if isinstance(col, int) else col
    b.inputs['Base Color'].default_value = c
    if glow:
        b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = c, glow
    if tex:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(tex, check_existing=True)
        mul = nt.nodes.new('ShaderNodeMix'); mul.data_type, mul.blend_type = 'RGBA', 'MULTIPLY'
        mul.inputs[0].default_value = 1.0
        mul.inputs[7].default_value = tint or (1, 1, 1, 1)
        nt.links.new(t.outputs['Color'], mul.inputs[6]); nt.links.new(mul.outputs[2], b.inputs['Base Color'])
        if cut:
            tr, mx = nt.nodes.new('ShaderNodeBsdfTransparent'), nt.nodes.new('ShaderNodeMixShader')
            mx['cutout'] = 1
            gt = nt.nodes.new('ShaderNodeMath'); gt.operation, gt.inputs[1].default_value = 'GREATER_THAN', 0.4
            nt.links.new(t.outputs['Alpha'], gt.inputs[0]); nt.links.new(gt.outputs[0], mx.inputs[0])
            nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(b.outputs[0], mx.inputs[2])
            nt.links.new(mx.outputs[0], nt.nodes['Material Output'].inputs[0])
    _mats[name] = m
    return m if glow else hazed(m)


# ---------------------------------------------------------------- models

def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def link(mesh, name='part', matrix=None):
    o = bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(o)
    if matrix is not None: o.matrix_world = matrix
    return o


def model(file, part=None, recolour=None):
    """A static model's meshes, baked to stage axes and cached: [(mesh, name)]. file is relative to Assets/WaterRoad/Art."""
    key = file
    if key not in _parts:
        got = []
        for o in load(os.path.join(ART, file)):
            if o.type == 'MESH':
                me = o.data.copy(); me.transform(o.matrix_world); got.append((me, o.name))
        for o in list(bpy.context.scene.objects):
            if o.name in {n for _, n in got}: bpy.data.objects.remove(o)
        for me, _ in got:
            for i, m in enumerate(me.materials):
                if m: me.materials[i] = game_mat(m, recolour or {})
        _parts[key] = got
    return [p for p in _parts[key] if part is None or p[1] == part]


LEAF_TINT = (0.30, 0.40, 0.17, 1)


def game_mat(m, recolour):
    n = m.name.split('.')[0]
    if n in recolour: return mat(n + '*', recolour[n])
    T = os.path.join(NATURE, 'Textures')
    if n.startswith('Leaves') or n in ('Leaf_Pine', 'Grass', 'Flowers'):
        f = os.path.join(T, n + '.png')
        tint = {'Leaf_Pine': (0.16, 0.26, 0.14, 1), 'Leaves': (0.55, 0.7, 0.4, 1), 'Grass': (0.7, 0.8, 0.45, 1)}.get(n, LEAF_TINT)
        return mat(n + '*', 0xFFFFFF, tex=f, cut=True, tint=tint) if os.path.exists(f) else mat(n + '*', PAL['Moss'])
    if n.startswith('Bark'):
        f = os.path.join(T, n + '.png')
        return mat(n + '*', 0xFFFFFF, tex=f, tint=(0.62, 0.52, 0.44, 1)) if os.path.exists(f) else mat(n + '*', PAL['Earth'])
    if n.startswith(('Rock', 'PathRock')):
        f = os.path.join(T, 'Rocks_Diffuse.png')
        return mat('Rocks*', 0xFFFFFF, tex=f, tint=(0.55, 0.53, 0.5, 1))
    if n in ('Signal', 'SignalCyan'): return mat('Signal*', PAL['SignalCyan'], glow=5)
    if n == 'Basalt': return mat('Basalt*', PAL['Basalt'], rough=0.45)
    b = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
    return mat(n + '*', tuple(b.inputs['Base Color'].default_value) if b else 0x8C8A82, rough=0.8)


def put(file, x, y, z=0.0, turn=0.0, size=1.0, part=None, height=None):
    """Place a model. height = scale it to stand this tall in metres (the nature pack comes in mixed sizes)."""
    out = []
    for me, name in model(file, part):
        s = size
        if height: s = height / max(1e-3, max(v.co.z for v in me.vertices) - min(v.co.z for v in me.vertices))
        out.append(link(me, name, Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, 'Z') @ Matrix.Scale(s, 4)))
    return out


def heading(frm, to):
    """The turn that makes an actor at frm look at to."""
    return math.degrees(math.atan2(to[0] - frm[0], -(to[1] - frm[1])))


# ---------------------------------------------------------------- people

# Bones point at these directions, in the actor's own space: (to its left, forward, up).
POSES = {
    'stand': dict(upperarm_l=(.28, .02, -1), lowerarm_l=(.16, .22, -1), upperarm_r=(-.28, .02, -1), lowerarm_r=(-.16, .22, -1),
                  thigh_l=(.08, 0, -1), calf_l=(.04, -.02, -1), thigh_r=(-.08, 0, -1), calf_r=(-.04, -.02, -1)),
    'run': dict(lean=16, upperarm_l=(.25, .75, -.75), lowerarm_l=(-.1, .8, .55), upperarm_r=(-.3, -.8, -.55), lowerarm_r=(-.15, .3, -.95),
                thigh_l=(.05, -.45, -.9), calf_l=(.02, -.95, -.35), thigh_r=(-.05, .85, -.6), calf_r=(-.02, .0, -1)),
    'crouch': dict(lean=24, look=-20, upperarm_l=(.35, .55, -.8), lowerarm_l=(-.3, .85, -.1), upperarm_r=(-.35, .5, -.8), lowerarm_r=(.2, .9, -.35),
                   thigh_l=(.3, .95, -.12), calf_l=(.05, -.35, -.95), thigh_r=(-.22, .35, -.92), calf_r=(-.05, -.98, -.12)),
    'kneel': dict(lean=14, look=8, upperarm_l=(.25, .45, -.85), lowerarm_l=(-.2, .9, .05), upperarm_r=(-.25, .45, -.85), lowerarm_r=(.2, .9, .05),
                  thigh_l=(.12, .2, -1), calf_l=(.05, -1, -.08), thigh_r=(-.12, .2, -1), calf_r=(-.05, -1, -.08)),
    'fours': dict(lean=68, look=-35, upperarm_l=(.2, .15, -1), lowerarm_l=(.05, .1, -1), upperarm_r=(-.2, .25, -1), lowerarm_r=(-.02, .2, -1),
                  thigh_l=(.15, .15, -1), calf_l=(.05, -1, -.05), thigh_r=(-.15, .3, -1), calf_r=(-.05, -1, -.05)),
    'dead': dict(lie=1, upperarm_l=(1, .1, .35), lowerarm_l=(.6, .1, .8), upperarm_r=(-.8, .05, -.6), lowerarm_r=(-.9, .1, -.3),
                 thigh_l=(.35, .1, -.9), calf_l=(-.3, -.1, -.95), thigh_r=(-.1, 0, -1), calf_r=(-.15, 0, -1)),
}

HAIR = {'long': 'Hair_Long', 'buns': 'Hair_Buns', 'buzzed': 'Hair_Buzzed', 'cropped': 'Hair_BuzzedFemale', 'parted': 'Hair_SimpleParted', None: None}


class Person:
    """A modular human as the game dresses them: outfit pieces on the body's skeleton, posed by aiming bones."""
    def __init__(self, x, y, z=0.0, turn=0.0, pose='stand', female=False, outfit='Peasant', pieces=('Arms', 'Body', 'Feet', 'Legs'),
                 hair='parted', hair_col=0x3A2A1E, skin='Light', cloth=0xFFFFFF, wet=False, sink=0.0, **over):
        sex = 'Female' if female else 'Male'
        body = load(os.path.join(Q, 'Bodies', 'Superhero_%s_FullBody.fbx' % sex))
        self.arm = next(o for o in body if o.type == 'ARMATURE')
        T = os.path.join(Q, 'Textures')
        skin_m = mat('skin%s%s%d' % (sex, skin, wet), 0xFFFFFF, rough=0.35 if wet else 0.8, tex=os.path.join(T, 'T_Superhero_%s_%s.png' % (sex, skin)))
        hair_m = mat('hair%X' % hair_col, hair_col, rough=0.4 if wet else 0.8)
        eye_m = mat('eye', 0xFFFFFF, rough=0.3, tex=os.path.join(T, 'T_Eye_Brown.png'))
        self.meshes = []
        for o in body:
            if o.type != 'MESH': continue
            base = not any(k in o.name for k in ('Eye', 'Brow'))
            for i in range(len(o.data.materials)):
                o.data.materials[i] = skin_m if base else (eye_m if i == 0 else hair_m)
            if base: self._keep_head(o, () if female else ('lowerarm',))      # the men's sleeves stop at the elbow
            self.meshes.append(o)
        kit = [(outfit, p) for p in pieces]
        for fit in {f for f, _ in kit} | {p[0] for p in over.get('extra', [])}:
            want = ['%s_%s_%s' % (sex, fit, p) for f, p in kit + list(over.get('extra', [])) if f == fit]
            m = mat('%s%X%d' % (fit, cloth, wet), 0xFFFFFF, rough=0.35 if wet else 0.85, tex=os.path.join(T, 'T_%s_1.png' % fit), tint=lin(cloth))
            self._wear(os.path.join(Q, 'Outfits', '%s_%s.fbx' % (sex, fit)), want, m)
        if HAIR[hair]: self._wear(os.path.join(Q, 'Hair', HAIR[hair] + '.fbx'), None, hair_m)
        p = dict(POSES[pose]); p.update(over.get('bones', {}))
        self._pose(p)
        self._place(x, y, z, turn, p.get('lie'), sink)

    def _keep_head(self, o, forearms):
        """The base body under clothes: keep only the head, neck and hands (and bare forearms), so skin never pokes through."""
        keep = {g.index for g in o.vertex_groups if g.name in ('Head', 'neck_01') or any(k in g.name for k in ('hand', 'index', 'middle', 'ring', 'pinky', 'thumb') + forearms)}
        bm = bmesh.new(); bm.from_mesh(o.data); dl = bm.verts.layers.deform.active
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if sum(w for g, w in v[dl].items() if g in keep) < 0.35], context='VERTS')
        bm.to_mesh(o.data); bm.free()

    def _wear(self, path, want, m):
        for o in load(path):
            if o.type == 'MESH' and (want is None or any(o.name.split('.')[0] == w for w in want)):
                o.parent = self.arm
                for md in o.modifiers:
                    if md.type == 'ARMATURE': md.object = self.arm
                for i in range(len(o.data.materials)): o.data.materials[i] = m
                self.meshes.append(o)
            elif o.type == 'MESH': bpy.data.objects.remove(o)
        for o in [o for o in bpy.context.scene.objects if o.type == 'ARMATURE' and o != self.arm and not o.get('person')]:
            bpy.data.objects.remove(o)
        self.arm['person'] = 1

    def _turn(self, bone, rot):
        pb = self.arm.pose.bones[bone]; h = pb.head.copy()
        pb.matrix = Matrix.Translation(h) @ rot.to_4x4() @ Matrix.Translation(-h) @ pb.matrix
        bpy.context.view_layer.update()

    def aim(self, bone, d):
        """Point a bone along d = (to its left, forward, up). The rig's own axes are read off its rest pose."""
        pb = self.arm.pose.bones[bone]
        child = {'upperarm': 'lowerarm', 'lowerarm': 'hand', 'thigh': 'calf', 'calf': 'foot'}.get(bone[:-2])
        tip = self.arm.pose.bones[child + bone[-2:]].head if child else pb.tail
        v = self.to_rig @ Vector(d)
        self._turn(bone, (tip - pb.head).rotation_difference(v).to_matrix())

    def reach(self, side, point):
        """Stretch an arm ('l' or 'r') toward a point on the stage."""
        inv = self.arm.matrix_world.inverted()
        for bone in ('upperarm_', 'lowerarm_'):
            b = self.arm.pose.bones[bone + side]
            self.aim(bone + side, self.to_rig.transposed() @ (inv @ Vector(point) - b.head))

    def _pose(self, p):
        bpy.context.view_layer.update()
        self.arm['person'] = 1
        b = self.arm.pose.bones
        up = (b['Head'].head - b['pelvis'].head).normalized()
        left = b['upperarm_l'].head - b['upperarm_r'].head
        left = (left - up * left.dot(up)).normalized()
        fwd = left.cross(up) * 1.0
        if fwd.dot(b['ball_l'].head - b['foot_l'].head) < 0: fwd = -fwd
        self.to_rig = Matrix((left, fwd, up)).transposed()
        lean, look, twist = p.get('lean', 0), p.get('look', 0), p.get('twist', 0)
        for s in ('spine_01', 'spine_02', 'spine_03'):
            if lean: self._turn(s, Matrix.Rotation(math.radians(lean / 3), 3, left))
        if twist: self._turn('spine_02', Matrix.Rotation(math.radians(twist), 3, up))
        for s in ('neck_01', 'Head'):
            if look: self._turn(s, Matrix.Rotation(math.radians(look / 2), 3, left))
            if p.get('turn_head'): self._turn(s, Matrix.Rotation(math.radians(p['turn_head'] / 2), 3, up))
        for n in ('thigh_l', 'thigh_r', 'calf_l', 'calf_r', 'upperarm_l', 'upperarm_r', 'lowerarm_l', 'lowerarm_r'):
            if n in p: self.aim(n, p[n])

    def _place(self, x, y, z, turn, lie, sink):
        base = self.arm.matrix_world.copy(); base.translation = (0, 0, 0)
        r = Matrix.Rotation(math.radians(turn + 180), 4, 'Z')
        if lie: r = r @ Matrix.Rotation(math.radians(-90 if lie > 0 else 90), 4, 'X')
        self.arm.matrix_world = r @ base
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get(); lo = 1e9
        for o in self.meshes:
            e = o.evaluated_get(dg); lo = min(lo, min((e.matrix_world @ v.co).z for v in e.data.vertices))
        self.arm.matrix_world = Matrix.Translation((x, y, z - lo - sink)) @ self.arm.matrix_world
        bpy.context.view_layer.update()

    def at(self, bone, tip=False):
        """Where a bone is on the stage."""
        b = self.arm.pose.bones[bone]
        return self.arm.matrix_world @ (b.tail if tip else b.head)


def _solid(kind, m, matrix, r1=0.5, r2=0.5, depth=1.0, name='solid'):
    if kind == 'sphere': bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=0.5)
    elif kind == 'cube': bpy.ops.mesh.primitive_cube_add(size=1)
    else: bpy.ops.mesh.primitive_cone_add(vertices=18, radius1=r1, radius2=r2, depth=depth)
    o = bpy.context.object; o.name = name
    o.data.materials.append(m); o.matrix_world = matrix
    if kind != 'cube':
        for p in o.data.polygons: p.use_smooth = True
    return o


def tube(a, b, r1, r2, m):
    """A tapered tube from a to b."""
    a, b = Vector(a), Vector(b); d = b - a
    return _solid('cone', m, Matrix.Translation((a + b) / 2) @ d.to_track_quat('Z', 'Y').to_matrix().to_4x4(), r1, r2, d.length)


def ball(c, size, m):
    s = (size,) * 3 if isinstance(size, (int, float)) else size
    return _solid('sphere', m, Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))


def robed(x, y, z=0.0, turn=0.0, colour=0x6E3C94, size=1.0, kneel=False, lean=0.0, hands=None, look=None, eyes=6.0):
    """A Reborn, built to NpcVisual's Robed shape: robe to the ground, wide sleeves, a deep hood with two red eyes.
    hands = [(left, forward, up), ...] for left and right, in its own space; look = head turn in degrees. Returns hand positions."""
    M = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, 'Z') @ Matrix.Scale(size, 4)
    drop = 0.5 if kneel else 0.0
    f = lambda l, fw, u: M @ Vector((l, -fw, u))
    dark = tuple(0.4 * a + 0.6 * b for a, b in zip(lin(colour), lin(PAL['Basalt'])))
    cloth, shade = mat('robe%X' % colour, colour), mat('robeshade%X' % colour, dark)
    void, skin, red = mat('void', 0x0B0A0E), mat('robehand', 0xB09078), mat('redeye', PAL['EyeRed'], glow=eyes)
    ln = math.sin(math.radians(lean)); cs = math.cos(math.radians(lean))
    top = lambda l, fw, h: f(l, fw + ln * h, (h * cs) - drop)          # a point on the leaning upper body
    hem, waist = f(0, -0.1 if kneel else 0, 0.02), top(0, 0, 0.98)
    if kneel: tube(f(0, -0.28, 0.02), f(0, -0.05, 0.42), 0.46 * size, 0.3 * size, cloth)
    tube(hem, waist, 0.44 * size, 0.29 * size, cloth)
    tube(top(0, 0, 0.94), top(0, 0, 1.02), 0.3 * size, 0.3 * size, shade)
    tube(waist, top(0, 0, 1.44), 0.29 * size, 0.22 * size, cloth)
    R = M.to_3x3().normalized().to_4x4() @ Matrix.Rotation(math.radians(lean), 4, 'X')
    _solid('sphere', cloth, Matrix.Translation(top(0, 0, 1.4)) @ R @ Matrix.Diagonal((.56 * size, .42 * size, .3 * size, 1)))
    # Hood: cloth cowl with a dark opening pushed forward.
    H = Matrix.Translation(top(0, 0.03, 1.66)) @ R @ Matrix.Rotation(math.radians(look or 0), 4, 'Z')
    hp = lambda l, fw, u: H @ Vector((l * size, -fw * size, u * size))
    _solid('sphere', cloth, H @ Matrix.Translation((0, 0.035 * size, 0.02 * size)) @ Matrix.Diagonal((.40 * size, .42 * size, .46 * size, 1)))
    tube(hp(0, -.12, .12), hp(0, -.30, .22), 0.15 * size, 0.015 * size, cloth)
    _solid('sphere', void, H @ Matrix.Translation((0, -0.075 * size, -0.005 * size)) @ Matrix.Diagonal((.30 * size, .30 * size, .35 * size, 1)))
    for s in (-1, 1):
        _solid('cube', red, H @ Matrix.Translation((s * 0.06 * size, -0.222 * size, 0.012 * size)) @ Matrix.Diagonal((.05 * size, .02 * size, .022 * size, 1)))
    out = []
    for s, h in zip((1, -1), hands or [(.37, .14, .82), (-.37, .14, .82)]):
        sh, ha = top(s * 0.24, 0.02, 1.4), top(*h)
        tube(sh, sh.lerp(ha, 0.93), 0.09 * size, 0.135 * size, cloth)
        tube(sh.lerp(ha, 0.92), sh.lerp(ha, 0.935), 0.12 * size, 0.12 * size, void)
        ball(ha, 0.1 * size, skin); out.append(ha)
    return out


def paper(c, facing=(0, -1, 0.3), size=(0.16, 0.2), fold=18, glow=0.0, roll=0):
    """A small folded note, opened. facing = the way its written side looks."""
    m = mat('paper%.1f' % glow, PAL['Paper'], rough=0.9, glow=glow)
    R = Vector(facing).to_track_quat('Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(math.radians(roll), 4, 'Z')
    for s in (-1, 1):
        half = Matrix.Rotation(math.radians(-s * fold), 4, 'Y') @ Matrix.Translation((s * size[0] / 4, 0, 0)) @ Matrix.Diagonal((size[0] / 2, size[1], .003, 1))
        _solid('cube', m, Matrix.Translation(c) @ R @ half, name='note')


# ---------------------------------------------------------------- ground, water, planting

def ground(height, x0=-90, x1=110, y0=-40, y1=110, step=1.0, path=None):
    """Terrain from height(x, y). path(x, y) in 0..1 = bare earth instead of grass."""
    nx, ny = int((x1 - x0) / step) + 1, int((y1 - y0) / step) + 1
    vs = [(x0 + i * step, y0 + j * step, height(x0 + i * step, y0 + j * step)) for j in range(ny) for i in range(nx)]
    fs = [(j * nx + i, j * nx + i + 1, (j + 1) * nx + i + 1, (j + 1) * nx + i) for j in range(ny - 1) for i in range(nx - 1)]
    me = bpy.data.meshes.new('ground'); me.from_pydata(vs, [], fs); me.update()
    col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    g, e, s = lin(0x46602F), lin(PAL['Earth']), lin(0x7A6A4C)
    for i, (x, y, z) in enumerate(vs):
        n = random.uniform(.8, 1.15); k = path(x, y) if path else 0
        w = max(0, min(1, (0.35 - z) / 0.5))                              # wet sand by the water
        c = [(g[a] * (1 - k) + e[a] * k) * (1 - w) + s[a] * w for a in range(3)]
        col.data[i].color = (*[v * n for v in c], 1)
    m = bpy.data.materials.new('Ground'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    a = nt.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'Col'
    nz, mx = nt.nodes.new('ShaderNodeTexNoise'), nt.nodes.new('ShaderNodeMix')
    nz.inputs['Scale'].default_value, nz.inputs['Detail'].default_value = 9, 8
    mx.data_type, mx.blend_type = 'RGBA', 'OVERLAY'; mx.inputs[0].default_value = 0.8
    tc = nt.nodes.new('ShaderNodeNewGeometry'); nt.links.new(tc.outputs['Position'], nz.inputs['Vector'])
    nt.links.new(a.outputs['Color'], mx.inputs[6]); nt.links.new(nz.outputs[0], mx.inputs[7])
    nt.links.new(mx.outputs[2], b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.95
    bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 0.35
    nt.links.new(nz.outputs[0], bp.inputs['Height']); nt.links.new(bp.outputs[0], b.inputs['Normal'])
    me.materials.append(hazed(m))
    for p in me.polygons: p.use_smooth = True
    return link(me, 'ground')


def water(x0=-400, x1=400, y0=-500, y1=40, z=0.0):
    me = bpy.data.meshes.new('water'); me.from_pydata([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [], [(0, 1, 2, 3)])
    m = bpy.data.materials.new('Water'); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value, b.inputs['Roughness'].default_value = lin(PAL['Water']), 0.08
    nz, bp, tc = nt.nodes.new('ShaderNodeTexNoise'), nt.nodes.new('ShaderNodeBump'), nt.nodes.new('ShaderNodeNewGeometry')
    nz.inputs['Scale'].default_value = 1.6; bp.inputs['Strength'].default_value, bp.inputs['Distance'].default_value = 0.35, 0.12
    nt.links.new(tc.outputs['Position'], nz.inputs['Vector']); nt.links.new(nz.outputs[0], bp.inputs['Height']); nt.links.new(bp.outputs[0], b.inputs['Normal'])
    me.materials.append(hazed(m))
    return link(me, 'water')


def scatter(files, count, area, height, keep=lambda x, y: True, z=lambda x, y: 0, gap=0.0):
    """Plant count models over area = (x0, x1, y0, y1), each height = (min, max) metres tall, where keep(x, y)."""
    spots, tries = [], 0
    while len(spots) < count and tries < count * 40:
        tries += 1
        x, y = random.uniform(*area[:2]), random.uniform(*area[2:])
        if keep(x, y) and (not gap or all((x - a) ** 2 + (y - b) ** 2 > gap * gap for a, b in spots)):
            spots.append((x, y)); put(random.choice(files), x, y, z(x, y) - 0.03, random.uniform(0, 360), height=random.uniform(*height))
    return spots


# ---------------------------------------------------------------- effects

def light(c, colour, power, radius=0.5):
    l = bpy.data.lights.new('glow', 'POINT'); l.energy, l.color, l.shadow_soft_size = power, lin(colour)[:3], radius
    o = bpy.data.objects.new('glow', l); o.location = c; bpy.context.scene.collection.objects.link(o)


def glow_shape(o, colour, strength, alpha):
    """Make an object a soft see-through light."""
    m = bpy.data.materials.new('beam'); m.use_nodes = True; nt = m.node_tree
    e, t, mx = nt.nodes.new('ShaderNodeEmission'), nt.nodes.new('ShaderNodeBsdfTransparent'), nt.nodes.new('ShaderNodeMixShader')
    e.inputs[0].default_value, e.inputs[1].default_value = lin(colour), strength
    lw, k = nt.nodes.new('ShaderNodeLayerWeight'), nt.nodes.new('ShaderNodeMath')
    lw.inputs[0].default_value = 0.4; k.operation = 'MULTIPLY_ADD'; k.inputs[1].default_value, k.inputs[2].default_value = -alpha, alpha
    nt.links.new(lw.outputs['Facing'], k.inputs[0]); nt.links.new(k.outputs[0], mx.inputs[0])
    nt.links.new(t.outputs[0], mx.inputs[1]); nt.links.new(e.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], nt.nodes['Material Output'].inputs[0])
    o.data.materials.clear(); o.data.materials.append(m); o.visible_shadow = False
    return o


def stone_flare(x, y, z=0, power=1.0):
    """The stone bringing somebody back: a column of light over it."""
    for r, a in ((1.5, .75), (2.4, .32), (3.8, .14)):
        glow_shape(tube((x, y, z), (x, y, z + 46), r, r * 0.6, mat('Basalt*', PAL['Basalt'])), PAL['Cyan'], 2.6 * power, a)
    light((x, y - 2.5, z + 4), PAL['Cyan'], 5000 * power, 1.5)


def voxels(c, n=140, spread=1.4, height=2.0, size=(.02, .06)):
    """The cyan download blocks of StoneWakeFx round a body."""
    m = mat('voxel', PAL['Cyan'], glow=7)
    for _ in range(n):
        a, r, s = random.uniform(0, 6.28), spread * random.random() ** 0.6, random.uniform(*size)
        _solid('cube', m, Matrix.Translation((c[0] + r * math.cos(a), c[1] + r * math.sin(a), c[2] + random.uniform(0, height))) @ Matrix.Diagonal((s, s, s, 1)))


# ---------------------------------------------------------------- camera

def shoot(path, pos, look, lens=35, focus=None, fstop=None, roll=0):
    """Point the camera and render one still."""
    sc = bpy.context.scene
    c = bpy.data.cameras.new('cam'); o = bpy.data.objects.new('cam', c); sc.collection.objects.link(o); sc.camera = o
    c.lens, c.clip_start, c.clip_end = lens, 0.05, 2000
    o.matrix_world = Matrix.Translation(pos) @ (Vector(look) - Vector(pos)).to_track_quat('-Z', 'Y').to_matrix().to_4x4() @ Matrix.Rotation(math.radians(roll), 4, 'Z')
    if fstop:
        c.dof.use_dof, c.dof.aperture_fstop = True, fstop
        c.dof.focus_distance = (Vector(focus or look) - Vector(pos)).length
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
