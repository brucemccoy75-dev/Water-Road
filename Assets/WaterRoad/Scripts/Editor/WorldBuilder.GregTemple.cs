using System.Collections.Generic;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Greg's rock as a sea temple (Bruce 12-19, from his picture of a temple on a tidal rock at night):
    ///  - the cliffs are layered sandstone, orange and brown strata stepping in and out, wet and dark at
    ///    the waterline, an overhang on the south-east, sea caves behind arches at the west foot;
    ///  - a lagoon of shallow water and flat wet shelves round the west foot (the ground is shaped in
    ///    WorldBuilder.Wilds.cs, Wilds.LagoonWeight), and a second, overhanging outcrop standing in it;
    ///  - carved stairs climbing the north-west face from the lagoon to a gated shrine on a ledge;
    ///  - on top, trees and flowering shrubs at the rim with vines spilling down the cliffs, and small
    ///    thatched shrines (the great shrine and the pavilions are placed by WorldBuilder.Bandits.cs);
    ///  - warm lights at the foot of the rock, so at night it glows like the picture.
    /// Everything is built from code (and the CC0 nature pack): no new art assets.
    /// Gameplay is untouched: the bridge, the rim fence and its gap, Greg's tent and every spawner.
    /// </summary>
    public static partial class WorldBuilder
    {
        static Material StonePale => Mat("Sandstone Pale", Hex(0xB98A5E), 0.08f);
        static Material StoneCarved => Mat("Sandstone Carved", Hex(0x9A6A46), 0.08f);
        static Material Sandstone => Mat("Sandstone", Hex(0xA4663E), 0.1f);
        static Material SandstoneDark => Mat("Sandstone Dark", Hex(0x86563A), 0.1f);
        static Material WetRock => Mat("Wet Rock", Hex(0x5A3D2E), 0.55f);
        static Material MossLedge => Mat("Moss Ledge", Hex(0x55722F), 0.05f);
        static Material TidalAlgae => Mat("Tidal Algae", Hex(0x34472A), 0.5f);
        static Material CaveDark => Mat("Cave Dark", Hex(0x0C0D10), 0.02f);
        static Material Thatch => Mat("Temple Thatch", Hex(0x3B2E22), 0.03f);
        static Material ThatchDark => Mat("Temple Thatch Dark", Hex(0x2A2119), 0.03f);
        static Material TempleWood => Mat("Temple Wood", Hex(0x4B3221), 0.08f);
        static Material Woven => Mat("Woven Bamboo", Hex(0xA89066), 0.05f);
        static Material Vine => Mat("Vine", Hex(0x48722C), 0.1f);
        static Material VineLight => Mat("Vine Light", Hex(0x77A040), 0.1f);
        static Material TempleLeaf => Mat("Temple Leaf", Hex(0x3D6A2A), 0.08f);
        static Material Bougainvillea => Mat("Bougainvillea", Hex(0xC2378A), 0.15f);
        static Material Gilt => Mat("Gilt", Hex(0xC9A043), 0.5f);

        const int CliffSegs = 120, CliffSectors = 12;

        /// <summary>How far round from due west (182 degrees) the lagoon reaches: 1 within 48 degrees, 0 past 72.</summary>
        static float LagoonArc(float angRad) =>
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 72f, Mathf.Abs(Mathf.DeltaAngle(angRad * Mathf.Rad2Deg, 182f))));

        static Vector3 RockPoint(float angRad, float r, float y) =>
            new Vector3(Wilds.Rock.x + Mathf.Cos(angRad) * r, y, Wilds.Rock.y + Mathf.Sin(angRad) * r);

        /// <summary>A quad seen from both sides.</summary>
        static void DQuad(ProcMesh pm, int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            pm.Quad(sub, a, b, c, d);
            pm.Quad(sub, d, c, b, a);
        }

        /// <summary>A four-sided frustum (a hipped roof tier when the top is smaller), both sides drawn.</summary>
        static void RectFrustum(ProcMesh pm, int sub, Vector3 bottom, Quaternion rot, float hx0, float hz0, float hx1, float hz1, float h, bool capTop = true)
        {
            Vector3 B(float x, float z) => bottom + rot * new Vector3(x, 0, z);
            Vector3 T(float x, float z) => bottom + rot * new Vector3(x, h, z);
            Vector3 b0 = B(-hx0, -hz0), b1 = B(hx0, -hz0), b2 = B(hx0, hz0), b3 = B(-hx0, hz0);
            Vector3 t0 = T(-hx1, -hz1), t1 = T(hx1, -hz1), t2 = T(hx1, hz1), t3 = T(-hx1, hz1);
            DQuad(pm, sub, b0, t0, t1, b1); DQuad(pm, sub, b1, t1, t2, b2); DQuad(pm, sub, b2, t2, t3, b3); DQuad(pm, sub, b3, t3, t0, b0);
            if (capTop) DQuad(pm, sub, t0, t3, t2, t1);
            DQuad(pm, sub, b0, b1, b2, b3);
        }

        static GameObject MeshObject(string name, ProcMesh pm, Material[] mats, Transform parent, bool collider)
        {
            var go = SaveMeshObject(name, pm, mats, parent, out Mesh mesh);
            go.isStatic = true;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void BuildGregsTemple(Terrain terrain, WoodKit kit)
        {
            var town = GameObject.Find("Greg's Town");
            var root = new GameObject("Greg's Temple").transform;
            if (town != null) root.SetParent(town.transform);
            var rng = new System.Random(Seed + 1219);
            float gateAng = Mathf.Atan2(Wilds.BridgeRock.y - Wilds.Rock.y, Wilds.BridgeRock.x - Wilds.Rock.x);
            float[] outerMax = BuildStrata(terrain, root, gateAng);
            BuildProw(terrain, root);
            BuildShelves(terrain, root, rng);
            BuildCliffStair(terrain, root, outerMax);
            BuildVines(root, rng, outerMax, gateAng);
            BuildRimGreenery(terrain, root, kit, rng, gateAng);

            // Small shrines round the top, clear of the yard, the tent and every bandit's spot.
            Meru(terrain, root, 1595f, 585f, 3, 2.6f, 8f, "Shrine North");
            Meru(terrain, root, 1563f, 533f, 3, 2.4f, -20f, "Shrine West");
            Meru(terrain, root, 1630f, 536f, 5, 2.8f, 15f, "Shrine East");

            // Warm light at the foot of the rock, thrown up the cliffs (the picture is lit from below).
            float[] lights = { 150f, 178f, 205f, 232f, 300f, 30f };
            for (int k = 0; k < lights.Length; k++)
            {
                float a = lights[k] * Mathf.Deg2Rad;
                int seg = Mathf.FloorToInt(Mathf.Repeat(a, Mathf.PI * 2f) / (Mathf.PI * 2f) * CliffSegs) % CliffSegs;
                float r = Wilds.RockRadius(a) * 1.04f + 0.3f + outerMax[seg] + 3.5f;
                Vector3 p = RockPoint(a, r, 0f);
                p.y = Mathf.Max(terrain.SampleHeight(p), WorldLayout.WaterLevel) + 1.2f;
                var l = new GameObject("Uplight").AddComponent<Light>();
                l.transform.SetParent(root); l.transform.position = p;
                l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.32f); l.range = 30f; l.intensity = 5f; l.shadows = LightShadows.None;
                // A stone lantern under each light, so the glow has a source.
                Vector3 g = p + Vector3.down * 1.2f;
                Part(root, PrimitiveType.Cube, g + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f), StoneCarved);
                Part(root, PrimitiveType.Cube, g + Vector3.up * 1.05f, new Vector3(0.36f, 0.3f, 0.36f), Emissive("Fire", SunlitGold, 2.5f));
                Part(root, PrimitiveType.Cube, g + Vector3.up * 1.3f, new Vector3(0.75f, 0.16f, 0.75f), StonePale);
            }
            Debug.Log("[WaterRoad] Greg's temple: strata, lagoon, caves, stair, vines, shrines");
        }

        // ---------------- The strata ----------------

        /// <summary>The cliff as stacked bands of sandstone all the way round, each band a ring of slabs that
        /// step in and out. Returns, per segment, how far out the rock reaches anywhere below the rim (for the
        /// vines and the stair).</summary>
        static float[] BuildStrata(Terrain terrain, Transform root, float gateAng)
        {
            const int N = CliffSegs;
            var rad = new float[N + 1];
            var foot = new float[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float a = i * Mathf.PI * 2f / N;
                rad[i] = Wilds.RockRadius(a);
                float f = float.MaxValue;
                foreach (float k in new[] { 1.06f, 1.14f, 1.25f })
                    f = Mathf.Min(f, terrain.SampleHeight(RockPoint(a, rad[i] * k, 0f)));
                foot[i] = f;
            }
            float minFoot = float.MaxValue;
            foreach (float f in foot) minFoot = Mathf.Min(minFoot, f);

            // Band boundaries, top down: the same heights all round, so the strata read as level lines.
            var tops = new List<float>();
            var brng = new System.Random(Seed + 66);
            float y = Wilds.RockTop + 0.4f;
            while (y > minFoot - 2f) { tops.Add(y); y -= 1.3f + (float)brng.NextDouble() * 2.1f; }
            tops.Add(y);
            int bands = tops.Count - 1;
            var bias = new float[bands];
            var shade = new int[bands];
            for (int k = 0; k < bands; k++)
            {
                bias[k] = (float)brng.NextDouble() < 0.3f ? -0.35f : (float)brng.NextDouble() * 0.9f;   // soft layers wear back
                shade[k] = (float)brng.NextDouble() < 0.45f ? 1 : (float)brng.NextDouble() < 0.3f ? 2 : 0;
            }

            // Arches into sea caves along the lagoon foot.
            float[] arches = { 168f, 190f, 207f, 226f };
            bool InArch(float aDeg) { foreach (float c in arches) if (Mathf.Abs(Mathf.DeltaAngle(aDeg, c)) < 3.2f) return true; return false; }

            // 0 sandstone, 1 dark, 2 pale, 3 wet, 4 moss, 5 cave
            // Twelve pieces round the rock rather than one mesh: URP lights each object with its nearest
            // few lights only, and one huge cliff would pick the yard's torches over the lagoon's lanterns.
            var pms = new ProcMesh[CliffSectors];
            for (int i = 0; i < CliffSectors; i++) pms[i] = new ProcMesh(Seed + 1220 + i, 6);
            var outerMax = new float[N];
            outerTop = new float[N];
            segBands = new List<(float top, float o)>[N];
            for (int s = 0; s < N; s++) segBands[s] = new List<(float, float)>();
            // How far a band stands out at an angle: smooth round the ring (so the ledges run on like the
            // picture's), with great masses standing out a few bands at a time, worn grooves, the south-east
            // overhang and the skirt round the lagoon foot.
            float O(float a, int k, float yt, float footV)
            {
                float aDeg = a * Mathf.Rad2Deg;
                float o = 0.5f + bias[k] + (Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + k * 1.7f + 5f, Mathf.Sin(a) * 2.2f + k * 0.37f + 3f) - 0.5f) * 2.4f;
                float mass = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.78f, Mathf.PerlinNoise(Mathf.Cos(a) * 1.5f + 9f, Mathf.Sin(a) * 1.5f + (k / 4) * 0.71f + 2f)));
                o += mass * (k == 0 ? 1.8f : 4.2f);
                if (k >= 2) o -= 1.4f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.75f, Mathf.PerlinNoise(Mathf.Cos(a) * 5f + 1f, Mathf.Sin(a) * 5f + 2.2f)));
                float over = Mathf.Pow(Mathf.Max(0f, Mathf.Cos((aDeg - 330f) * Mathf.Deg2Rad)), 3f);
                if (k == 0) o += over * 3.8f;
                else if (k == 1) o += over * 2.2f;
                else if (k <= 3) o -= over * 0.5f;
                if (yt <= footV + 8f) o += 2.4f * LagoonArc(a);
                return Mathf.Max(o, 0f);
            }
            for (int s = 0; s < N; s++)
            {
                ProcMesh pm = pms[s * CliffSectors / N];
                float a0 = s * Mathf.PI * 2f / N, a1 = (s + 1) * Mathf.PI * 2f / N, am = (a0 + a1) * 0.5f;
                float amDeg = am * Mathf.Rad2Deg;
                bool gate = Mathf.Abs(Mathf.DeltaAngle(amDeg, gateAng * Mathf.Rad2Deg)) < 7f;
                float lag = LagoonArc(am);
                float footS = Mathf.Min(foot[s], foot[s + 1]);
                bool arch = lag > 0.6f && InArch(amDeg);
                for (int k = 0; k < bands; k++)
                {
                    float yt = tops[k], yb = tops[k + 1];
                    if (yt < footS - 1.5f) break;
                    // The strata tilt and wander a little round the rock (the same field for every band, so
                    // neighbouring boundaries move together and never cross).
                    float yt0 = Tilt(a0, yt, k), yt1 = Tilt(a1, yt, k), yb0 = Tilt(a0, yb, k + 1), yb1 = Tilt(a1, yb, k + 1);
                    if (gate && yt > Wilds.RockTop - 3f) continue;   // nothing under the bridge deck
                    bool cave = arch && yt <= footS + 4.8f;
                    float o0 = cave ? 0f : O(a0, k, yt, foot[s]), o1 = cave ? 0f : O(a1, k, yt, foot[s + 1]);
                    int sub = shade[k];
                    float weather = Mathf.PerlinNoise(am * 1.1f + yt * 0.03f, yt * 0.05f + 7f);
                    if (weather > 0.66f) sub = 2; else if (weather < 0.3f) sub = 1;
                    if (yt <= WorldLayout.WaterLevel + 2.2f) sub = 3;
                    if (cave) sub = 5;
                    float r0 = rad[s] * 1.04f + 0.3f + o0, r1 = rad[s + 1] * 1.04f + 0.3f + o1;
                    float in0 = rad[s] * 0.96f, in1 = rad[s + 1] * 0.96f;
                    float b0 = Mathf.Max(yb0, foot[s] - 1.5f), b1 = Mathf.Max(yb1, foot[s + 1] - 1.5f);
                    Vector3 B0 = RockPoint(a0, r0, b0), B1 = RockPoint(a1, r1, b1), T0 = RockPoint(a0, r0, yt0), T1 = RockPoint(a1, r1, yt1);
                    pm.Quad(sub, B0, T0, T1, B1);
                    // The ledge on top (mossy in patches high up) and the underside (seen under overhangs).
                    Vector3 I0 = RockPoint(a0, in0, yt0), I1 = RockPoint(a1, in1, yt1);
                    int capSub = !cave && sub != 3 && yt > footS + 10f && Mathf.PerlinNoise(am * 2.5f, k * 2.3f) > 0.6f ? 4 : sub;
                    pm.Quad(capSub, I0, I1, T1, T0);
                    if (b0 <= yb0 + 0.01f && b1 <= yb1 + 0.01f) pm.Quad(sub, RockPoint(a0, in0, b0), B0, B1, RockPoint(a1, in1, b1));   // not buried: an underside
                    float o = Mathf.Max(o0, o1);
                    outerMax[s] = Mathf.Max(outerMax[s], o + 0.3f);
                    if (yt > Wilds.RockTop - 4f) outerTop[s] = Mathf.Max(outerTop[s], o);
                    segBands[s].Add((yt0, o));
                    stepCache[(s, k)] = (o0, o1, yt0, b0, a0, rad[s], sub);
                }
            }
            // The end faces between neighbouring slabs that stand out by different amounts.
            FlushSteps(pms);
            var cliffs = new GameObject("Sandstone Cliffs").transform; cliffs.SetParent(root);
            var cliffMats = new[] { Sandstone, SandstoneDark, StonePale, WetRock, MossLedge, CaveDark };
            for (int i = 0; i < CliffSectors; i++) MeshObject($"GregCliffs_{i:00}", pms[i], cliffMats, cliffs, true);

            // The caves: a dark floor and a cool glow in one of them.
            foreach (float c in arches)
            {
                float a = c * Mathf.Deg2Rad;
                Vector3 p = RockPoint(a, Wilds.RockRadius(a) * 1.04f + 2f, 0f);
                p.y = Mathf.Max(terrain.SampleHeight(p), WorldLayout.WaterLevel) + 1.5f;
                if (c == 190f)
                {
                    var l = new GameObject("Cave Glow").AddComponent<Light>();
                    l.transform.SetParent(root); l.transform.position = p;
                    l.type = LightType.Point; l.color = new Color(0.45f, 0.8f, 1f); l.range = 7f; l.intensity = 1.6f; l.shadows = LightShadows.None;
                }
            }
            return outerMax;
        }

        /// <summary>A band boundary's height at this angle: level at the rim, wandering up to a metre either way below.</summary>
        static float Tilt(float a, float y, int k)
        {
            if (k == 0) return y;
            float depth = Mathf.Clamp01((Wilds.RockTop - y) / 6f);
            return y + (Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + 4f, Mathf.Sin(a) * 1.7f + y * 0.015f) - 0.5f) * 2.2f * depth;
        }

        // Step faces: remember each slab's offset at its start edge, then join neighbours of the same band.
        static readonly Dictionary<(int s, int k), (float o0, float o1, float yt, float yb, float a, float rad, int sub)> stepCache = new Dictionary<(int, int), (float, float, float, float, float, float, int)>();
        /// <summary>Per segment, how far the top 20 m of cliff stands out past the base line (for the vines).</summary>
        static float[] outerTop;
        /// <summary>Per segment, each band's top and how far it stands out, top down.</summary>
        static List<(float top, float o)>[] segBands;

        /// <summary>How far a vine hung from the rim at this segment can fall before a band below stands out past it.</summary>
        static float VineRoom(int seg)
        {
            foreach (var b in segBands[seg])
                if (b.top < Wilds.RockTop - 3f && b.o > outerTop[seg] + 0.15f) return Wilds.RockTop - b.top;
            return 30f;
        }

        /// <summary>Close the sides of the slabs: a face where two neighbours in a band stand out by different
        /// amounts, and a face back to the rock where a band stops (beside the bridge, below the ground).</summary>
        static void FlushSteps(ProcMesh[] pms)
        {
            float Out(float rad, float o) => rad * 1.04f + 0.3f + o;
            foreach (var kv in stepCache)
            {
                int s = kv.Key.s, k = kv.Key.k;
                var me = kv.Value;
                ProcMesh pm = pms[s * CliffSectors / CliffSegs];
                if (stepCache.TryGetValue(((s - 1 + CliffSegs) % CliffSegs, k), out var p))
                {
                    if (Mathf.Abs(p.o1 - me.o0) > 0.05f)
                    {
                        float yb = Mathf.Max(me.yb, p.yb);
                        float r0 = Out(me.rad, Mathf.Min(p.o1, me.o0)), r1 = Out(me.rad, Mathf.Max(p.o1, me.o0));
                        DQuad(pm, me.sub, RockPoint(me.a, r0, yb), RockPoint(me.a, r0, me.yt), RockPoint(me.a, r1, me.yt), RockPoint(me.a, r1, yb));
                    }
                }
                else DQuad(pm, me.sub, RockPoint(me.a, me.rad * 0.96f, me.yb), RockPoint(me.a, me.rad * 0.96f, me.yt), RockPoint(me.a, Out(me.rad, me.o0), me.yt), RockPoint(me.a, Out(me.rad, me.o0), me.yb));
                if (!stepCache.ContainsKey(((s + 1) % CliffSegs, k)))
                {
                    float a1 = me.a + Mathf.PI * 2f / CliffSegs, rad1 = Wilds.RockRadius(a1);
                    DQuad(pm, me.sub, RockPoint(a1, rad1 * 0.96f, me.yb), RockPoint(a1, rad1 * 0.96f, me.yt), RockPoint(a1, Out(rad1, me.o1), me.yt), RockPoint(a1, Out(rad1, me.o1), me.yb));
                }
            }
            stepCache.Clear();
        }

        // ---------------- The overhanging outcrop in the lagoon ----------------

        static void BuildProw(Terrain terrain, Transform root)
        {
            float a = 212f * Mathf.Deg2Rad;
            Vector3 c = RockPoint(a, Wilds.RockRadius(a) + 17f, 0f);
            c.y = Mathf.Min(terrain.SampleHeight(c), WorldLayout.WaterLevel) - 1.2f;
            var pm = new ProcMesh(Seed + 1221, 4);
            // Slabs stacked up and out toward the west: the higher, the longer and the further out, so the
            // top hangs over the water like a ship's prow.
            float yy = c.y, fwd = 0f;
            for (int k = 0; k < 9; k++)
            {
                float h = 1.2f + (k * 37 % 5) * 0.22f;
                float len = 6f + k * 1.4f + (k >= 6 ? 4f : 0f);
                float wid = 7.5f - k * 0.35f;
                fwd += k < 3 ? 0.3f : 1.7f;
                int sub = yy + h <= WorldLayout.WaterLevel + 1.8f ? 3 : k % 3 == 1 ? 1 : k % 4 == 3 ? 2 : 0;
                pm.Box(sub, c + new Vector3(-fwd, yy - c.y + h * 0.5f, (k % 2) * 0.4f), new Vector3(len, h, wid), 8f + k * 2.5f);
                yy += h;
            }
            var go = MeshObject("GregProw", pm, new[] { Sandstone, SandstoneDark, StonePale, WetRock }, root, true);
            go.name = "Prow Rock";
            go.transform.position = Vector3.zero;
        }

        // ---------------- Wet shelves and pools in the lagoon ----------------

        static void BuildShelves(Terrain terrain, Transform root, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var pm = new ProcMesh(Seed + 1222, 2);
            int placed = 0;
            for (int tries = 0; tries < 2400 && placed < 110; tries++)
            {
                float a = (110f + R() * 144f) * Mathf.Deg2Rad;
                float r = Wilds.RockRadius(a) * 1.05f + 3f + R() * 17f;
                Vector3 p = RockPoint(a, r, 0f);
                if (Wilds.LagoonWeight(p.x, p.z) < 0.5f) continue;
                float h = terrain.SampleHeight(p);
                if (h < WorldLayout.WaterLevel - 0.6f || h > WorldLayout.WaterLevel + 0.7f) continue;
                float sx = 1.4f + R() * 3.8f, sz = 1f + R() * 2.6f, sy = 0.3f + R() * 0.25f;
                pm.Box(R() < 0.68f ? 0 : 1, new Vector3(p.x, h + 0.12f - sy * 0.5f, p.z), new Vector3(sx, sy, sz), R() * 180f);
                placed++;
            }
            var go = MeshObject("GregShelves", pm, new[] { WetRock, TidalAlgae }, root, false);
            go.name = "Tidal Shelves";
        }

        // ---------------- The stair up the north-west face ----------------

        static void BuildCliffStair(Terrain terrain, Transform root, float[] outerMax)
        {
            var stair = new GameObject("Cliff Stair").transform; stair.SetParent(root);
            const float rise = 0.22f, run = 0.46f, width = 2.4f;
            float a = 150f * Mathf.Deg2Rad;              // the foot, at the lagoon's edge
            Vector3 start = RockPoint(a, Wilds.RockRadius(a) * 1.04f + 6f, 0f);
            float y = Mathf.Max(terrain.SampleHeight(start), WorldLayout.WaterLevel + 0.1f);
            float landingY = y + 13f;
            int steps = Mathf.CeilToInt((landingY - y) / rise);
            float ang = a;
            float lastR = 0f;
            for (int k = 0; k < steps; k++)
            {
                int seg = Mathf.FloorToInt(Mathf.Repeat(ang, Mathf.PI * 2f) / (Mathf.PI * 2f) * CliffSegs) % CliffSegs;
                float rr = Wilds.RockRadius(ang);
                float r = rr * 1.04f + 0.3f + Mathf.Max(outerMax[seg], 0.8f) + width * 0.5f + 0.15f;
                Vector3 p = RockPoint(ang, r, 0f);
                float top = y + (k + 1) * rise;
                float foot = Mathf.Min(terrain.SampleHeight(p), y) - 1.5f;   // never the cliff's slope
                var tangent = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
                var outward = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                // One block per step, from the ground up, running back into the rock so nothing floats.
                var st = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(width + 2.4f, top - foot, run + 0.04f), k % 7 == 0 ? StoneCarved : StonePale);
                st.transform.SetPositionAndRotation(p - outward * 1.2f + Vector3.up * ((top + foot) * 0.5f), Quaternion.LookRotation(tangent));
                st.AddComponent<BoxCollider>();
                st.isStatic = true;
                // A low wall on the open side every few steps.
                if (k % 3 == 0)
                {
                    var w = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, 0.8f, run * 3f + 0.05f), StoneCarved);
                    w.transform.SetPositionAndRotation(p + outward * (width * 0.5f + 0.1f) + Vector3.up * (top + 0.3f) + tangent * run, Quaternion.LookRotation(tangent));
                    w.AddComponent<BoxCollider>();
                }
                ang -= run / r;   // the angle falls, so the stair climbs north round the face
                lastR = r;
            }
            // The landing: a stone platform, a small shrine and a barred cave mouth in the cliff.
            var outw = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var tan = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang));
            Vector3 land = RockPoint(ang, lastR, landingY) - tan * 2.2f;
            float landFoot = y - 1.5f;
            var plat = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(width + 3.4f, landingY - landFoot, 5f), StonePale);
            plat.transform.SetPositionAndRotation(land - outw * 1.4f + Vector3.up * ((landingY + landFoot) * 0.5f), Quaternion.LookRotation(tan));
            plat.AddComponent<BoxCollider>();
            var wall = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(0.35f, 0.8f, 5f), StoneCarved);
            wall.transform.SetPositionAndRotation(land + outw * (width * 0.5f + 0.4f) + Vector3.up * (landingY + 0.4f), Quaternion.LookRotation(tan));
            wall.AddComponent<BoxCollider>();
            // A barred cave mouth in a carved surround, set into the face at the landing, and a little shrine.
            int lseg = Mathf.FloorToInt(Mathf.Repeat(ang, Mathf.PI * 2f) / (Mathf.PI * 2f) * CliffSegs) % CliffSegs;
            Vector3 mouth = RockPoint(ang, Wilds.RockRadius(ang) * 1.04f + 0.3f + outerMax[lseg] + 0.05f, landingY) - tan * 1.0f;
            var frame = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(3.2f, 3.8f, 0.5f), StoneCarved);
            frame.transform.SetPositionAndRotation(mouth + Vector3.up * 1.9f - outw * 0.1f, Quaternion.LookRotation(outw));
            var door = Part(stair, PrimitiveType.Cube, Vector3.zero, new Vector3(2.2f, 2.8f, 0.5f), CaveDark);
            door.transform.SetPositionAndRotation(mouth + Vector3.up * 1.4f + outw * 0.02f, Quaternion.LookRotation(outw));
            Material rust = Mat("Rusted Iron", Hex(0x6E4A36), 0.35f);
            for (int b = 0; b < 6; b++)
            {
                var bar = Part(stair, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.07f, 1.4f, 0.07f), rust);
                bar.transform.position = mouth + outw * 0.32f + tan * (-0.9f + b * 0.36f) + Vector3.up * 1.4f;
            }
            var barCol = new GameObject("Bars").AddComponent<BoxCollider>();
            barCol.transform.SetParent(stair); barCol.transform.SetPositionAndRotation(mouth + outw * 0.32f + Vector3.up * 1.4f, Quaternion.LookRotation(outw));
            barCol.size = new Vector3(2.4f, 2.8f, 0.3f);
            Material fire = Emissive("Fire", SunlitGold, 2.5f);
            foreach (int side in new[] { -1, 1 })
            {
                var t = new GameObject("Stair Torch").transform; t.SetParent(stair);
                Vector3 tp = land + tan * (side * 2.1f) + outw * 1.0f;
                t.position = new Vector3(tp.x, landingY, tp.z);
                TorchPost(t, Vector3.zero, fire);
            }
            Vector3 sp = land - tan * 1.3f;
            Meru(terrain, stair, sp.x, sp.z, 2, 0.7f, Mathf.Atan2(outw.x, outw.z) * Mathf.Rad2Deg, "Stair Shrine", landingY);
        }

        // ---------------- Vines down the cliffs ----------------

        static void BuildVines(Transform root, System.Random rng, float[] outerMax, float gateAng)
        {
            float R() => (float)rng.NextDouble();
            var pm = new ProcMesh(Seed + 1223, 3);
            int strands = 0;
            for (int c = 0; c < 46; c++)
            {
                // Mostly on the west and north faces (the ones you see from the bridge and the lagoon).
                float cDeg = R() < 0.75f ? 95f + R() * 160f : R() * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(cDeg, gateAng * Mathf.Rad2Deg)) < 9f) continue;
                int n = 5 + (int)(R() * 9);
                float maxLen = 5f + R() * 14f;
                for (int k = 0; k < n; k++)
                {
                    float aDeg = cDeg + (R() - 0.5f) * 9f;
                    float a = aDeg * Mathf.Deg2Rad;
                    int seg = Mathf.FloorToInt(Mathf.Repeat(a, Mathf.PI * 2f) / (Mathf.PI * 2f) * CliffSegs) % CliffSegs;
                    float r = Wilds.RockRadius(a) * 1.04f + 0.3f + outerTop[seg] + 0.12f;
                    float len = Mathf.Min(maxLen * (0.45f + R() * 0.55f), VineRoom(seg));
                    if (len < 1.5f) continue;
                    float top = Wilds.RockTop + 0.5f;
                    Vector3 pos = RockPoint(a, r, top);
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
                    int pieces = Mathf.Max(2, Mathf.CeilToInt(len / 2.5f));
                    float pl = len / pieces;
                    for (int q = 0; q < pieces; q++)
                    {
                        Vector3 mid = pos + Vector3.down * (q + 0.5f) * pl + new Vector3(Mathf.Cos(a + 1.57f), 0, Mathf.Sin(a + 1.57f)) * (Mathf.Sin(q * 1.7f + k) * 0.25f);
                        pm.Box(R() < 0.6f ? 0 : 1, mid, new Vector3(0.22f + R() * 0.18f, pl + 0.05f, 0.07f), yaw);
                        if (R() < 0.45f) pm.Box(R() < 0.5f ? 1 : 0, mid + outward * 0.05f, new Vector3(0.55f, 0.35f, 0.08f), yaw + (R() - 0.5f) * 40f);   // a leaf clump
                    }
                    if (R() < 0.2f) pm.Box(2, pos + Vector3.down * len * R(), new Vector3(0.4f, 0.4f, 0.12f), yaw);   // a flower
                    strands++;
                }
            }
            var go = MeshObject("GregVines", pm, new[] { Vine, VineLight, Bougainvillea }, root, false);
            go.name = "Vines";
            Debug.Log($"[WaterRoad] Greg's temple: {strands} vines");
        }

        // ---------------- Trees and flowers at the rim ----------------

        static void BuildRimGreenery(Terrain terrain, Transform root, WoodKit kit, System.Random rng, float gateAng)
        {
            float R() => (float)rng.NextDouble();
            var green = new GameObject("Rim Greenery").transform; green.SetParent(root);
            var trees = new List<GameObject>();
            if (kit.canopy != null) trees.AddRange(kit.canopy);
            if (kit.broad != null) trees.AddRange(kit.broad);
            GameObject flowerBush = kit.grass?.Find(g => g != null && g.name.Contains("BushFlowers"));
            // Trees on the strip between the fence and the edge, so they lean out over the cliff and never
            // stand in the yard.
            int planted = 0;
            for (float aDeg = 0f; aDeg < 360f; aDeg += 6.5f)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(aDeg, gateAng * Mathf.Rad2Deg)) < 16f) continue;
                bool seen = Mathf.Abs(Mathf.DeltaAngle(aDeg, 160f)) < 110f;   // thicker on the west and north
                if (R() > (seen ? 0.85f : 0.45f)) continue;
                float a = (aDeg + (R() - 0.5f) * 3f) * Mathf.Deg2Rad;
                float r = Wilds.RockRadius(a) * 0.975f - 1.1f;
                Vector3 p = RockPoint(a, r, 0f);
                p.y = terrain.SampleHeight(p) - 0.1f;
                if (trees.Count > 0)
                {
                    var t = Place(trees[rng.Next(trees.Count)], green, p, R() * 360f, 0.75f + R() * 0.45f);
                    t.transform.rotation *= Quaternion.Euler(R() * 6f, 0, R() * 6f);
                    planted++;
                }
            }
            // Flowering shrubs and bougainvillea spilling over the rim.
            var pm = new ProcMesh(Seed + 1224, 2);
            for (float aDeg = 0f; aDeg < 360f; aDeg += 2.6f)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(aDeg, gateAng * Mathf.Rad2Deg)) < 10f) continue;
                if (R() < 0.35f) continue;
                float a = aDeg * Mathf.Deg2Rad;
                float edge = Wilds.RockRadius(a);
                Vector3 p = RockPoint(a, edge * 0.975f - 0.6f + R() * 1.2f, 0f);
                p.y = terrain.SampleHeight(p);
                int blobs = 2 + (int)(R() * 4);
                for (int b = 0; b < blobs; b++)
                {
                    Vector3 c = p + new Vector3((R() - 0.5f) * 1.6f, 0.4f + R() * 0.8f - (b == blobs - 1 ? 1.4f : 0f), (R() - 0.5f) * 1.6f);
                    pm.Blob(R() < 0.55f ? 0 : 1, c, new Vector3(1f + R() * 0.9f, 0.7f + R() * 0.5f, 1f + R() * 0.9f), 0.15f);
                }
                if (flowerBush != null && R() < 0.25f)
                    Place(flowerBush, green, RockPoint(a, edge * 0.975f - 3.6f, terrain.SampleHeight(RockPoint(a, edge * 0.975f - 3.6f, 0f))), R() * 360f, 0.9f + R() * 0.4f);
            }
            var go = MeshObject("GregBlooms", pm, new[] { TempleLeaf, Bougainvillea }, green, false);
            go.name = "Bougainvillea";
            Debug.Log($"[WaterRoad] Greg's temple: {planted} rim trees");
        }

        // ---------------- Buildings ----------------

        /// <summary>A meru shrine: a stepped stone plinth you can climb, a small stone cella with a dark door,
        /// and a tower of thatched roofs, each smaller than the one below, a gilt finial on top.</summary>
        static void Meru(Terrain terrain, Transform parent, float x, float z, int tiers, float baseW, float yaw, string name, float groundY = float.NaN)
        {
            float gy = float.IsNaN(groundY) ? terrain.SampleHeight(new Vector3(x, 0, z)) : groundY;
            var t = new GameObject(name).transform; t.SetParent(parent);
            t.SetPositionAndRotation(new Vector3(x, gy - 0.05f, z), Quaternion.Euler(0, yaw, 0));
            // The plinth: three steps of 0.24 m, colliders so it can be climbed.
            float half = baseW * 0.5f + 0.9f, y = 0f;
            for (int s = 0; s < 3; s++)
            {
                float sink = s == 0 ? 0.4f : 0f;   // the bottom step reaches down into the ground
                var st = Part(t, PrimitiveType.Cube, new Vector3(0, y + 0.12f - sink * 0.5f, 0), new Vector3(half * 2f, 0.24f + sink, half * 2f), s == 1 ? StoneCarved : StonePale);
                st.AddComponent<BoxCollider>();
                y += 0.24f; half -= 0.3f;
            }
            float plinthTop = y;
            var pm = new ProcMesh(Seed + name.GetHashCode(), 5);   // 0 stone, 1 carved, 2 thatch, 3 dark thatch / wood, 4 gilt + door
            float cella = baseW * 0.62f, cellaH = 2.1f;
            pm.Box(0, new Vector3(0, plinthTop + cellaH * 0.5f, 0), new Vector3(cella, cellaH, cella));
            pm.Box(1, new Vector3(0, plinthTop + cellaH + 0.1f, 0), new Vector3(cella + 0.3f, 0.2f, cella + 0.3f));
            pm.Box(3, new Vector3(0, plinthTop + 0.95f, -cella * 0.5f - 0.01f), new Vector3(0.8f, 1.6f, 0.04f));
            float ty = plinthTop + cellaH + 0.2f;
            float hw = baseW * 0.78f;
            for (int k = 0; k < tiers; k++)
            {
                // A short dark core between roofs, then the roof itself.
                float core = hw * 0.32f;
                pm.Box(3, new Vector3(0, ty + 0.2f, 0), new Vector3(core * 2f, 0.4f, core * 2f));
                ty += 0.32f;
                float h = 0.55f + hw * 0.12f;
                RectFrustum(pm, k % 2 == 0 ? 2 : 3, new Vector3(0, ty, 0), Quaternion.identity, hw, hw, hw * 0.42f, hw * 0.42f, h);
                ty += h;
                hw *= tiers > 4 ? 0.86f : 0.78f;
            }
            pm.Box(4, new Vector3(0, ty + 0.35f, 0), new Vector3(0.22f, 0.7f, 0.22f));
            var go = MeshObject("Meru_" + name.Replace(' ', '_').Replace("'", ""), pm, new[] { StonePale, StoneCarved, Thatch, ThatchDark, Gilt }, t, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, plinthTop + cellaH * 0.5f, 0); col.size = new Vector3(cella, cellaH, cella);
        }

        /// <summary>A temple pavilion on the footprint of the old tin shed: a stone plinth, carved lower walls,
        /// woven upper walls between timber posts, a dark doorway, and a two-tier hipped thatch roof. The box
        /// collider is the old shed's, so the navmesh and the spawns are as they were.</summary>
        static void Pavilion(Terrain terrain, Transform parent, float x, float z, float w, float d, float h, float yaw, string name)
        {
            var s = new GameObject(name).transform; s.SetParent(parent);
            s.SetPositionAndRotation(RockAt(terrain, x, z) - Vector3.up * 0.2f, Quaternion.Euler(0, yaw, 0));
            var body = new GameObject("Body").transform; body.SetParent(s, false);
            body.localPosition = new Vector3(0, h * 0.5f, 0);
            body.gameObject.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
            body.gameObject.isStatic = true;

            var pm = new ProcMesh(Seed + name.GetHashCode(), 6);   // 0 pale stone, 1 carved, 2 woven, 3 wood, 4 thatch, 5 dark
            pm.Box(0, new Vector3(0, 0.25f, 0), new Vector3(w + 1.2f, 0.7f, d + 1.2f));
            float lower = h * 0.42f;
            pm.Box(1, new Vector3(0, 0.6f + lower * 0.5f, 0), new Vector3(w, lower, d));
            pm.Box(2, new Vector3(0, 0.6f + lower + (h - lower - 0.6f) * 0.5f, 0), new Vector3(w - 0.15f, h - lower - 0.6f, d - 0.15f));
            // Posts at the corners and along the long sides.
            int nx = Mathf.Max(2, Mathf.RoundToInt(w / 3f));
            for (int i = 0; i <= nx; i++)
                foreach (int side in new[] { -1, 1 })
                    pm.Box(3, new Vector3(-w * 0.5f + i * w / nx, 0.6f + (h - 0.6f) * 0.5f, side * d * 0.5f), new Vector3(0.28f, h - 0.6f, 0.28f));
            foreach (int side in new[] { -1, 1 })
                pm.Box(3, new Vector3(side * w * 0.5f, 0.6f + (h - 0.6f) * 0.5f, 0), new Vector3(0.28f, h - 0.6f, 0.28f));
            pm.Box(5, new Vector3(0, 0.6f + 1.1f, -d * 0.5f - 0.03f), new Vector3(1.8f, 2.2f, 0.05f));    // the doorway
            pm.Box(3, new Vector3(0, 0.6f + 2.3f, -d * 0.5f - 0.06f), new Vector3(2.4f, 0.22f, 0.12f));   // its lintel
            // Roof: a deep hipped thatch overhanging the walls, then a smaller one above it.
            float hx = w * 0.5f + 1.3f, hz = d * 0.5f + 1.3f;
            RectFrustum(pm, 4, new Vector3(0, h, 0), Quaternion.identity, hx, hz, hx * 0.62f, hz * 0.45f, 1.3f);
            pm.Box(3, new Vector3(0, h + 1.5f, 0), new Vector3(hx * 1.0f, 0.4f, hz * 0.7f));
            RectFrustum(pm, 4, new Vector3(0, h + 1.7f, 0), Quaternion.identity, hx * 0.72f, hz * 0.62f, hx * 0.3f, hz * 0.05f, 1.4f);
            var go = MeshObject("Pavilion_" + name, pm, new[] { StonePale, StoneCarved, Woven, TempleWood, Thatch, CaveDark }, s, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
        }

        /// <summary>One half of a split temple gate: a stepped tower whose inner face is cut sheer, so the two
        /// halves stand like a split stone with the way between them. Side -1 is left, 1 right.</summary>
        static void SplitGateHalf(Transform gate, Vector3 local, int side, Material red)
        {
            var pm = new ProcMesh(Seed + 1225 + side, 3);
            float[] w = { 2.0f, 1.75f, 1.45f, 1.1f, 0.7f, 0.35f };
            float[] h = { 1.5f, 1.4f, 1.2f, 1.0f, 0.8f, 0.7f };
            float y = 0f;
            for (int k = 0; k < w.Length; k++)
            {
                // Every tier keeps the inner edge on the split line, at x = -side * 0.9 (local to the half).
                float cx = side * (w[k] * 0.5f);
                pm.Box(k % 2 == 0 ? 0 : 1, new Vector3(cx, y + h[k] * 0.5f, 0), new Vector3(w[k], h[k], w[k] * 1.1f));
                if (k == 1) pm.Box(2, new Vector3(cx, y + h[k] * 0.6f, 0), new Vector3(w[k] + 0.08f, 0.35f, w[k] * 1.1f + 0.08f));
                y += h[k];
            }
            var go = MeshObject($"GateHalf_{(side < 0 ? "L" : "R")}", pm, new[] { StonePale, StoneCarved, red }, gate, false);
            go.transform.localPosition = local - new Vector3(side * 0.9f, 0, 0);
            go.transform.localRotation = Quaternion.identity;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(side * 1.0f, 1.5f, 0); col.size = new Vector3(2.0f, 3f, 2.2f);
        }
    }
}
