using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The Reborn dungeon under the hill behind their town: three floors, shared by the editor world
    /// builder (geometry, lights, spawns) and the server and client (where am I, which floor).
    ///
    /// The floors are laid out on a 4 m grid and built off the map, south of the valley's south edge
    /// (z below 0), so nothing on the surface is ever above or near them: the minimap, flat-distance
    /// checks and safe zones never see them. The stairs in the hill take you there.
    ///
    /// Map legend (row 0 is north): '#' rock, '.' stone floor, ',' damp floor, 'w' standing water,
    /// 'g' iron grate, 'P' pillar, 'U' landing from the hill, 'A' landing from the floor above,
    /// 'D' stairs down, 'E' the way back up, 'b' barrels and crates, 'c' cots and coffins,
    /// 'L' bookshelf, 'B' the Librarian's desk, 'X' the lab door, 't' lab table, 'T' vat,
    /// 'C' where the cat sits, 'W' where the dead climb out in the basement, '1'-'9' spawn points.
    /// </summary>
    public static class DungeonLayout
    {
        public const float Cell = 4f;
        public const float WallHeight = 5f;

        public sealed class Floor
        {
            public int index;
            public string id, name;
            public Vector3 origin;        // north-west corner of cell (0,0), at floor height
            public string[] map;
            public int Width => map[0].Length;
            public int Height => map.Length;

            public Vector3 CellCenter(int cx, int cy) => origin + new Vector3((cx + 0.5f) * Cell, 0f, -(cy + 0.5f) * Cell);

            public char At(int cx, int cy) => cx < 0 || cy < 0 || cy >= Height || cx >= Width ? '#' : map[cy][cx];

            public bool Contains(Vector3 p) =>
                p.x >= origin.x - 2f && p.x <= origin.x + Width * Cell + 2f &&
                p.z <= origin.z + 2f && p.z >= origin.z - Height * Cell - 2f &&
                p.y > origin.y - 6f && p.y < origin.y + WallHeight + 6f;

            /// <summary>The middle of every cell marked c (a 2x2 'DD' block gives the middle of the block).</summary>
            public Vector3 Center(char c)
            {
                Vector3 sum = Vector3.zero; int n = 0;
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                        if (map[y][x] == c) { sum += CellCenter(x, y); n++; }
                return n > 0 ? sum / n : origin;
            }
        }

        public static readonly Floor[] Floors =
        {
            new Floor
            {
                index = 0, id = "cellars", name = "the Cellars", origin = new Vector3(600f, 0f, -60f),
                map = new[]
                {
                    "##############################",
                    "#UUU...#####bbb.bbb###,,,,,,,#",
                    "#UUU...#####b.....b###,ww,,w,#",
                    "#......#####b..3..b###,ww,2,,#",
                    "#......#####b.....b###,,,,,ww#",
                    "#......######..########,,..,,#",
                    "#..........P....P.....P......#",
                    "#........1..................P#",
                    "#####..#####..####..######..##",
                    "#.......#.........#.......#..#",
                    "#.c.c.c.#.c..c..c.#.ggggg.#..#",
                    "#...4...#....5....#.gw7wg.#..#",
                    "#.c.c.c.#.c..c..c.#.ggggg.#..#",
                    "#.......#.........#.......#..#",
                    "#.c.c.c.####..#########.###..#",
                    "#.......####..#####.........##",
                    "#####..#####.......P...6..P.##",
                    "#####..........P.........DD.##",
                    "#####...8.........#......DD.##",
                    "##############################",
                },
            },
            new Floor
            {
                index = 1, id = "stacks", name = "the Stacks", origin = new Vector3(760f, -8f, -60f),
                map = new[]
                {
                    "##############################",
                    "#AAA.....#####################",
                    "#AAA.....#LLLLLLLLLLLLLLLLLL##",
                    "#........#L................L##",
                    "#...P....#L..L.L..L.L..L.L.L##",
                    "#..........................L##",
                    "#..........................L##",
                    "#####..###L..L.L..2.L..L.L.L##",
                    "#####..###L........B.......L##",
                    "#####..###L..L.L..L.L..L.L.L##",
                    "#####..###L................L##",
                    "#####..###LLLLLLL..LLLLLLLLL##",
                    "#.....3..........P...........#",
                    "#.........................P..#",
                    "####..##########..######X#####",
                    "#.........#.....4...#ttt.ttt.#",
                    "#..5...P..#..P....P.#........#",
                    "#.........#.........#T..7..DD#",
                    "#...................#t.....DD#",
                    "#.........#....6....#ttt.ttt.#",
                    "##############################",
                },
            },
            new Floor
            {
                index = 2, id = "basement", name = "the Basement", origin = new Vector3(920f, -16f, -60f),
                map = new[]
                {
                    "##############################",
                    "########AA####################",
                    "########AA####################",
                    "#######....###################",
                    "#######....###################",
                    "#######....###################",
                    "########..####################",
                    "########..####################",
                    "####....1......#########EE####",
                    "###.............#####......###",
                    "##...P....P....P.###...W..W.##",
                    "##W..........................#",
                    "#...P..www.....P.......WWW...#",
                    "#......www.............P.....#",
                    "#..P........C....ww......P...#",
                    "##W............www.........W.#",
                    "###...P...P...........P....###",
                    "#####.......W.....W.....######",
                    "########.............#########",
                    "##############################",
                },
            },
        };

        /// <summary>The floor a point is on, or null on the surface.</summary>
        public static Floor FloorAt(Vector3 p)
        {
            foreach (Floor f in Floors) if (f.Contains(p)) return f;
            return null;
        }

        public static bool Inside(Vector3 p) => FloorAt(p) != null;

        // Marker and interactable ids the builder places and the server looks up.
        public const string HillDoor = "dungeon_hill_door";        // the town's sealed stair door: goes down
        public const string LabDoor = "lab_door";                  // talker outside the lab
        public const string LabDoorInside = "lab_door_inside";     // talker inside it
        public static string Landing(int floor) => "dungeon_landing_" + floor;     // where you arrive on a floor
        public static string StairsDown(int floor) => "dungeon_down_" + floor;
        public static string StairsUp(int floor) => "dungeon_up_" + floor;
        public const string WayOut = "dungeon_way_out";            // the basement's stair back to the hill
        public const string HillLanding = "dungeon_hill_landing";  // outside the hill door, on the surface
        public const string CatSpot = "dungeon_cat";
        public const string LabInside = "dungeon_lab_inside", LabOutside = "dungeon_lab_outside";

        /// <summary>The rebirth stone in the Cellars' empty landing room (Bruce 12-14): bindable like any
        /// monolith, its safe ring only the room itself.</summary>
        public const string CellarStoneId = "cellar_stone";
        /// <summary>Only the nook it stands in (Bruce 12-14: at 11 m in the middle of the room the ring reached
        /// the hall, and the patrolling guards' fights kept landing in it).</summary>
        public const float CellarStoneSafeRadius = 6f;
        /// <summary>In the landing room's north-east nook, beside the stairs' foot (between cells (5,1) and
        /// (6,2)): 4 m off both walls, out of the way down to the hall and 20 m from it.</summary>
        public static Vector3 CellarStone => Floors[0].origin + new Vector3(6f * Cell, 0f, -2f * Cell);
    }
}
