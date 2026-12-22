"""The raid at the Waking Stone: the set and its nine shots. The stone is at (0, 0), the river lies south of it."""
import math, random
from previs import *

DAWN = Mood(sky=0x8FAFCB, horizon=0xF6CFA0, sun=0xFFBE80, sun_from=101, sun_height=13, sun_power=7.0, fill=0.8, haze=0xD9C8B4, haze_density=0.0045)
HIDE = (44.0, 6.0)          # the brush (58 m in the game; a little nearer here so the long lens stays clean)
TALL, ACOLYTE = 0x47265E, 0x6E3C94


def shore(x): return -6.5 + 1.2 * math.sin(x / 9.0) + 0.6 * math.sin(x / 3.7)


def height(x, y):
    d = y - shore(x)
    z = -1.6 + 1.6 * min(1, max(0, (d + 6) / 6)) if d < 0 else 0.75 * (1 - math.exp(-d / 5))
    k = max(0, d - 18)
    return z + 0.012 * k ** 1.35 + 0.10 * math.sin(x / 5.1) * math.cos(y / 6.3) * min(1, max(0, d / 4))


def trail(x, y): return max(0.0, 1 - abs(y - (1.5 + 1.3 * math.sin(x / 11))) / 2.4) if x > 3 else max(0.0, 1 - math.hypot(x, y) / 9)


def world(hide=True):
    ground(height, path=trail); water()
    put('Monolith.fbx', 0, 0, height(0, 0) - 0.05, 0)
    put('Huts.fbx', -13, 15, height(-13, 15), 25, part='Hut_Round')
    clear = lambda x, y: y > shore(x) + 9 and math.hypot(x, y) > 14 and abs(y - 1.5) > 5 and math.hypot(x + 13, y - 15) > 7
    T = 'Nature/Models/'
    scatter([T + 'TwistedTree_%d.fbx' % i for i in (1, 3, 5)] + [T + 'CommonTree_%d.fbx' % i for i in (1, 2)], 70, (-70, 95, 9, 95), (10, 17), clear, height, 5)
    scatter([T + 'Pine_%d.fbx' % i for i in (1, 2, 4)], 40, (-80, 100, 24, 105), (13, 21), clear, height, 4)
    scatter([T + 'Bush_Common.fbx'], 26, (-40, 70, 8, 40), (1.0, 1.8), clear, height, 3)
    scatter([T + 'Grass_Common_Tall.fbx', T + 'Grass_Wispy_Tall.fbx'], 420, (-16, 26, -5, 16), (.25, .5), lambda x, y: y > shore(x) + 1.4 and trail(x, y) < .35 and math.hypot(x, y) > 3, height)
    scatter([T + 'Rock_Medium_%d.fbx' % i for i in (1, 2, 3)], 12, (-25, 40, -9, -3), (.3, .9), lambda x, y: abs(y - shore(x)) < 1.5, height, 2)
    if hide: brush()


def brush():
    T = 'Nature/Models/'
    x, y = HIDE
    scatter([T + 'Grass_Common_Tall.fbx', T + 'Grass_Wispy_Tall.fbx'], 160, (x - 7, x + 9, y - 6, y + 9), (.3, .65), lambda a, b: math.hypot(a - x, b - y) > .9, height)
    for dx, dy, h in ((-2.1, 1.5, 1.35), (-2.3, -1.6, 1.15), (.4, 2.9, 1.9), (2.3, 2.4, 1.8), (2.7, -.4, 1.5), (-1.3, 3.4, 1.7)):
        put(T + 'Bush_Common.fbx', x + dx, y + dy, height(x + dx, y + dy) - .05, dx * 90, height=h)


def you(x, y, **k):
    """The player's own character stands here in the game; a plain stand-in for the drawing."""
    return Person(x, y, height(x, y), hair='parted', hair_col=0x3A281C, cloth=0x9FB6C8, **k)


def wendz(x, y, **k):
    p = dict(female=True, hair='cropped', hair_col=0x7A3A20, skin='Light', cloth=0xC9A27E, extra=[('Ranger', 'Arms_Bracer')])
    p.update(k)
    return Person(x, y, height(x, y), **p)


FOLK = [dict(female=True, hair='long', hair_col=0x26221F, skin='Dark', cloth=0xD8CDBB), dict(hair='buzzed', cloth=0xB9A48A),
        dict(female=True, hair='buns', hair_col=0xC9A86A, cloth=0xA8B0A0), dict(hair='parted', skin='Dark', cloth=0xC9BBA5),
        dict(female=True, hair='long', hair_col=0x9A9690, cloth=0xBFB2A6), dict(hair=None, skin='Light', cloth=0x9C8C78)]
BODIES = [(3.4, -3.6, 20), (-4.2, -2.6, 130), (6.8, .6, 250), (-6.8, 1.6, 80), (1.2, 5.2, 310), (9.6, -2.4, 170)]


