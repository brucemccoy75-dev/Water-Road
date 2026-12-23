using System.Collections.Generic;
using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The Reborn house from inside, the dungeon since Bruce's redesign (12-23): the ground floor, the gallery floor, the
    /// top floor and what is under the house. HouseLayout has the rooms; this puts the floors in the world and answers
    /// "where am I" for the server, the client and the world builder.
    ///
    /// The floors are built off the map, south of the valley's south edge (z below 0), side by side, so nothing on the
    /// surface is ever above or near them: the minimap, flat-distance checks and safe zones never see them. The front
    /// door and the stairs take you there. They lie the way the house outside does (Map to world as in EstateLayout).
    /// </summary>
    public static class DungeonLayout
    {
        public const int Ground = 0, Upper = 1, Top = 2, Under = 3;

        public sealed class Floor
        {
            public int index;
            public string id, name;
            public Vector3 zero;          // the plan's top left corner, at floor height; plan x runs toward -x, plan y toward +z
            public float width, depth;    // the plan's size

            public Vector3 World(float x, float y, float up = 0f) => new Vector3(zero.x - x, zero.y + up, zero.z + y);
            public Vector3 World(Vector2 plan, float up = 0f) => World(plan.x, plan.y, up);
            public Vector2 Plan(Vector3 p) => new Vector2(zero.x - p.x, p.z - zero.z);

            public bool Contains(Vector3 p)
            {
                Vector2 m = Plan(p);
                return m.x > -8f && m.x < width + 4f && m.y > -4f && m.y < depth + 4f && p.y > zero.y - 6f && p.y < zero.y + 14f;
            }

            /// <summary>The floor as rows of characters, north at the top and west on the left, '.' where you can stand:
            /// for the playtest map. Its first cell's corner is <see cref="Corner"/>.</summary>
            public IEnumerable<string> Rows()
            {
                var row = new System.Text.StringBuilder();
                for (float y = depth - Cell / 2f; y > 0f; y -= Cell)
                {
                    row.Clear();
                    for (float x = width - Cell / 2f; x > 0f; x -= Cell) row.Append(RoomAtPlan(index, new Vector2(x, y)) != null ? '.' : '#');
                    yield return row.ToString();
                }
            }

            public Vector3 Corner => World(width, depth);
        }

        /// <summary>The playtest map's squares.</summary>
        public const float Cell = 2f;

        public static readonly Floor[] Floors =
        {
            new Floor { index = Ground, id = "ground", name = "the Ground Floor", zero = new Vector3(690f, -14f, -112f), width = 80f, depth = 78f },
            new Floor { index = Upper, id = "upper", name = "the Gallery Floor", zero = new Vector3(804f, -14f, -112f), width = 80f, depth = 56f },
            new Floor { index = Top, id = "top", name = "the Top Floor", zero = new Vector3(918f, -14f, -112f), width = 80f, depth = 78f },
            new Floor { index = Under, id = "under", name = "Under the House", zero = new Vector3(1062f, -14f, -112f), width = 111f, depth = 90f },
        };

        /// <summary>The floor a point is on, or null outside the house.</summary>
        public static Floor FloorAt(Vector3 p)
        {
            if (p.z > 0f) return null;
            foreach (Floor f in Floors) if (f.Contains(p)) return f;
            return null;
        }

        public static bool Inside(Vector3 p) => FloorAt(p) != null;

        static HouseLayout.Room RoomAtPlan(int floor, Vector2 m)
        {
            foreach (HouseLayout.Room r in HouseLayout.Rooms) if (r.floor == floor && r.Contains(m)) return r;
            return null;
        }

        /// <summary>The room a point is in, or null (outside, or in a doorway's thickness).</summary>
        public static HouseLayout.Room RoomAt(Vector3 p) => FloorAt(p) is Floor f ? RoomAtPlan(f.index, f.Plan(p)) : null;

        /// <summary>A point in a room, by its fraction across and down the plan.</summary>
        public static Vector3 In(string room, float u = 0.5f, float v = 0.5f)
        {
            HouseLayout.Room r = HouseLayout.Find(room);
            return Floors[r.floor].World(r.At(u, v));
        }

        /// <summary>One of the plan's named places, and the way it faces.</summary>
        public static Vector3 Spot(string name, out float yaw)
        {
            foreach (HouseLayout.Place p in HouseLayout.Places)
                if (p.name == name) { yaw = Yaw(p.face); return Floors[p.floor].World(p.x, p.y, p.z); }
            yaw = 0f;
            return Floors[0].zero;
        }

        public static Vector3 Spot(string name) => Spot(name, out _);

        /// <summary>A direction on the plan (0 up the page, 90 to the right) as a yaw in the world.</summary>
        public static float Yaw(float face) => Mathf.Repeat(180f + face, 360f);

        /// <summary>The middle of Ezra's room.</summary>
        public static Vector3 Deep => Spot("ezra");
        public static bool InDeep(Vector3 p) => RoomAt(p)?.id == "ezra";

        // Marker and interactable ids the builder places and the server looks up.
        public const string LabDoor = "lab_door";                  // the word door, from the neck
        public const string LabDoorInside = "lab_door_inside";     // and from the water's side
        public static string Landing(int floor) => "dungeon_landing_" + floor;     // where you arrive on a floor the first time
        public const string FootHall = "house_foot_hall", FootBack = "house_foot_back";   // back down the two stairs
        public const string FromHatch = "house_from_hatch";        // under the clock room's hatch, in the chapel
        public const string FromHearth = "house_from_hearth";      // in front of the drawing room's fire
        public const string HillLanding = "dungeon_hill_landing";  // outside the front door, on the surface
        public const string ClockWarden = "the Clock Warden";      // has the hearth key
        public const string CatSpot = "dungeon_cat";
        public const string LabInside = "dungeon_lab_inside", LabOutside = "dungeon_lab_outside";

        /// <summary>The rebirth stone (Bruce 12-14), in the cloakroom off the entrance hall since the redesign: bindable
        /// like any monolith, its safe ring only the cloakroom. Characters are bound to it by this id: keep it.</summary>
        public const string CellarStoneId = "cellar_stone";
        public const float CellarStoneSafeRadius = 5f;
        public static Vector3 CellarStone => Spot("stone");
    }
}
