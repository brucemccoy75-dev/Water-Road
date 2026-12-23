// Written by Art/Blender/estate_layout.py from estate_data.py. Change the data there, not here.
using UnityEngine;

namespace WaterRoad.World
{
    public static partial class EstateLayout
    {
        /// <summary>World x = OriginX - map x, world z = OriginZ + map y.</summary>
        public const float OriginX = 870f, OriginZ = 198f;
        /// <summary>The hedge maze (map: x0, y0, x1, y1), its cells, its way in and its way out.</summary>
        public static readonly Vector4 Maze = new Vector4(4f, 130f, 124f, 196f);
        public const float Cell = 6f;
        public static readonly Vector2 MazeIn = new Vector2(121f, 181f), MazeOut = new Vector2(31f, 133f), Sundial = new Vector2(67f, 166f);
        /// <summary>The way through, cell by cell, and the ends that go nowhere.</summary>
        public static readonly Vector2[] Way =
        {
            new Vector2(121f, 181f), new Vector2(121f, 187f), new Vector2(121f, 193f), new Vector2(115f, 193f), new Vector2(115f, 187f), new Vector2(115f, 181f),
            new Vector2(115f, 175f), new Vector2(109f, 175f), new Vector2(109f, 181f), new Vector2(109f, 187f), new Vector2(103f, 187f), new Vector2(103f, 181f),
            new Vector2(97f, 181f), new Vector2(97f, 187f), new Vector2(91f, 187f), new Vector2(85f, 187f), new Vector2(85f, 181f), new Vector2(79f, 181f),
            new Vector2(79f, 175f), new Vector2(79f, 169f), new Vector2(73f, 169f), new Vector2(73f, 163f), new Vector2(73f, 157f), new Vector2(67f, 157f),
            new Vector2(67f, 151f), new Vector2(67f, 145f), new Vector2(73f, 145f), new Vector2(73f, 139f), new Vector2(73f, 133f), new Vector2(67f, 133f),
            new Vector2(67f, 139f), new Vector2(61f, 139f), new Vector2(61f, 133f), new Vector2(55f, 133f), new Vector2(55f, 139f), new Vector2(49f, 139f),
            new Vector2(43f, 139f), new Vector2(37f, 139f), new Vector2(31f, 139f), new Vector2(31f, 133f)
        };
        public static readonly Vector2[] DeadEnds =
        {
            new Vector2(13f, 151f), new Vector2(19f, 133f), new Vector2(43f, 187f), new Vector2(49f, 133f), new Vector2(73f, 151f), new Vector2(85f, 151f),
            new Vector2(91f, 181f), new Vector2(97f, 145f), new Vector2(97f, 175f), new Vector2(109f, 139f), new Vector2(109f, 193f), new Vector2(121f, 133f),
            new Vector2(121f, 157f), new Vector2(121f, 175f)
        };
        /// <summary>The hedges as straight runs (x0, y0, x1, y1).</summary>
        public static readonly Vector4[] Hedges =
        {
            new Vector4(4f, 130f, 28f, 130f), new Vector4(34f, 130f, 124f, 130f), new Vector4(16f, 136f, 22f, 136f), new Vector4(34f, 136f, 52f, 136f),
            new Vector4(82f, 136f, 94f, 136f), new Vector4(106f, 136f, 112f, 136f), new Vector4(118f, 136f, 124f, 136f), new Vector4(10f, 142f, 70f, 142f),
            new Vector4(76f, 142f, 88f, 142f), new Vector4(94f, 142f, 118f, 142f), new Vector4(34f, 148f, 46f, 148f), new Vector4(82f, 148f, 100f, 148f),
            new Vector4(106f, 148f, 118f, 148f), new Vector4(10f, 154f, 16f, 154f), new Vector4(28f, 154f, 40f, 154f), new Vector4(52f, 154f, 58f, 154f),
            new Vector4(70f, 154f, 76f, 154f), new Vector4(100f, 154f, 106f, 154f), new Vector4(118f, 154f, 124f, 154f), new Vector4(4f, 160f, 28f, 160f),
            new Vector4(40f, 160f, 52f, 160f), new Vector4(58f, 160f, 70f, 160f), new Vector4(94f, 160f, 100f, 160f), new Vector4(10f, 166f, 22f, 166f),
            new Vector4(34f, 166f, 40f, 166f), new Vector4(46f, 166f, 52f, 166f), new Vector4(76f, 166f, 94f, 166f), new Vector4(100f, 166f, 112f, 166f),
            new Vector4(22f, 172f, 34f, 172f), new Vector4(52f, 172f, 76f, 172f), new Vector4(94f, 172f, 100f, 172f), new Vector4(106f, 172f, 118f, 172f),
            new Vector4(10f, 178f, 16f, 178f), new Vector4(46f, 178f, 64f, 178f), new Vector4(82f, 178f, 88f, 178f), new Vector4(94f, 178f, 106f, 178f),
            new Vector4(118f, 178f, 124f, 178f), new Vector4(16f, 184f, 28f, 184f), new Vector4(52f, 184f, 82f, 184f), new Vector4(88f, 184f, 94f, 184f),
            new Vector4(10f, 190f, 76f, 190f), new Vector4(82f, 190f, 112f, 190f), new Vector4(4f, 196f, 124f, 196f), new Vector4(4f, 130f, 4f, 196f),
            new Vector4(10f, 136f, 10f, 154f), new Vector4(10f, 172f, 10f, 178f), new Vector4(10f, 184f, 10f, 190f), new Vector4(16f, 148f, 16f, 154f),
            new Vector4(16f, 166f, 16f, 172f), new Vector4(16f, 178f, 16f, 184f), new Vector4(22f, 130f, 22f, 136f), new Vector4(22f, 148f, 22f, 160f),
            new Vector4(22f, 172f, 22f, 178f), new Vector4(28f, 136f, 28f, 154f), new Vector4(28f, 160f, 28f, 172f), new Vector4(28f, 178f, 28f, 184f),
            new Vector4(34f, 154f, 34f, 166f), new Vector4(34f, 172f, 34f, 184f), new Vector4(40f, 166f, 40f, 190f), new Vector4(46f, 148f, 46f, 154f),
            new Vector4(46f, 172f, 46f, 190f), new Vector4(52f, 130f, 52f, 136f), new Vector4(52f, 142f, 52f, 148f), new Vector4(52f, 154f, 52f, 160f),
            new Vector4(52f, 166f, 52f, 172f), new Vector4(58f, 136f, 58f, 142f), new Vector4(58f, 148f, 58f, 154f), new Vector4(58f, 160f, 58f, 166f),
            new Vector4(64f, 130f, 64f, 136f), new Vector4(64f, 142f, 64f, 160f), new Vector4(70f, 136f, 70f, 142f), new Vector4(70f, 148f, 70f, 154f),
            new Vector4(76f, 130f, 76f, 154f), new Vector4(76f, 160f, 76f, 166f), new Vector4(76f, 172f, 76f, 184f), new Vector4(82f, 148f, 82f, 160f),
            new Vector4(82f, 172f, 82f, 178f), new Vector4(82f, 184f, 82f, 190f), new Vector4(88f, 148f, 88f, 172f), new Vector4(88f, 178f, 88f, 184f),
            new Vector4(94f, 136f, 94f, 142f), new Vector4(94f, 154f, 94f, 160f), new Vector4(94f, 172f, 94f, 184f), new Vector4(100f, 130f, 100f, 136f),
            new Vector4(100f, 142f, 100f, 154f), new Vector4(100f, 160f, 100f, 172f), new Vector4(100f, 184f, 100f, 190f), new Vector4(106f, 154f, 106f, 160f),
            new Vector4(106f, 172f, 106f, 184f), new Vector4(112f, 136f, 112f, 142f), new Vector4(112f, 148f, 112f, 166f), new Vector4(112f, 178f, 112f, 196f),
            new Vector4(118f, 154f, 118f, 166f), new Vector4(118f, 172f, 118f, 190f), new Vector4(124f, 130f, 124f, 178f), new Vector4(124f, 184f, 124f, 196f)
        };
        public static readonly Vector2[] Boundary = { new Vector2(0f, 26f), new Vector2(34f, 0f), new Vector2(168f, 0f), new Vector2(190f, 14f), new Vector2(190f, 200f), new Vector2(126f, 200f), new Vector2(0f, 200f) };
        public static readonly Vector4[] Fences =
        {
            new Vector4(0f, 26f, 34f, 0f), new Vector4(34f, 0f, 168f, 0f), new Vector4(168f, 0f, 190f, 14f), new Vector4(190f, 14f, 190f, 200f),
            new Vector4(190f, 200f, 176.4f, 200f), new Vector4(163.6f, 200f, 126f, 200f), new Vector4(126f, 200f, 0f, 200f), new Vector4(0f, 200f, 0f, 26f),
            new Vector4(124f, 160f, 128f, 160f), new Vector4(136f, 160f, 190f, 160f), new Vector4(142f, 130f, 142f, 160f), new Vector4(142f, 130f, 162f, 130f),
            new Vector4(170f, 130f, 190f, 130f), new Vector4(124f, 130f, 128f, 130f), new Vector4(136f, 130f, 142f, 130f), new Vector4(124f, 196f, 124f, 200f),
            new Vector4(0f, 130f, 4f, 130f)
        };
        public static readonly Vector2 Gate = new Vector2(170f, 200f), Door = new Vector2(132f, 50.4f), Tower = new Vector2(106f, 84f), QuietStone = new Vector2(30f, 112f);
        public static readonly Vector4[] House = { new Vector4(100f, 34f, 114f, 78f), new Vector4(114f, 36f, 150f, 50f), new Vector4(150f, 34f, 164f, 72f) };
        public static readonly Vector2 Pond = new Vector2(65f, 77f), Well = new Vector2(138f, 68f), CourtTree = new Vector2(125f, 67f);
        public const float PondRadius = 17f;
        public static readonly Vector4 Graves = new Vector4(46f, 20f, 82f, 42f), Glass = new Vector4(108f, 6f, 136f, 18f), Carriage = new Vector4(170f, 88f, 186f, 104f), Orchard = new Vector4(142f, 130f, 190f, 160f);
        public static readonly Vector2[] Yews = { new Vector2(125.5f, 108f), new Vector2(125.5f, 116f), new Vector2(125.5f, 124f), new Vector2(125.5f, 133f), new Vector2(125.5f, 141f), new Vector2(125.5f, 149f), new Vector2(125.5f, 156f), new Vector2(138.5f, 108f), new Vector2(138.5f, 116f), new Vector2(138.5f, 124f), new Vector2(138.5f, 133f), new Vector2(138.5f, 141f), new Vector2(138.5f, 149f), new Vector2(138.5f, 156f) };
        public static readonly Vector2[] Cages = { new Vector2(171f, 111f), new Vector2(178f, 113f), new Vector2(184f, 110f) };
        public static readonly (Vector2 at, string mesh)[] Huts = { (new Vector2(14f, 49f), "Reborn_House_A"), (new Vector2(30f, 59f), "Reborn_House_B"), (new Vector2(14f, 69f), "Reborn_House_C"), (new Vector2(30f, 79f), "Reborn_House_A"), (new Vector2(14f, 89f), "Reborn_House_B") };
        public static readonly Vector2 WalkFront = new Vector2(132f, 160f), WalkYard = new Vector2(132f, 130f);
    }
}
