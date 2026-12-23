using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn town on the south bank, a short walk past the Ford: a walled rectangle of seamless iron
    /// under the southern mountains. One great gate faces the road from the Ford, a small back gate opens
    /// east toward the Moss Lantern Glade. Inside: houses with ember slit windows, the longhall, two watch
    /// towers, cages, the architect mast (they built round it), the Quiet Stone in an iron-plated square,
    /// and at the back, where the ground rises into a hill, plain stone stairs going down to a shut door:
    /// the first dungeon, for later. Reborn walk the whole bank, some with a bound skeleton at heel, and
    /// skeletons wander on their own. Levels 3 (outside) to 5 (the Stair Keeper; Bruce 12-14).
    ///
    /// Art: Art/Blender/reborn.py -> Art/Reborn.fbx. Every piece falls back to blocks if the FBX is missing.
    /// Server side: GameServer.Reborn.cs; enemies and loot: ContentTables.Reborn.cs.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string RebornFbx = "Assets/WaterRoad/Art/Reborn.fbx";

        // The town's walled rectangle (world x/z). North (+z) faces the river.
        const float RbX0 = 706f, RbX1 = 834f, RbZ0 = 160f, RbZ1 = 266f;
        static Vector2 RbCentre => new Vector2((RbX0 + RbX1) / 2f, (RbZ0 + RbZ1) / 2f);
        public static readonly Vector2 QuietStone = new Vector2(770f, 224f);
        const float GateX = 770f, GateHalf = 6.4f;              // the great gate in the north wall
        const float BackGateZ = 196f, BackGateHalf = 4.4f;      // the back gate in the east wall
        // The hill at the back and the stairs into it (the stairs run down to the south).
        public static readonly Vector2 RbHill = new Vector2(793f, 165f);
        const float RbHillR = 24f, RbHillH = 10f;
        public static readonly Vector2 StairTop = new Vector2(793f, 192f);
        const int StairSteps = 14; const float StairRise = 0.28f, StairRun = 0.55f, StairHalf = 2.4f;
        static float StairLength => StairSteps * StairRun + 1.8f;   // steps and the landing

        /// <summary>The ground the town stands on (before the hill): the raw ground at its middle.</summary>
        static float RebornBase => Mathf.Max(WorldLayout.WaterLevel + 1.5f, RawGround(RbCentre.x, RbCentre.y));

        static float RebornRectDistance(float x, float z)
        {
            float dx = Mathf.Max(RbX0 - x, 0f, x - RbX1), dz = Mathf.Max(RbZ0 - z, 0f, z - RbZ1);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static void RebornExclusions()
        {
            // Keep trees and scatter out of the walls (and a margin round them), and off the road to the gate.
            for (float x = RbX0 + 8f; x <= RbX1 - 8f; x += 18f)
                for (float z = RbZ0 + 8f; z <= RbZ1 - 4f; z += 18f)
                    exclusions.Add((new Vector2(x, z), 17f));
            for (float z = RbZ1; z < RbZ1 + 36f; z += 8f) exclusions.Add((new Vector2(GateX, z), 9f));
            exclusions.Add((new Vector2(RbX1 + 8f, BackGateZ), 9f));
        }

        static void RebornFlatten(ref float h, float x, float z)
        {
            float d = RebornRectDistance(x, z);
            if (d < 26f)
            {
                float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 26f, d));
                h = Mathf.Lerp(h, RebornBase, w);
            }
            // The hill at the back.
            float hd = Vector2.Distance(new Vector2(x, z), RbHill);
            if (hd < RbHillR)
            {
                float k = 1f - (hd / RbHillR) * (hd / RbHillR);
                h += RbHillH * k * k;
            }
            // The stair cut: under the stairs and their stone banks the ground goes down with the steps.
            float along = StairTop.y - z;
            if (Mathf.Abs(x - StairTop.x) < StairHalf && along > -1f && along < StairLength + 0.6f)
            {
                float steps = Mathf.Clamp(along / StairRun, 0f, StairSteps);
                h = Mathf.Min(h, RebornBase - steps * StairRise - 0.7f);
            }
        }

        /// <summary>Bare trodden ground inside the walls and on the road to the gate (the ground paint uses it like a path).</summary>
        static float RebornPath(float x, float z)
        {
            float d = RebornRectDistance(x, z);
            float inside = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 3f, d));
            // Not quite all of it: ash and dust with a few tired patches between the houses.
            float patch = Mathf.PerlinNoise(x * 0.07f + 41f, z * 0.07f + 13f);
            inside *= Mathf.Lerp(0.75f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.4f, patch)));
            float road = 0f;
            if (z > RbZ1 - 2f && z < RbZ1 + 40f)
                road = (1f - Mathf.InverseLerp(2f, 4f, Mathf.Abs(x - GateX - Mathf.Sin(z * 0.08f) * 1.5f))) * (1f - Mathf.InverseLerp(RbZ1 + 25f, RbZ1 + 40f, z));
            return Mathf.Max(inside, road * 0.9f);
        }

        // ---------------------------------------------------------------- Build

        static void BuildRebornTown(Terrain terrain)
        {
            var root = new GameObject("Reborn Town").transform;
            var spawners = GameObject.Find("Spawners")?.transform ?? root;
            Material iron = Mat("Reborn Iron", Hex(0x3E3B40), 0.45f);
            // The palette's ember (EnsureArtPalette sets its deep red glow); Emissive() would reset it.
            Material ember = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Reborn Ember.mat") ?? Emissive("Reborn Ember", Hex(0xE0402A), 3f);
            Material purple = Mat("Reborn Purple", Hex(0x4A2A5C), 0.05f), stone = Mat("Stone", StoneGrey, 0.15f);

            GameObject Piece(string mesh, Transform parent, Vector3 pos, float yaw, bool meshCollider, Vector3 blockSize)
            {
                var go = ArtPiece(RebornFbx, mesh, parent);
                if (go == null)
                {
                    go = Part(parent, PrimitiveType.Cube, Vector3.zero, blockSize, iron);
                    go.transform.localPosition = Vector3.zero;
                    go.name = mesh + " (block)";
                    pos += Vector3.up * blockSize.y / 2f;
                    meshCollider = false;
                }
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                var mf = go.GetComponent<MeshFilter>();
                if (meshCollider && mf != null) go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                else if (mf != null)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size;
                }
                go.isStatic = true;
                return go;
            }
            Vector3 At(float x, float z) => Ground(terrain, new Vector2(x, z));
            float Face(Vector2 from, Vector2 to) { Vector2 d = to - from; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
            // A marker on its own child: putting it on the group and moving it would carry every piece with it.
            void Marker(Transform parent, string id, string name, float radius, Vector3 at)
            {
                var m = new GameObject("Marker " + id);
                m.transform.SetParent(parent, false);
                m.transform.position = at;
                AddWorldMarker(m, id, name, radius);
            }

            // ---- The fence: plates and posts round the rectangle, open at the two gates and where the hill rises ----
            var fence = new GameObject("Reborn Fence").transform; fence.SetParent(root);
            void Side(Vector2 a, Vector2 b, System.Func<Vector2, bool> open)
            {
                Vector2 dir = (b - a).normalized;
                float len = Vector2.Distance(a, b);
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 6f));
                float seg = len / n;
                Quaternion rot = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)) * Quaternion.Euler(0, -90f, 0);
                for (int i = 0; i < n; i++)
                {
                    Vector2 m = a + dir * (seg * (i + 0.5f));
                    Vector2 joint = a + dir * (seg * i);
                    if (!open(joint) && terrain.SampleHeight(new Vector3(joint.x, 0, joint.y)) < RebornBase + 1.0f)
                        Piece("Reborn_Post", fence, At(joint.x, joint.y), 0f, false, new Vector3(1.1f, 5.6f, 1.1f));
                    if (open(m) || terrain.SampleHeight(new Vector3(m.x, 0, m.y)) > RebornBase + 1.0f) continue;   // the gates; the hill closes the back
                    var p = Piece("Reborn_Wall", fence, At(m.x, m.y), 0f, false, new Vector3(seg, 4.6f, 0.4f));
                    p.transform.rotation = rot;
                    p.transform.localScale = new Vector3(seg / 6f, 1f, 1f);
                }
            }
            Vector2 sw = new Vector2(RbX0, RbZ0), se = new Vector2(RbX1, RbZ0), ne = new Vector2(RbX1, RbZ1), nw = new Vector2(RbX0, RbZ1);
            Side(nw, new Vector2(GateX - GateHalf, RbZ1), q => false);           // the north wall, either side of the great gate
            Side(new Vector2(GateX + GateHalf, RbZ1), ne, q => false);
            Side(se, new Vector2(RbX1, BackGateZ - BackGateHalf), q => false);   // the east wall, either side of the back gate
            Side(new Vector2(RbX1, BackGateZ + BackGateHalf), ne, q => false);
            Side(sw, se, q => false);
            Side(sw, nw, q => false);

            // ---- The great gate (north) and the back gate (east) ----
            var gate = new GameObject("Reborn Gate").transform; gate.SetParent(root);
            Vector3 gp = At(GateX, RbZ1);
            Piece("Reborn_GateFrame", gate, gp, 0f, true, new Vector3(12.8f, 9f, 2.8f));
            Leaves(gate, gp, 0f, 4f, "Reborn_GateLeaf", 72f, 14f, new Vector3(4f, 7f, 0.35f));
            Marker(gate, "curio_reborn_gate", "the Reborn gate", 9f, gp + Vector3.forward * 4f);
            var back = new GameObject("Reborn Back Gate").transform; back.SetParent(root);
            Vector3 bp = At(RbX1, BackGateZ);
            Piece("Reborn_BackGate", back, bp, 90f, true, new Vector3(8.8f, 6.5f, 2.8f));
            Leaves(back, bp, 90f, 2f, "Reborn_BackLeaf", 40f, 0f, new Vector3(2f, 4.8f, 0.35f));

            void Leaves(Transform parent, Vector3 at, float yaw, float half, string mesh, float openLeft, float openRight, Vector3 block)
            {
                // Each leaf hangs on the inside face of a pylon and swings inward (to the town's side).
                Mesh lm = ArtMesh(RebornFbx, mesh);
                float sgn = lm != null && lm.bounds.center.x < 0f ? -1f : 1f;   // which way the leaf runs from its hinge after import
                Quaternion f = Quaternion.Euler(0, yaw, 0);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 hinge = at + f * new Vector3(s * half, 0, 0);
                    float open = s < 0 ? openLeft : openRight;
                    // Closed, the left leaf runs +x from its hinge and the right one -x; opening turns each toward -z (inside).
                    float baseYaw = yaw + (s < 0 ? (sgn > 0 ? 0f : 180f) : (sgn > 0 ? 180f : 0f));
                    float swing = s < 0 ? open : -open;
                    var leaf = Piece(mesh, parent, hinge, baseYaw + swing, false, block);
                    leaf.name = mesh + (s < 0 ? " L" : " R");
                }
            }

            // ---- Inside: the square and the Quiet Stone ----
            var town = new GameObject("Reborn Buildings").transform; town.SetParent(root);
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    if (i == 0 && j == 0) continue;
                    var plate = Piece("Reborn_Plate", town, At(QuietStone.x + i * 3.2f, QuietStone.y + j * 3.2f) - Vector3.up * 0.04f, 0f, false, new Vector3(3.2f, 0.16f, 3.2f));
                    Object.DestroyImmediate(plate.GetComponent<Collider>());
                }
            BuildQuietStone(terrain, root, ember);
            foreach (var c in new[] { new Vector2(-8.5f, -8.5f), new Vector2(8.5f, -8.5f), new Vector2(-8.5f, 8.5f), new Vector2(8.5f, 8.5f) })
                Brazier(town, At(QuietStone.x + c.x, QuietStone.y + c.y));

            // ---- Houses round the square, doors to the stone; the hall at the back; the towers ----
            (string mesh, float x, float z)[] houses =
            {
                ("Reborn_House_A", 720f, 252f), ("Reborn_House_B", 719f, 233f), ("Reborn_House_C", 722f, 214f),
                ("Reborn_House_C", 739f, 247f), ("Reborn_House_A", 740f, 228f), ("Reborn_House_B", 735f, 175f),
                ("Reborn_House_B", 821f, 252f), ("Reborn_House_A", 822f, 232f), ("Reborn_House_C", 804f, 247f),
                ("Reborn_House_A", 806f, 226f), ("Reborn_House_C", 820f, 212f), ("Reborn_House_A", 718f, 192f),
            };
            foreach (var hs in houses)
            {
                Vector2 hp = new Vector2(hs.x, hs.z);
                Piece(hs.mesh, town, At(hs.x, hs.z) - Vector3.up * 0.1f, Face(hp, QuietStone), true, new Vector3(5f, 3.5f, 4f));
                exclusions.Add((hp, 4f));
            }
            Vector2 hall = new Vector2(752f, 196f);
            Piece("Reborn_Hall", town, At(hall.x, hall.y) - Vector3.up * 0.1f, 0f, true, new Vector3(12f, 6f, 7f));
            Piece("Reborn_Tower", town, At(757f, 257f), 0f, true, new Vector3(3.4f, 10f, 3.4f));
            Piece("Reborn_Tower", town, At(826f, 168f), 220f, true, new Vector3(3.4f, 10f, 3.4f));
            foreach (var bn in new[] { new Vector2(763f, 261f), new Vector2(777f, 261f), new Vector2(744f, 202f), new Vector2(760f, 202f) })
                Piece("Reborn_Banner", town, At(bn.x, bn.y), 0f, false, new Vector3(0.2f, 5.5f, 0.2f));

            // ---- Behind the hall: the cages ----
            var cages = new GameObject("Reborn Cages").transform; cages.SetParent(root);
            Vector2[] cagesAt = { new Vector2(744f, 182f), new Vector2(750f, 178f), new Vector2(757f, 181f) };
            for (int i = 0; i < cagesAt.Length; i++)
                Piece("Reborn_Cage", cages, At(cagesAt[i].x, cagesAt[i].y), 30f + i * 65f, false, new Vector3(0.3f, 4.2f, 0.3f));
            Material boneMat = Mat("Bone", Hex(0xDDD6C4), 0.1f);
            for (int k = 0; k < 7; k++)   // the sorted heap in the nearest cage
                Part(cages, PrimitiveType.Capsule, At(cagesAt[0].x, cagesAt[0].y) + Quaternion.Euler(0, 30f, 0) * new Vector3(1.45f, 1.48f + k * 0.03f, 0) + new Vector3(Mathf.Sin(k) * 0.2f, 0, Mathf.Cos(k * 1.7f) * 0.2f),
                    new Vector3(0.06f, 0.18f - k * 0.015f, 0.06f), boneMat).transform.rotation = Quaternion.Euler(90f, k * 37f, 0);
            Marker(cages, "curio_reborn_cages", "the cages", 7f, At(cagesAt[1].x, cagesAt[1].y));

            // A stretch of fence anyone can put a hand on: seamless iron.
            AddWorldMarker(new GameObject("Marker Reborn iron"), "curio_reborn_iron", "the Reborn fence", 5f).transform.position = At(RbX0 + 1.5f, 236f);

            // ---- The stairs into the hill ----
            var stair = new GameObject("Reborn Stairs").transform; stair.SetParent(root);
            Vector3 top = new Vector3(StairTop.x, RebornBase, StairTop.y);
            // The stairs run down along the mesh's length; turn them so they go south into the hill whichever way the import faced them.
            Mesh sm = ArtMesh(RebornFbx, "Reborn_Stairs");
            Piece("Reborn_Stairs", stair, top, sm != null && sm.bounds.center.z > 0f ? 180f : 0f, true, new Vector3(2.6f, 0.4f, 9f));
            var door = new GameObject("Reborn Stair Door");
            door.transform.SetParent(stair, false);
            door.transform.position = top + new Vector3(0, -StairSteps * StairRise, -(StairLength + 0.6f));
            // Bruce 12-16: followers stuck on stairs. A NavMesh link from the top to the landing by the door,
            // in case the baked steps don't join up.
            StairLink(stair, "Reborn Stairs Link", top + new Vector3(0, 0, 1.5f), door.transform.position + new Vector3(0, 0, 1.4f), 2.4f);
            var dl = new GameObject("Stair Glow").AddComponent<Light>();
            dl.transform.SetParent(door.transform, false);
            dl.transform.localPosition = new Vector3(0, 1.6f, 1.2f);
            dl.type = LightType.Point; dl.color = Hex(0xE0402A); dl.range = 6f; dl.intensity = 1.2f; dl.shadows = LightShadows.None;
            Marker(stair, "curio_reborn_stair", "the stairs in the hill", 7f, top + new Vector3(0, 0, -3f));
            Brazier(stair, At(StairTop.x - 5.6f, StairTop.y + 1.5f));
            Brazier(stair, At(StairTop.x + 5.6f, StairTop.y + 1.5f));
            Piece("Reborn_Banner", stair, At(StairTop.x - 5.4f, StairTop.y - 2f), 90f, false, new Vector3(0.2f, 5.5f, 0.2f));
            Piece("Reborn_Banner", stair, At(StairTop.x + 5.4f, StairTop.y - 2f), -90f, false, new Vector3(0.2f, 5.5f, 0.2f));
            exclusions.Add((StairTop + new Vector2(0, -4f), 8f));

            // ---- The mood: darker, colder, a little red, inside the walls and a margin round them ----
            {
                var vgo = new GameObject("Reborn Mood");
                vgo.transform.SetParent(root);
                vgo.transform.position = new Vector3(RbCentre.x, RebornBase + 20f, RbCentre.y);
                var box = vgo.AddComponent<BoxCollider>();
                box.isTrigger = true; box.size = new Vector3(RbX1 - RbX0 + 10f, 60f, RbZ1 - RbZ0 + 10f);
                vgo.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                var vol = vgo.AddComponent<Volume>();
                vol.isGlobal = false; vol.blendDistance = 30f; vol.priority = 13; vol.weight = 1f;
                vol.sharedProfile = MoodProfile("Reborn", -0.4f, new Color(1f, 0.86f, 0.86f), 0.4f, -30f);
            }

            RebornSpawners(spawners, terrain);
            Debug.Log($"[WaterRoad] reborn town: {houses.Length} houses, the hall, two towers, the Quiet Stone, the stairs (base {RebornBase:0.0} m)");
        }

        static void Brazier(Transform parent, Vector3 at)
        {
            var go = ArtPiece(RebornFbx, "Reborn_Brazier", parent);
            if (go == null) { go = Part(parent, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.9f, 0.7f, 0.9f), Emissive("Reborn Ember", Hex(0xE0402A), 3f)); }
            go.transform.position = at;
            go.AddComponent<CapsuleCollider>().radius = 0.6f;
            go.isStatic = true;
            var l = new GameObject("Ember Light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 1.9f, 0);
            l.type = LightType.Point; l.color = Hex(0xE85A3A); l.range = 9f; l.intensity = 1.6f; l.shadows = LightShadows.None;
        }

        /// <summary>The Quiet Stone: a monolith like the others, held by the Reborn, its glyphs burning red.</summary>
        static void BuildQuietStone(Terrain terrain, Transform root, Material ember)
        {
            Vector3 p = Ground(terrain, QuietStone);
            var go = new GameObject("Monolith 7 (Quiet)");
            go.transform.SetParent(root);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 180f, 0));
            var mono = go.AddComponent<Monolith>();
            mono.id = WaterRoad.Server.GameServer.RebornStoneId; mono.displayName = "the Quiet Stone"; mono.biome = "forest";
            mono.held = true; mono.heldBy = "the Reborn";
            Material basalt = Mat("Basalt", Basalt, 0.55f);
            var art = MonolithArt();
            if (art.body != null)
            {
                var body = MeshPart(go.transform, "Body", art.body, basalt, ember);
                body.AddComponent<MeshCollider>().sharedMesh = art.body;
                body.isStatic = true;
                var crown = MeshPart(go.transform, "Crown", art.crown, basalt, ember);
                crown.AddComponent<MonolithCrown>();
            }
            else BlockMonolith(go.transform, basalt, ember);
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 5f, 0);
            l.type = LightType.Point; l.color = Hex(0xE0402A); l.range = 11f; l.intensity = 1.6f;
            AddWorldMarker(go, "curio_quiet_stone", "the Quiet Stone", 10f);
        }

        // ---------------------------------------------------------------- Who walks the bank

        /// <summary>A Reborn penitent stands at this post instead, this often.</summary>
        static void Rare(Transform root, string post, float chance)
        {
            foreach (NpcSpawner s in root.GetComponentsInChildren<NpcSpawner>(true))
                if (s.name == post) { s.rareEnemyId = "reborn_penitent"; s.rareChance = chance; return; }
            Debug.LogWarning($"[WaterRoad] no Reborn post '{post}'");
        }

        static void RebornSpawners(Transform root, Terrain terrain)
        {
            NpcSpawner R(string name, string enemy, float x, float z, int minL, int maxL, int count, float radius,
                string camp = null, float pets = 0f, string nameOverride = null, float respawn = 120f)
            {
                var s = Spawner(root, terrain, name, enemy, x, z - WorldLayout.RiverZ(x), minL, maxL, count, radius, camp != null, camp, nameOverride, respawn);
                if (pets > 0f) { s.petEnemyId = "bound_skeleton"; s.petChance = pets; s.petMinLevel = 4; }
                return s;
            }

            // Spread out (Bruce 12-14, the dungeon rule): with no crowd control yet, never more than about two
            // on a player at once. So every spot holds one Reborn (or a linked pair), spots stand 16 m or more
            // apart, and they mostly stand their ground (small radius) instead of drifting into each other.
            // Outside the walls (levels 3 and 4): the road from the Ford, the gate, the woods round the town.
            // The Ford Bridge's south end (Bruce 12-20): two guards, levels 3 and 4, one each side of the road just
            // off the ramp, standing their post. Linked, so pulling one brings the other.
            float bz = WorldLayout.RiverZ(Wilds.FordX) - 28f;
            R("Reborn Bridge Guard", "reborn_acolyte", Wilds.FordX - 5f, bz, 3, 3, 1, 0.8f, "reborn_bridge").wander = 0f;
            R("Reborn Bridge Guard 2", "reborn_acolyte", Wilds.FordX + 5f, bz, 4, 4, 1, 0.8f, "reborn_bridge").wander = 0f;
            R("Reborn Ford Watch", "reborn_acolyte", 596f, 342f, 3, 3, 1, 2f);
            R("Reborn Ford Watch 2", "reborn_acolyte", 614f, 352f, 3, 3, 1, 2f);
            R("Reborn Road", "reborn_acolyte", 690f, 306f, 3, 4, 1, 3f, null, 0.35f);
            R("Reborn Road 2", "reborn_acolyte", 712f, 294f, 3, 4, 1, 3f);
            R("Reborn Gate Guard", "reborn_acolyte", GateX - 8f, RbZ1 + 8f, 4, 4, 1, 1.5f, "reborn_gate");
            R("Reborn Gate Warden", "reborn_warden", GateX + 8f, RbZ1 + 8f, 5, 5, 1, 1.5f, "reborn_gate");
            R("Reborn West Adepts", "reborn_adept", 686f, 228f, 4, 5, 1, 3f);
            R("Reborn West Adepts 2", "reborn_adept", 690f, 200f, 4, 5, 1, 3f);
            R("Reborn East Woods", "reborn_acolyte", 852f, 308f, 4, 4, 1, 3f, null, 0.4f);
            R("Reborn East Woods 2", "reborn_acolyte", 872f, 290f, 4, 4, 1, 3f);
            R("Reborn Back Gate", "reborn_acolyte", RbX1 + 9f, BackGateZ + 2f, 4, 5, 1, 1.5f, null, 0.5f);

            // Inside (levels 4 and 5): the square, the houses, the hall. Bruce 12-14: the whole town is 3 to 5,
            // so the dungeon under it (6 to 9) is the next step up.
            R("Reborn Square", "reborn_warden", QuietStone.x - 8f, QuietStone.y - 8f, 5, 5, 1, 1.5f, null, 0.3f);
            R("Reborn Square Adepts", "reborn_adept", QuietStone.x + 8f, QuietStone.y + 8f, 5, 5, 1, 1.5f);
            R("Reborn West Houses", "reborn_acolyte", 728f, 250f, 4, 5, 1, 2f, null, 0.5f);
            R("Reborn West Houses 2", "reborn_acolyte", 730f, 222f, 4, 5, 1, 2f);
            R("Reborn East Houses", "reborn_acolyte", 812f, 252f, 4, 5, 1, 2f, null, 0.5f);
            R("Reborn East Adept", "reborn_adept", 812f, 214f, 4, 5, 1, 2f);
            R("Reborn Hall", "reborn_warden", 744f, 187f, 5, 5, 1, 1.5f, "reborn_hall", 0.3f);
            R("Reborn Hall 2", "reborn_warden", 760f, 187f, 5, 5, 1, 1.5f, "reborn_hall");

            // The stairs (level 5): the Keeper never leaves the top step; one warden with him.
            R("Stair Keeper", "reborn_keeper", StairTop.x, StairTop.y + 3f, 5, 5, 1, 1f, "reborn_stair", 0f, WaterRoad.Server.GameServer.StairKeeper, 600f);
            R("Stair Wardens", "reborn_warden", StairTop.x, StairTop.y + 7f, 5, 5, 1, 1.5f, "reborn_stair");

            // Near the hill, now and then, one of them is bound in rope (Bruce 12-23): about one in the town at a time.
            foreach (string post in new[] { "Reborn Back Gate", "Reborn West Houses 2", "Reborn East Houses", "Reborn East Adept", "Reborn West Adepts 2" })
                Rare(root, post, 0.2f);

            // Skeletons wandering the bank on their own (levels 3 to 5), thicker toward the town.
            R("Skeletons Ford", "skeleton", 622f, 382f, 3, 3, 2, 18f);
            R("Skeletons Hollow", "skeleton", 668f, 318f, 3, 4, 2, 16f);
            R("Skeletons Bank", "skeleton", 760f, 392f, 3, 4, 2, 22f);
            R("Skeletons Road", "skeleton", 735f, 290f, 4, 4, 2, 14f);
            R("Skeletons East", "skeleton", 860f, 360f, 4, 5, 2, 20f);
            R("Skeletons Mountain West", "skeleton", 680f, 160f, 4, 5, 2, 14f);
            R("Skeletons Mountain East", "skeleton", 856f, 160f, 5, 5, 2, 10f);
            R("Skeletons Inside", "skeleton", 733f, 168f, 5, 5, 1, 4f);
            R("Skeletons Inside 2", "skeleton", 820f, 178f, 5, 5, 1, 4f);

            // Say so if two Reborn spots ended up close enough to pull together.
            var spots = root.GetComponentsInChildren<NpcSpawner>().Where(sp => sp.enemyId.StartsWith("reborn_")).ToList();
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                {
                    Vector3 a = spots[i].transform.position, b = spots[j].transform.position; a.y = b.y = 0;
                    if (Vector3.Distance(a, b) < 15.5f && (string.IsNullOrEmpty(spots[i].campId) || spots[i].campId != spots[j].campId))
                        Debug.LogWarning($"[WaterRoad] reborn spots too close: {spots[i].name} / {spots[j].name} ({Vector3.Distance(a, b):F0} m)");
                }
        }
    }
}
