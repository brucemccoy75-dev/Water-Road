# The great wall at the river's mouth: the west end of the valley, where everyone wakes.
# An architect thing, so perfectly clean: basalt, tall pilasters, two ledges with signal-cyan seams,
# and at the waterline a long dark sluice under a heavy lintel, where the river pours in from beneath.
# The foam and bubbles against it are Unity particles (World/MouthFoam.cs).
#
# Blender: exec(open(r"C:\Users\bruce\water-road\Art\Blender\mouthwall.py").read()); build()
# The wall runs along Blender Y (Unity Z), both faces alike; z 0 is the water level.
import os, sys
sys.path.insert(0, os.path.dirname(r"C:\Users\bruce\water-road\Art\Blender\artkit.py"))
import importlib
import artkit
importlib.reload(artkit)
from artkit import Kit, clear_scene, export, tris

LENGTH = 660.0      # metres along the valley's width (most of it buried in the mountains)
HEIGHT = 95.0
THICK = 12.0
BASE = -14.0        # below the river bed
BAY = 44.0          # pilaster spacing


def build():
    clear_scene()
    k = Kit(seed=31)
    half = LENGTH / 2
    # The body of the wall.
    k.box((0, 0, (BASE + HEIGHT) / 2), (THICK, LENGTH, HEIGHT - BASE), "Basalt")
    # Pilasters: proud of both faces, full height, capped a little above the top.
    y = -half + BAY / 2
    while y < half:
        k.box((0, y, (BASE + HEIGHT + 3) / 2), (THICK + 4.0, 7.0, HEIGHT + 3 - BASE), "Basalt")
        k.box((0, y, HEIGHT + 3.6), (THICK + 5.0, 8.0, 1.2), "Basalt")
        y += BAY
    # Ledges with cyan seams just above them.
    for z in (32.0, 64.0):
        k.box((0, 0, z), (THICK + 2.4, LENGTH, 1.4), "Basalt")
        k.box((0, 0, z + 0.95), (THICK + 2.5, LENGTH, 0.35), "SignalCyan")
    # The crown.
    k.box((0, 0, HEIGHT + 0.8), (THICK + 1.6, LENGTH, 1.6), "Basalt")
    k.box((0, 0, HEIGHT + 1.75), (THICK + 1.7, LENGTH, 0.3), "SignalCyan")
    # The sluice: a dark slot at the waterline under a heavy lintel, on both faces.
    for side in (-1, 1):
        k.box((side * (THICK / 2 + 0.05), 0, -1.2), (0.3, LENGTH, 3.6), "Charcoal")
        k.box((side * (THICK / 2 + 1.6), 0, 2.6), (3.2, LENGTH, 2.4), "Basalt")
        k.box((side * (THICK / 2 + 3.25), 0, 2.0), (0.12, LENGTH, 0.25), "SignalCyan")
        # Teeth of the sluice: short piers between the openings.
        y = -half + 6
        while y < half:
            k.box((side * (THICK / 2 + 0.9), y, -1.4), (1.8, 1.6, 4.0), "Basalt")
            y += 12.0
    ob = k.to_object("MouthWall")
    export([ob], "MouthWall.fbx")
    return {"tris": tris([ob])}