def dead(skip=()):
    for i, (x, y, t) in enumerate(BODIES):
        if i not in skip: Person(x, y, height(x, y), turn=t, pose='dead', sink=.03, **FOLK[i])


def acolyte(x, y, to, **k): return robed(x, y, height(x, y), heading((x, y), to), ACOLYTE, **k)


def tall(x, y, to, **k): return robed(x, y, height(x, y), heading((x, y), to), TALL, size=1.2, **k)


def looters(skip=()):
    """Five acolytes, each at a body: two kneel and search, the others stand over theirs."""
    for i, (b, dx, dy, kneel) in enumerate(((0, 1.0, .6, True), (1, -.9, -.5, True), (2, .9, .8, False), (3, -.8, .9, True), (5, .9, -.9, False))):
        if i in skip: continue
        x, y = BODIES[b][0] + dx, BODIES[b][1] + dy
        acolyte(x, y, BODIES[b], kneel=kneel, lean=32 if kneel else 14, hands=[(.2, .5, .75), (-.16, .55, .7)])


# ---------------------------------------------------------------- the shots (ids match scene.json)

def s1_screams():
    world(); dead(); looters(); stone_flare(0, 0, height(0, 0), .8)
    x, y = 57, 1.8
    you(x, y, turn=heading((x, y), (0, 1)), pose='run')
    return dict(pos=(63.2, 3.4, height(63, 3) + 2.5), look=(40, .6, 1.3), lens=30)


def s2_grabbed():
    world()
    x, y = 45.2, 2.6
    p = you(x, y, turn=heading((x, y), (38, 1.6)), pose='run', bones=dict(lean=-24, look=26, twist=-14, thigh_l=(.05, .9, -.5), calf_l=(0, .55, -.9), thigh_r=(-.08, .25, -1), calf_r=(-.05, -.15, -1),
            upperarm_l=(.45, .8, -.15), lowerarm_l=(.1, .8, .55), upperarm_r=(-.5, .75, -.35), lowerarm_r=(-.2, .85, .4)))
    n = p.at('neck_01')
    wx, wy = 45.98, 3.05
    w = wendz(wx, wy, turn=heading((wx, wy), (x, y)), pose='crouch', bones=dict(lean=10, look=-6, thigh_l=(.35, .7, -.6), thigh_r=(-.2, -.1, -1), calf_r=(-.05, -.6, -.8)))
    w.reach('r', n + Vector((.03, 0, -.05)))
    light((43.6, -.6, 2.6), 0xFFD9B0, 110, 1.2)
    T = 'Nature/Models/'
    for bx, by, h in ((43.6, 4.7, 1.6), (45.0, 4.5, 1.9), (47.1, 3.9, 1.8), (46.3, 4.8, 2.3), (46.8, 2.35, .95)): put(T + 'Bush_Common.fbx', bx, by, height(bx, by) - .05, bx * 70, height=h)
    return dict(pos=(44.5, -.75, height(44, 0) + 1.15), look=(45.45, 3.0, n.z - .16), lens=50, roll=-7, fstop=4, focus=n)


def s3_through_leaves():
    world(hide=False); dead(); looters()
    b = BODIES[4]; tall(b[0] + .3, b[1] - 1.3, b, lean=10)
    x, y = HIDE
    T = 'Nature/Models/'
    cam = Vector((x, y, height(x, y) + 1.15)); to = Vector((1.5, 0, 1.6)); d = (to - cam).normalized()
    side = d.cross(Vector((0, 0, 1))).normalized()
    for s, dn, up, h in ((-1.02, 3.0, -1.25, 1.5), (1.05, 2.7, -1.2, 1.6), (.1, 2.5, -1.78, 1.2)):
        c = cam + d * dn + side * s
        put(T + 'Bush_Common.fbx', c.x, c.y, cam.z + up, s * 80, height=h)
    return dict(pos=cam, look=to, lens=62, fstop=2.0, focus=(2, 0, 1))


def s4_reads_the_note():
    world(hide=False); dead(skip=(0,)); looters(skip=(0,))
    x, y = 3.2, -3.0
    Person(x, y, height(x, y), turn=100, pose='dead', sink=.03, **FOLK[0])
    t = (4.35, -2.45)
    h = tall(*t, (x, y - .4), kneel=True, lean=16, look=6, hands=[(.13, .5, 1.12), (-.13, .5, 1.12)])
    c = (h[0] + h[1]) / 2
    paper(c + Vector((0, 0, .1)), facing=(.62, .45, .55), size=(.22, .27), glow=.25)
    return dict(pos=(1.0, -7.4, height(3, -5) + 1.0), look=(3.55, -2.6, height(3, -3) + .85), lens=40, fstop=2.8, focus=c)


