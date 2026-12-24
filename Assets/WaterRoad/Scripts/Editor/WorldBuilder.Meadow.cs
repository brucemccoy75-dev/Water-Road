using System.Collections.Generic;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Waking Meadow (Bruce 12-22): the first area is one rolling, open rectangle of grass from the great
    /// wall in the west to the woods (Wilds.MeadowEnd), and from the north wall down to the river, with the
    /// Waking Stone and Ruth's camp at its river side. The shape is Wilds.Meadow, the roll Relief.MeadowRoll,
    /// the grass is painted with the rest of the ground; here is what stands and lives in it: a few lone trees
    /// and boulders, a skirt of bushes and young trees along the wood, herds kept to their own kind, and a wolf
    /// pack that walks between the woods and the grass.
    /// </summary>
    public static partial class WorldBuilder
    {
        /// <summary>True where the meadow takes a tree, fern or stump the woods would have planted: all of them out in
        /// the grass, ever fewer toward the woods, in clumps so the edge is ragged.</summary>
        static bool MeadowCuts(float x, float z)
        {
            float m = Wilds.Meadow(x, z);
            if (m <= 0.02f) return false;
            if (FromRaidBrush(x, z) < 12f) return false;   // the thicket Wendz hauls you into stays: one small copse by the bank path
            float clump = Mathf.PerlinNoise(x * 0.06f + 143f, z * 0.06f + 29f) - 0.5f;
            float cut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.7f, m + clump * 0.5f));
            return m > 0.9f || Hash(x, z, 11) < cut;
        }

        /// <summary>Metres from the brush east of the Waking Stone where you watch the raid (Cutscene/RaidScene.cs).</summary>
        static float FromRaidBrush(float x, float z)
        {
            Vector3 stone = MonolithSpot(0);
            return Vector2.Distance(new Vector2(x, z), new Vector2(stone.x, stone.z) + Cutscenes.RaidScene.Hide);
        }

        /// <summary>0 on the ground the raid is watched across (stone to brush), 1 well off it: the meadow's knolls keep
        /// out of that view, and the brush stays at the height the cutscene was shot from.</summary>
        static float OffRaidView(float x, float z)
        {
            Vector3 stone = MonolithSpot(0);
            var a = new Vector2(stone.x, stone.z);
            SegT(a, a + Cutscenes.RaidScene.Hide, new Vector2(x, z), out float d);
            return SS(12f, 34f, d);
        }

        /// <summary>The importer's coarse mesh LODs drop the leaf cards: nobody sees it deep in a wood, but a lone tree on
        /// open grass stood there bare from 40 m. These few keep the full mesh at any distance.</summary>
        static void Leafy(GameObject tree)
        {
            foreach (MeshRenderer r in tree.GetComponentsInChildren<MeshRenderer>())
            {
                r.forceMeshLod = 0;
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        static void DressMeadow(Terrain terrain, WoodKit kit)
        {
            var root = new GameObject("Meadow").transform;
            var rng = new System.Random(Seed + 1222);   // its own dice: nothing else in the valley moves
            float R() => (float)rng.NextDouble();
            float x0 = WorldLayout.WallInset + 4f, z1 = WorldLayout.SizeZ - WorldLayout.WallInset - 4f;
            float Steep(Vector2 q) => terrain.terrainData.GetSteepness(q.x / WorldLayout.SizeX, q.y / WorldLayout.SizeZ);
            bool Clear(Vector2 q, float trail) =>
                !Excluded(q.x, q.y) && PathWeight(q.x, q.y) < 0.03f && Wilds.TrailDistance(q.x, q.y) > trail && WorldLayout.ShoreDistance(q.x, q.y) > 24f && Steep(q) < 24f;
            Vector2 Any() { float x = Mathf.Lerp(x0, Wilds.MeadowMaxX, R()); float zr = WorldLayout.RiverZ(x) + 20f; return new Vector2(x, Mathf.Lerp(zr, z1, R())); }
            int trees = 0, boulders = 0, skirt = 0;

            // Lone broadleaf trees, far apart: shade to steer by, never a wood.
            var lone = new List<Vector2>();
            for (int tries = 0; tries < 600 && lone.Count < 9; tries++)
            {
                Vector2 q = Any();
                float yaw = R() * 360f, sc = 1.1f + R() * 0.35f;
                int which = rng.Next(kit.broad.Count);
                if (Wilds.Meadow(q.x, q.y) < 0.95f || !Clear(q, 6f)) continue;
                bool close = false;
                foreach (Vector2 o in lone) if ((o - q).sqrMagnitude < 38f * 38f) close = true;
                if (close) continue;
                lone.Add(q);
                Leafy(Place(kit.broad[which], root, Ground(terrain, q) - Vector3.up * 0.15f, yaw, sc));
                trees++;
            }

            // Boulders in twos and threes, a bush against some of them.
            for (int tries = 0; tries < 200 && kit.rocks != null && boulders < 18; tries++)
            {
                Vector2 c = Any();
                if (Wilds.Meadow(c.x, c.y) < 0.9f || !Clear(c, 6f)) continue;
                int n = 2 + rng.Next(2);
                for (int k = 0; k < n; k++)
                {
                    float a = R() * Mathf.PI * 2f, d = k == 0 ? 0f : 1.4f + R() * 1.6f, sc = 0.6f + R() * 0.9f;
                    Vector2 q = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    Place(Pick(kit.rocks, rng), root, Ground(terrain, q) - Vector3.up * (0.2f + sc * 0.25f), R() * 360f, sc);
                    boulders++;
                }
                if (kit.bush != null && R() < 0.6f)
                {
                    Vector2 q = c + new Vector2(R() - 0.5f, R() - 0.5f) * 5f;
                    Place(Pick(kit.bush, rng), root, Ground(terrain, q) - Vector3.up * 0.1f, R() * 360f, 0.7f + R() * 0.4f);
                }
            }

            // The skirt of the wood: bushes and half-grown trees where the grass meets it, so it is an edge and not a wall.
            List<GameObject> bushes = Or(kit.bush, kit.fern);
            for (float x = Wilds.MeadowEnd - 60f; x < Wilds.MeadowMaxX; x += 4f)
                for (float z = WorldLayout.RiverZ(x) + 26f; z < z1; z += 4f)
                {
                    var q = new Vector2(x + R() * 4f, z + R() * 4f);
                    float roll = R(), yaw = R() * 360f, sc = R();
                    int bush = rng.Next(bushes.Count), young = rng.Next(kit.broad.Count);
                    float m = Wilds.Meadow(q.x, q.y);
                    if (m < 0.12f || m > 0.85f || !Clear(q, 4.5f)) continue;
                    float edge = 4f * m * (1f - m);
                    if (roll < 0.2f * edge) Place(bushes[bush], root, Ground(terrain, q) - Vector3.up * 0.1f, yaw, 0.65f + sc * 0.6f);
                    else if (roll > 1f - 0.05f * edge) Leafy(Place(kit.broad[young], root, Ground(terrain, q) - Vector3.up * 0.1f, yaw, 0.45f + sc * 0.25f));
                    else continue;
                    skirt++;
                }
            Debug.Log($"[WaterRoad] meadow: {trees} lone trees, {boulders} boulders, {skirt} bushes and young trees along the wood");
        }

        /// <summary>Who lives in the meadow. Each kind keeps to its own ground, about 40 m or more from the next
        /// (Bruce 12-13), clear of the Waking Stone's calm. All of it is a newcomer's fight: low, alone, no running off.</summary>
        static void MeadowSpawners(Transform root, Terrain terrain)
        {
            NpcSpawner Herd(string name, string enemy, float x, float z, int minL, int maxL, int count, float radius, float respawn = 90f)
            {
                var s = Spawner(root, terrain, name, enemy, x, z - WorldLayout.RiverZ(x), minL, maxL, count, radius, false, null, null, respawn);
                s.calm = true;
                s.peaceful = true;   // one fight at a time: a second boar wandering in killed a level 1 in testing (12-22)
                return s;
            }
            // Three times as many as at first (Bruce 12-23): eighteen herds, each kind still on its own ground. The two by
            // the stone (Boars Near A and B) stay small and calm: that is where a level 1 learns.
            Herd("Boars Near A", "feral_boar", 200, 512, 1, 1, 3, 10);
            Herd("Boars Near B", "feral_boar", 150, 566, 1, 1, 4, 12);
            Herd("Boars Near C", "feral_boar", 266, 524, 1, 2, 5, 14);
            Herd("Boars Near D", "feral_boar", 300, 636, 1, 2, 5, 14);
            Herd("Boars Near E", "feral_boar", 118, 634, 1, 2, 5, 14);
            Herd("Boars Near F", "feral_boar", 318, 576, 2, 2, 4, 12);
            Herd("Deer Near A", "deer", 214, 562, 1, 1, 6, 15, 60f);   // these two are Ruth's hunt (they were made at runtime until 12-22)
            Herd("Deer Near B", "deer", 165, 640, 1, 1, 6, 15, 60f);
            Herd("Deer Near C", "deer", 270, 652, 1, 2, 5, 15, 60f);
            Herd("Deer Near D", "deer", 312, 530, 1, 2, 5, 14, 60f);
            Herd("Deer Near E", "deer", 122, 536, 1, 1, 4, 13, 60f);
            Herd("Rabbits Near A", "rabbit", 240, 488, 1, 2, 5, 13);
            Herd("Rabbits Near B", "rabbit", 208, 614, 1, 2, 5, 13);
            Herd("Rabbits Near C", "rabbit", 256, 588, 1, 2, 5, 13);
            Herd("Rabbits Near D", "rabbit", 296, 488, 1, 2, 5, 12);
            Herd("Rabbits Near E", "rabbit", 112, 580, 1, 1, 4, 12);
            Herd("Rabbits Near F", "rabbit", 236, 664, 1, 2, 5, 12);
            Herd("Rabbits Near G", "rabbit", 150, 604, 1, 1, 4, 11);

            // The pack: out of the woods south of the Stone Ring, across the grass past the herds, round under the
            // north wall and back in among the trees. They hunt what they come near (Npc.Hunt, 24 m) and leave
            // people be unless hit: this is where everyone starts.
            Vector2[] beat =
            {
                new Vector2(332, 548), new Vector2(304, 552), new Vector2(276, 556), new Vector2(244, 540), new Vector2(218, 536),
                new Vector2(190, 552), new Vector2(180, 582), new Vector2(186, 612), new Vector2(200, 640), new Vector2(228, 642),
                new Vector2(236, 614), new Vector2(246, 582), new Vector2(276, 566), new Vector2(306, 560),
            };
            var wolves = Spawner(root, terrain, "Meadow Wolves", "grey_wolf", beat[0].x, beat[0].y - WorldLayout.RiverZ(beat[0].x), 2, 3, 3, 5, true, null, null, 150f);   // one camp: hit one and you fight them all (Bruce 12-23)
            wolves.pack = true;
            wolves.wildHunters = true;
            wolves.patrol = new Vector3[beat.Length];
            for (int i = 0; i < beat.Length; i++) wolves.patrol[i] = Ground(terrain, beat[i]) + Vector3.up * 0.1f;
        }
    }
}
