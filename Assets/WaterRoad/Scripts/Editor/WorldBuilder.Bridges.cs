using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The river can't be swum (Bruce 12-14: deep channel, a current that throws you back to your
    /// bank, World/Water.cs), so it is crossed on bridges: the Ford's plank bridge (the road to the
    /// Reborn town, where the gravel bar used to be), two more into the Plains' far side
    /// (Wilds.PlankBridgeX), and the old log bridge by the Edge. Plank bridges are three metres wide,
    /// railed, on pairs of piles, level across the water with short ramps onto each bank.
    ///
    /// Also here: the deep water's own NavMesh area (Water.NavArea), so land animals and people never
    /// path along the river bed, while the eels still can.
    /// </summary>
    public static partial class WorldBuilder
    {
        const float PlankWidth = 3.2f;

        static void BuildPlankBridges(Terrain terrain, Transform root)
        {
            Material planks = Mat("Bridge Planks", Color.Lerp(Bark, Ochre, 0.35f), 0.08f);
            Material beams = Mat("Bark", Bark, 0.1f);
            foreach (float x in Wilds.PlankBridgeX)
                BuildPlankBridge(terrain, root, x, x == Wilds.FordX ? "The Ford Bridge" : $"Plank Bridge {Mathf.RoundToInt(x)}", planks, beams);
        }

        static void BuildPlankBridge(Terrain terrain, Transform root, float x, string name, Material planks, Material beams)
        {
            var br = new GameObject(name).transform;
            br.SetParent(root);
            // Firm ground a little above the water on each side.
            float south = -16f, north = 16f;
            for (float off = -14f; off > -45f; off -= 0.5f) { south = off; if (terrain.SampleHeight(WorldLayout.OnBank(x, off)) > WorldLayout.WaterLevel + 1.1f) break; }
            for (float off = 14f; off < 45f; off += 0.5f) { north = off; if (terrain.SampleHeight(WorldLayout.OnBank(x, off)) > WorldLayout.WaterLevel + 1.1f) break; }
            south -= 1.5f; north += 1.5f;   // land the ramps on the bank, not its lip
            Vector3 a = WorldLayout.OnBank(x, south), b = WorldLayout.OnBank(x, north);
            a.y = terrain.SampleHeight(a); b.y = terrain.SampleHeight(b);
            float deck = Mathf.Max(a.y, b.y, WorldLayout.WaterLevel + 1.7f) + 0.1f;
            float ramp = Mathf.Clamp((deck - Mathf.Min(a.y, b.y)) * 3.5f, 3f, 7f);   // gentle: under 20 degrees
            Vector3 dir = (b - a); dir.y = 0f; dir.Normalize();
            Vector3 a2 = a + dir * ramp, b2 = b - dir * ramp;
            a2.y = b2.y = deck;
            Vector3[] pts = { a, a2, b2, b };

            for (int s = 0; s < 3; s++)
            {
                Vector3 p0 = pts[s], p1 = pts[s + 1], d = p1 - p0;
                float len = d.magnitude;
                Quaternion rot = Quaternion.LookRotation(d / len);
                Vector3 mid = (p0 + p1) / 2f;
                Vector3 side = rot * Vector3.right;

                // The walking surface: one collider, boards drawn on top in groups (fewer objects).
                var walk = new GameObject("Deck");
                walk.transform.SetParent(br);
                walk.transform.SetPositionAndRotation(mid, rot);
                var bc = walk.AddComponent<BoxCollider>();
                bc.size = new Vector3(PlankWidth, 0.3f, len + 0.3f);
                bc.center = new Vector3(0f, -0.1f, 0f);
                walk.isStatic = true;
                int boards = Mathf.Max(1, Mathf.RoundToInt(len / 1.2f));
                for (int k = 0; k < boards; k++)
                {
                    float t = (k + 0.5f) / boards;
                    var board = Part(br, PrimitiveType.Cube, Vector3.Lerp(p0, p1, t) - Vector3.up * 0.06f,
                        new Vector3(PlankWidth, 0.12f, len / boards - 0.06f), planks);
                    board.transform.rotation = rot * Quaternion.Euler(0f, 0f, (Hash(x, k, s) - 0.5f) * 1.2f);
                    board.transform.localScale = new Vector3(PlankWidth, 0.12f, len / boards - 0.06f);
                }
                // Stringers under the boards.
                for (int k = -1; k <= 1; k += 2)
                {
                    var beam = Part(br, PrimitiveType.Cube, mid + side * k * (PlankWidth * 0.5f - 0.2f) - Vector3.up * 0.3f, Vector3.one, beams);
                    beam.transform.rotation = rot;
                    beam.transform.localScale = new Vector3(0.3f, 0.32f, len + 0.2f);
                }
                // Railings: posts every 2.5 m and a top rail, solid so nobody walks off the side.
                for (int k = -1; k <= 1; k += 2)
                {
                    int posts = Mathf.Max(1, Mathf.RoundToInt(len / 2.5f));
                    for (int q = 0; q <= posts; q++)
                    {
                        if (s == 1 && (q == 0 || q == posts)) continue;   // the ramps already put one there
                        Vector3 pp = Vector3.Lerp(p0, p1, q / (float)posts) + side * k * (PlankWidth * 0.5f - 0.05f);
                        Part(br, PrimitiveType.Cylinder, pp + Vector3.up * 0.55f, new Vector3(0.16f, 0.6f, 0.16f), beams);
                    }
                    var rail = Part(br, PrimitiveType.Cube, mid + side * k * (PlankWidth * 0.5f - 0.05f) + Vector3.up * 1.05f, Vector3.one, beams);
                    rail.transform.rotation = rot;
                    rail.transform.localScale = new Vector3(0.12f, 0.12f, len);
                    var guard = new GameObject("Rail");
                    guard.transform.SetParent(br);
                    guard.transform.SetPositionAndRotation(mid + side * k * (PlankWidth * 0.5f) + Vector3.up * 0.6f, rot);
                    var gc = guard.AddComponent<BoxCollider>();
                    gc.size = new Vector3(0.2f, 1.2f, len);
                    guard.isStatic = true;
                    guard.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                }
            }

            // Piles in pairs every 6 m across the level span, standing on the river bed.
            int bents = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a2, b2) / 6f));
            for (int k = 0; k <= bents; k++)
            {
                Vector3 p = Vector3.Lerp(a2, b2, k / (float)bents);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector3 q = p + Vector3.Cross(Vector3.up, dir) * sgn * (PlankWidth * 0.5f - 0.15f);
                    float g = terrain.SampleHeight(q) - 0.4f;
                    var pile = Part(br, PrimitiveType.Cylinder, new Vector3(q.x, (deck + g) / 2f - 0.2f, q.z), new Vector3(0.38f, (deck - g) / 2f, 0.38f), beams);
                    if (g < WorldLayout.WaterLevel) Solid(pile);
                }
                // A cross-tie under the deck.
                var tie = Part(br, PrimitiveType.Cube, p - Vector3.up * 0.5f, Vector3.one, beams);
                tie.transform.rotation = Quaternion.LookRotation(dir);
                tie.transform.localScale = new Vector3(PlankWidth + 0.3f, 0.22f, 0.25f);
            }
            foreach (Transform t in br.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            if (x != Wilds.FordX)
                AddWorldMarker(new GameObject($"Marker bridge_{Mathf.RoundToInt(x)}"), $"bridge_{Mathf.RoundToInt(x)}", "a plank bridge", 10f).transform.position = WorldLayout.OnBank(x, 0f);
        }

        /// <summary>Deep water gets its own NavMesh area: boxes along the river (turned with it) and over
        /// the Sea, reaching only up to just under the surface, so the banks and the bridges stay walkable.</summary>
        static void AddWaterVolumes(Transform parent)
        {
            var root = new GameObject("Deep Water (NavMesh)").transform;
            root.SetParent(parent);
            float top = WorldLayout.WaterLevel - Water.SwimDepth - 0.2f, bottom = -10f;
            float h = top - bottom, cy = (top + bottom) / 2f;
            const float step = 10f;
            var coast = new GameObject("West Sea").AddComponent<NavMeshModifierVolume>();
            coast.transform.SetParent(root);
            coast.transform.position = new Vector3(55f, cy, WorldLayout.SizeZ / 2f);
            coast.size = new Vector3(130f, h, WorldLayout.SizeZ);
            coast.area = Water.NavArea;
            for (float x = 0f; x < WorldLayout.SizeX; x += step)
            {
                float cx = x + step / 2f;
                float slope = (WorldLayout.RiverZ(cx + 1f) - WorldLayout.RiverZ(cx - 1f)) * 0.5f;
                var v = new GameObject("Channel").AddComponent<NavMeshModifierVolume>();
                v.transform.SetParent(root);
                v.transform.SetPositionAndRotation(new Vector3(cx, cy, WorldLayout.RiverZ(cx)), Quaternion.LookRotation(new Vector3(1f, 0f, slope)));
                v.size = new Vector3(70f, h, step * 1.6f);
                v.center = Vector3.zero;
                v.area = Water.NavArea;
                // The Sea: everything south of the channel while it lasts.
                if (WorldLayout.Sea(cx) > 0.01f)
                {
                    float zTop = WorldLayout.RiverZ(cx) - 20f;
                    var sea = new GameObject("Sea").AddComponent<NavMeshModifierVolume>();
                    sea.transform.SetParent(root);
                    sea.transform.position = new Vector3(cx, cy, zTop / 2f);
                    sea.size = new Vector3(step + 1f, h, zTop + 2f);
                    sea.area = Water.NavArea;
                }
            }
        }
    }
}