def s5_wakes_in_the_shallows():
    world(hide=False); dead(skip=(0,)); looters(skip=(0, 1, 2)); stone_flare(0, 0, height(0, 0), 1.0)
    x, y = 1.1, -8.4
    Person(x, y, -.33, turn=heading((x, y), (-5, -12)), pose='fours', wet=True, **FOLK[0])
    voxels((x, y, 0), 80, 1.0, 1.7, (.012, .04))
    light((x, y - .6, 1.6), PAL['Cyan'], 60, .6)
    for a, t in (((-2.3, -5.9), (x, y)), ((3.7, -5.7), (x, y))): acolyte(*a, t, lean=4)
    return dict(pos=(-.6, -12.6, .62), look=(.75, -6, 1.3), lens=26)


def s6_give_it():
    world(hide=False); dead(skip=(0,)); looters(skip=(0, 1, 2))
    x, y = 1.0, -7.2
    w = Person(x, y, height(x, y), turn=heading((x, y), (3.2, -5.4)), pose='kneel', wet=True, bones=dict(look=-22, lean=6, upperarm_r=(-.1, .85, -.1), lowerarm_r=(.05, 1, .3), upperarm_l=(.3, .1, -1), lowerarm_l=(-.4, .7, -.3)), **FOLK[0])
    hand = w.at('hand_r', True)
    tx, ty = 2.75, -5.95
    M = math.radians(heading((tx, ty), (x, y)))
    tall(tx, ty, (x, y), lean=12, look=0, hands=[(.42, .2, .8), (-.12, .78, .86)])
    paper(hand + Vector((.05, .04, .07)), facing=(-.2, -.75, .6), size=(.17, .21), glow=.3)
    acolyte(-.9, -5.2, (x, y), lean=6); acolyte(4.6, -4.4, (x, y), lean=4)
    return dict(pos=(2.6, -11.6, 1.15), look=(1.8, -6.3, 1.15), lens=38, fstop=4, focus=hand)


def s7_your_own_note():
    world()
    x, y = HIDE
    z = height(x, y)
    p = you(x + .1, y - .5, turn=heading((x, y), (0, 0)), pose='crouch', bones=dict(look=4, upperarm_l=(.25, .2, -1), lowerarm_l=(-.6, .6, .35), upperarm_r=(-.3, .3, -1), lowerarm_r=(.3, .9, -.2)))
    c = p.at('hand_l', True)
    paper(c + Vector((-.05, 0, .05)), facing=(-1, -.1, .35), size=(.11, .13), fold=4, glow=.2)
    wendz(x + .15, y + .42, turn=heading((x, y), (0, 0)), pose='crouch', bones=dict(look=-14, turn_head=-34, upperarm_r=(-.25, .3, -1), lowerarm_r=(.2, .8, -.5), upperarm_l=(.3, .3, -1), lowerarm_l=(-.2, .9, -.3)))
    light((x - 3.0, y - 1.6, z + 2.2), 0xFFD9B0, 95, 1.2)
    put('Nature/Models/Bush_Common.fbx', x - 1.25, y + 1.05, z - .35, 40, height=1.15)
    put('Nature/Models/Bush_Common.fbx', x - 1.2, y - 1.35, z - .3, 200, height=1.1)
    return dict(pos=(x - 2.7, y - .2, z + 1.3), look=(x, y - .04, z + 1.2), lens=48, fstop=2.8, focus=p.at('Head'))


def s8_up_to_the_light():
    world(hide=False); looters(skip=(0, 1, 3))
    x, y = 2.6, -5.0
    h = tall(x, y, (6.5, -7.5), lean=-4, look=0, hands=[(.42, .55, 1.78), (-.32, .2, .8)])
    paper(h[0] + Vector((0, 0, .12)), facing=(-.9, -.35, .1), size=(.24, .3), glow=1.1)
    return dict(pos=(4.75, -8.1, height(x, y) + 1.25), look=(2.95, -5.35, height(x, y) + 1.92), lens=40, fstop=2.8, focus=(x, y - .2, height(x, y) + 1.95))


def s9_control_returns():
    world(); dead(skip=(0, 1)); looters(skip=(0, 1))
    x, y = HIDE
    you(x, y, turn=heading((x, y), (0, 0)), pose='crouch')
    wendz(x - .35, y + 1.15, turn=heading((x, y + 1.15), (x - .3, y)) - 25, pose='crouch', bones=dict(look=-8, turn_head=-20))
    return dict(pos=(x + 3.7, y - .9, height(x, y) + 2.05), look=(x - 6, y - .1, height(x, y) + .75), lens=30)


SHOTS = {f.__name__.split('_')[0]: f for f in (s1_screams, s2_grabbed, s3_through_leaves, s4_reads_the_note, s5_wakes_in_the_shallows, s6_give_it, s7_your_own_note, s8_up_to_the_light, s9_control_returns)}


def render(shot, path, quality):
    begin(DAWN, **quality)
    cam = SHOTS[shot]()
    shoot(path, **cam)
