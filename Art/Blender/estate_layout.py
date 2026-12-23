# Writes Assets/WaterRoad/Scripts/Runtime/World/EstateLayout.Data.cs from estate_data.py: the estate's
# measurements for the game (colliders, spawns, paths, the blank on the map). Run it after changing the data.
import os
from estate_data import *
out=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Assets','WaterRoad','Scripts','Runtime','World','EstateLayout.Data.cs')
f=lambda v:('%.2f'%v).rstrip('0').rstrip('.')+'f'
V=lambda p:'new Vector2(%s, %s)'%(f(p[0]),f(p[1]))
def lst(ps,n=6): return ',\n            '.join(', '.join(ps[i:i+n]) for i in range(0,len(ps),n))
seg=lambda r:'new Vector4(%s, %s, %s, %s)'%tuple(map(f,r))
fence=[]
for a,b in zip(FENCE,FENCE[1:]+FENCE[:1]):
    if a[1]==b[1]==200 and b[0]<GATE[0]<a[0]: fence+=[(*a,GATE[0]+6.4,200),(GATE[0]-6.4,200,*b)]
    else: fence.append((*a,*b))
rect=lambda r:'new Vector4(%s, %s, %s, %s)'%tuple(map(f,r)); house=lambda b:rect((HX+b[0],HY+b[1],HX+b[2],HY+b[3]))
s=f'''// Written by Art/Blender/estate_layout.py from estate_data.py. Change the data there, not here.
using UnityEngine;

namespace WaterRoad.World
{{
    public static partial class EstateLayout
    {{
        /// <summary>World x = OriginX - map x, world z = OriginZ + map y.</summary>
        public const float OriginX = {f(OX)}, OriginZ = {f(OZ)};
        /// <summary>The hedge maze (map: x0, y0, x1, y1), its cells, its way in and its way out.</summary>
        public static readonly Vector4 Maze = {rect((MX,MY,MX+COLS*CELL,MY+ROWS*CELL))};
        public const float Cell = {f(CELL)};
        public static readonly Vector2 MazeIn = {V(cxy(IN))}, MazeOut = {V(cxy(OUT))}, Sundial = {V(SUNDIAL)};
        /// <summary>The way through, cell by cell, and the ends that go nowhere.</summary>
        public static readonly Vector2[] Way =
        {{
            {lst([V(cxy(c)) for c in WAY])}
        }};
        public static readonly Vector2[] DeadEnds =
        {{
            {lst([V(cxy(c)) for c in DEAD])}
        }};
        /// <summary>The hedges as straight runs (x0, y0, x1, y1).</summary>
        public static readonly Vector4[] Hedges =
        {{
            {lst([seg(r) for r in runs()],4)}
        }};
        public static readonly Vector2[] Boundary = {{ {', '.join(V(p) for p in FENCE)} }};
        public static readonly Vector4[] Fences =
        {{
            {lst([seg(r) for r in fence+[(*a,*b) for a,b in INNER]],4)}
        }};
        public static readonly Vector2 Gate = {V(GATE)}, Door = {V(DOOR)}, Tower = {V((HX+TOWER[0],HY+TOWER[1]))}, QuietStone = {V(QUIET)};
        public static readonly Vector4[] House = {{ {house(WEST)}, {house(BACK)}, {house(EAST)} }};
        public static readonly Vector2 Pond = {V(POND[:2])}, Well = {V(WELL)}, CourtTree = {V(COURT_TREE)};
        public const float PondRadius = {f(POND[2])};
        public static readonly Vector4 Graves = {rect(GRAVES)}, Glass = {rect(GLASS)}, Carriage = {rect(CARRIAGE)}, Orchard = {rect(ORCHARD)};
        public static readonly Vector2[] Yews = {{ {', '.join(V(p) for p in YEWS)} }};
        public static readonly Vector2[] Cages = {{ {', '.join(V(p[:2]) for p in CAGES)} }};
        public static readonly (Vector2 at, string mesh)[] Huts = {{ {', '.join('(%s, "Reborn_House_%s")'%(V(h[:2]),h[2]) for h in HUTS)} }};
        public static readonly Vector2 WalkFront = {V(SHORT[0])}, WalkYard = {V(SHORT[1])};
    }}
}}
'''
open(out,'w').write(s); print(len(s))
