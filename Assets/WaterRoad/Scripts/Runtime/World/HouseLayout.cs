using UnityEngine;

namespace WaterRoad.World
{
    /// <summary>
    /// The rooms inside the Reborn house (Bruce 12-23), as Art/Blender/house.py lays them out: HouseLayout.Data.cs is
    /// written by it, in metres on the floor plan. DungeonLayout puts the floors in the world.
    /// </summary>
    public static partial class HouseLayout
    {
        public sealed class Room
        {
            public readonly int floor;
            public readonly string id, name;
            public readonly float x0, y0, x1, y1, height;
            public readonly bool round;

            public Room(int floor, string id, string name, float x0, float y0, float x1, float y1, float height, bool round)
            {
                this.floor = floor; this.id = id; this.name = name;
                this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; this.height = height; this.round = round;
            }

            /// <summary>A point in the room: 0,0 its top left corner on the plan, 1,1 its bottom right.</summary>
            public Vector2 At(float u, float v) => new Vector2(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v));
            public Vector2 Middle => At(0.5f, 0.5f);

            public bool Contains(Vector2 p, float grow = 0f) => round
                ? (p - Middle).magnitude < (x1 - x0) / 2f + grow
                : p.x > x0 - grow && p.x < x1 + grow && p.y > y0 - grow && p.y < y1 + grow;
        }

        public sealed class Door
        {
            public readonly int floor;
            public readonly Vector2 at;
            public readonly bool across;     // its wall runs along the plan's x
            public readonly float width;
            public readonly string kind;     // "", front, shut, closet, wide, word
            public Door(int floor, float x, float y, bool across, float width, string kind) { this.floor = floor; at = new Vector2(x, y); this.across = across; this.width = width; this.kind = kind; }
        }

        public readonly struct Block
        {
            public readonly int floor;
            public readonly float x0, y0, x1, y1, z, height;
            public readonly bool seePast;
            public Block(int floor, float x0, float y0, float x1, float y1, float z, float height, bool seePast) { this.floor = floor; this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; this.z = z; this.height = height; this.seePast = seePast; }
        }

        public readonly struct Lamp
        {
            public readonly int floor;
            public readonly float x, y, z, range, intensity;
            public readonly string colour;
            public readonly bool flicker;
            public Lamp(int floor, float x, float y, float z, string colour, float range, float intensity, bool flicker) { this.floor = floor; this.x = x; this.y = y; this.z = z; this.colour = colour; this.range = range; this.intensity = intensity; this.flicker = flicker; }
        }

        public readonly struct Place
        {
            public readonly int floor;
            public readonly string name;
            public readonly float x, y, z, face;
            public Place(int floor, string name, float x, float y, float z, float face) { this.floor = floor; this.name = name; this.x = x; this.y = y; this.z = z; this.face = face; }
        }

        public readonly struct Picture
        {
            public readonly int floor;
            public readonly float x, y, z, nx, ny, w, h;
            public readonly string face;
            public Picture(int floor, float x, float y, float z, float nx, float ny, float w, float h, string face) { this.floor = floor; this.x = x; this.y = y; this.z = z; this.nx = nx; this.ny = ny; this.w = w; this.h = h; this.face = face; }
        }

        public readonly struct Board
        {
            public readonly float x, y;
            public readonly bool holds;
            public Board(float x, float y, bool holds) { this.x = x; this.y = y; this.holds = holds; }
        }

        public static Room Find(string id)
        {
            foreach (Room r in Rooms) if (r.id == id) return r;
            return null;
        }

        /// <summary>The surface of the still water, from the floor's own level: the boards lie flush with the floor.</summary>
        public const float StillWater = -0.5f;
    }
}
