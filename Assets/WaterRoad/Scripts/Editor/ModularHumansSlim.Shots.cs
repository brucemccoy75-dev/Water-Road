using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace WaterRoad.EditorTools
{
    /// <summary>Comparison shots for the slimming pass (batch: -executeMethod ...ShotsSlim), in the world's own
    /// light at the players' start: originals against the three reduced levels.</summary>
    public static partial class ModularHumansBuilder
    {
        static readonly string[] LevelLabel = { "mid", "game", "far" };

        static string K(int tris) => (tris / 1000f).ToString("0.0") + "k";

        static Fig QuatLod(Variant v, int level)
        {
            var go = Object.Instantiate(LoadLodVariant(v.name));
            var a = go.GetComponent<Animator>();
            a.runtimeAnimatorController = Controller(v.female);
            var mh = go.GetComponent<ModularHuman>();
            mh.ForceLevel(level);
            return new Fig { go = go, anim = a, label = $"{v.label}\n{LevelLabel[level]} {K(mh.Triangles(level))}", female = v.female, mh = mh };
        }

        static Fig QuatOrig(Variant v)
        {
            Fig f = Quat(v);
            f.label = $"{v.label}\noriginal {K(f.mh.Triangles())}";
            return f;
        }

        static void Kill(IEnumerable<Fig> figs) { foreach (Fig f in figs) if (f.go) Object.DestroyImmediate(f.go); }

        static void Place(Camera cam, Vector3 centre, float distance, float camHeight, float lookHeight, float vfov)
        {
            cam.fieldOfView = vfov;
            Vector3 p = centre + facing * distance; p.y = centre.y + camHeight;
            Vector3 c = centre; c.y += lookHeight;
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(c - p));
        }

        static Variant V(string name) => Variants.First(v => v.name == name);

        /// <summary>Original, mid, game, far of each variant in a row.</summary>
        static List<Fig> Ladder(IEnumerable<Variant> vs)
        {
            var figs = new List<Fig>();
            foreach (Variant v in vs)
            {
                figs.Add(QuatOrig(v));
                for (int l = 0; l < SlimLevels; l++) figs.Add(QuatLod(v, l));
            }
            return figs;
        }

        public static void ShotsSlim()
        {
            int code = 0;
            var log = new StringBuilder("[Slim] shots\n");
            string keepDir = ShotDir;
            try
            {
                Build();
                log.Append(BuildSlim());
                ShotDir = Path.Combine(keepDir, "slim");
                Camera cam = ShotWorld(log);

                // (a) the idle lineup at each level, as a_lineup_idle, and the ladders side by side.
                const int W = 1800, H = 800;
                for (int lv = -1; lv < SlimLevels; lv++)
                {
                    var figs = new List<Fig>();
                    Fig cm = Current(false), cf = Current(true);
                    if (cm != null) figs.Add(cm);
                    if (cf != null) figs.Add(cf);
                    figs.AddRange(Variants.Select(v => lv < 0 ? QuatOrig(v) : QuatLod(v, lv)));
                    foreach (Fig f in figs.Take(2)) f.label = f.label + $"\n{K(Tris(f.go))}";
                    PlaceRow(figs, 1.0f, origin);
                    ClearView(origin, figs.Count * 0.6f + 1f, 12f, figs);
                    Frame(cam, origin, figs.Count * 1.0f + 0.6f, 0.9f, 1.1f, 28f, W, H);
                    foreach (Fig f in figs) Label(f, cam);
                    Pose(figs, 0f, null, false, 1.0f);
                    Snap(cam, $"a_lineup_idle_{(lv < 0 ? "original" : LevelLabel[lv])}.png", W, H);
                    ClearLabels();
                    Kill(figs);
                }
                for (int part = 0; part < 2; part++)
                {
                    var figs = Ladder(Variants.Skip(part * 3).Take(3));
                    PlaceRow(figs, 0.8f, origin);
                    ClearView(origin, figs.Count * 0.5f + 1f, 12f, figs);
                    Frame(cam, origin, figs.Count * 0.8f + 0.3f, 0.9f, 1.1f, 26f, 2400, 900);
                    foreach (Fig f in figs) Label(f, cam, -1f, 0.02f);
                    Pose(figs, 0f, null, false, 1.0f);
                    Snap(cam, $"a_ladder_{part + 1}.png", 2400, 900);
                    ClearLabels();
                    Kill(figs);
                }

                // (e) faces and hands at each level.
                foreach (string n in new[] { "Q_Peasant_M", "Q_Peasant_F", "Q_Ranger_F", "Q_Scout_M" })
                {
                    var four = Ladder(new[] { V(n) });
                    PlaceRow(four, 0.62f, origin);
                    Pose(four, 0f, null, false, 1.0f);
                    float headY = four.Average(f => f.go.transform.position.y) - origin.y;
                    Frame(cam, origin, 4 * 0.62f + 0.1f, headY + 1.6f, headY + 1.64f, 20f, 1600, 900);
                    foreach (Fig f in four) { f.label = f.label.Substring(f.label.IndexOf('\n') + 1); Label(f, cam, headY + 1.9f, 0.006f); }
                    Snap(cam, $"e_face_{n.Substring(2)}.png", 1600, 900);
                    ClearLabels();
                    // The right hand, close.
                    var hands = four.Select(f => f.mh.Bone("hand_r").position).ToList();
                    for (int i = 0; i < four.Count; i++)
                    {
                        foreach (Fig f in four) f.go.SetActive(f == four[i]);
                        Vector3 hp = hands[i];
                        Vector3 sideOut = Vector3.Dot(hp - four[i].go.transform.position, side) > 0 ? side : -side;
                        Vector3 camPos = hp + facing * 0.42f + sideOut * 0.28f + Vector3.up * 0.02f;
                        cam.fieldOfView = 34f;
                        cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(hp + Vector3.down * 0.05f - camPos));
                        Snap(cam, $"_hand_{i}.png", 600, 600);
                    }
                    foreach (Fig f in four) f.go.SetActive(true);
                    Tile(Enumerable.Range(0, 4).Select(i => $"_hand_{i}.png").ToArray(), $"e_hands_{n.Substring(2)}.png", 600, 600,
                        four.Select(f => f.label).ToArray());
                    Kill(four);
                }

                // (b) run and attack at the gameplay level, the whole set beside the current bodies.
                {
                    var figs = new List<Fig>();
                    Fig cm = Current(false), cf = Current(true);
                    if (cm != null) figs.Add(cm);
                    if (cf != null) figs.Add(cf);
                    figs.AddRange(Variants.Select(v => QuatLod(v, 1)));
                    PlaceRow(figs, 1.0f, origin);
                    ClearView(origin, figs.Count * 0.6f + 1f, 12f, figs);
                    Frame(cam, origin, figs.Count * 1.0f + 0.6f, 0.9f, 1.1f, 28f, W, H);
                    foreach (Fig f in figs) Label(f, cam);
                    Pose(figs, 4.6f, null, false, 0.5f);
                    Snap(cam, "b_run_game.png", W, H);
                    Pose(figs, 0f, "Swing", false, 0.78f, 0.3f);
                    Snap(cam, "b_attack_game.png", W, H);
                    ClearLabels();
                    Kill(figs);
                }
                // Joints close: shoulders and elbows mid-swing, knees mid-stride, original against game and far.
                foreach (string n in new[] { "Q_Ranger_M", "Q_Peasant_F" })
                {
                    var figs = Ladder(new[] { V(n) });
                    PlaceRow(figs, 0.9f, origin);
                    Frame(cam, origin, figs.Count * 0.9f + 0.2f, 1.15f, 1.35f, 24f, 1600, 900);
                    foreach (Fig f in figs) { f.label = f.label.Replace("\n", "  "); Label(f, cam, 2.02f, 0.012f); }
                    Pose(figs, 0f, "Swing", false, 0.7f, 0.3f);
                    Snap(cam, $"b_deform_swing_{n.Substring(2)}.png", 1600, 900);
                    Frame(cam, origin, figs.Count * 0.9f + 0.2f, 0.55f, 0.8f, 24f, 1600, 900);
                    ClearLabels();
                    foreach (Fig f in figs) Label(f, cam, -1f, 0.012f);
                    Pose(figs, 4.6f, null, false, 0.42f);
                    Snap(cam, $"b_deform_run_{n.Substring(2)}.png", 1600, 900);
                    ClearLabels();
                    Kill(figs);
                }

                // (c) the armour layering on the LOD prefab at the gameplay level: pieces swapped on the live
                // skeleton, each slot rebuilt at all three levels and the LODGroup refilled.
                {
                    var steps = ArmourSteps();
                    var stages = new List<Fig>();
                    for (int st = 0; st < steps.Count; st++)
                    {
                        Fig f = QuatLod(V("Q_Peasant_M"), 1);
                        for (int k = 0; k <= st; k++) Apply(f.mh, steps[k]);
                        f.mh.ForceLevel(1);
                        var g = f.go.GetComponent<LODGroup>().GetLODs();
                        int incomplete = f.mh.Worn.Keys.Count(sl => f.go.transform.Find(sl + "@1") == null || f.go.transform.Find(sl + "@2") == null);
                        int strays = f.go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => !g.Any(l => l.renderers.Contains(r)));
                        f.label = $"{steps[st].label}\ngame {K(f.mh.Triangles(1))}";
                        log.Append($"swap step {st}: parts {f.mh.Worn.Count}, LOD renderers {string.Join("/", g.Select(l => l.renderers.Length))}, slots missing a level {incomplete}, renderers outside the LODGroup {strays}, tris {f.mh.Triangles(0)}/{f.mh.Triangles(1)}/{f.mh.Triangles(2)}\n");
                        stages.Add(f);
                    }
                    PlaceRow(stages, 1.15f, origin);
                    Frame(cam, origin, stages.Count * 1.15f + 0.5f, 0.95f, 1.15f, 30f, 1600, 900);
                    Pose(stages, 0f, null, false, 1.0f);
                    foreach (Fig f in stages) Label(f, cam, -1f, 0.017f);
                    Snap(cam, "c_armour_swap_game.png", 1600, 900);
                    ClearLabels();
                    Kill(stages);
                }

                // (d) blade and shield on their mounts at the gameplay level: idle, run and swing, each sex,
                // from the front, the side and above.
                {
                    Mounts.Clear();
                    var armed = new List<Fig>();
                    foreach (string n in new[] { "Q_Ranger_M", "Q_Ranger_F" })
                        for (int i = 0; i < 3; i++) armed.Add(QuatLod(V(n), 1));
                    string[] act = { "idle", "run", "swing" };
                    for (int i = 0; i < armed.Count; i++) armed[i].label = (armed[i].female ? "F " : "M ") + act[i % 3];
                    PlaceRow(armed, 1.25f, origin);
                    Pose(armed, 0f, null, false, 1.0f);
                    foreach (Fig f in armed) { string l = Arm(f.mh, f.female); if (l.Length > 0) log.Append("mount " + l + "\n"); }
                    Pose(armed.Where((f, i) => i % 3 == 1), 4.6f, null, false, 0.42f);
                    Pose(armed.Where((f, i) => i % 3 == 2), 0f, "Swing", false, 0.78f, 0.3f);
                    Frame(cam, origin, armed.Count * 1.25f + 0.4f, 1.0f, 1.25f, 30f, 1600, 900);
                    foreach (Fig f in armed) Label(f, cam, -1f, 0.016f);
                    Snap(cam, "d_weapon_shield.png", 1600, 900);
                    ClearLabels();
                    // Side (from the figures' left, where the shield is) and top.
                    Vector3 c = origin;
                    Vector3 sp = c - side * 9.5f + facing * 1.5f; sp.y = c.y + 1.2f;
                    cam.fieldOfView = 34f;
                    cam.transform.SetPositionAndRotation(sp, Quaternion.LookRotation(c + Vector3.up * 1.0f - sp));
                    Snap(cam, "d_weapon_shield_side.png", 1600, 900);
                    Vector3 tp = c + facing * 1.2f + Vector3.up * 8.5f;
                    cam.fieldOfView = 50f;
                    cam.transform.SetPositionAndRotation(tp, Quaternion.LookRotation(c + Vector3.up * 1.0f - tp, -facing));
                    Snap(cam, "d_weapon_shield_top.png", 1600, 900);
                    // Close on one idle figure of each sex, front and side.
                    for (int s = 0; s < 2; s++)
                    {
                        Fig f = armed[s * 3];
                        Vector3 p = f.go.transform.position;
                        foreach (var (dir, tag) in new[] { (facing, "front"), (-side, "blade_side"), (side, "shield_side") })
                        {
                            Vector3 cp = p + dir * 2.6f + Vector3.up * 1.2f;
                            cam.fieldOfView = 32f;
                            cam.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(p + Vector3.up * 0.95f - cp));
                            foreach (Fig o in armed) o.go.SetActive(o == f);
                            Snap(cam, $"d_close_{(f.female ? "F" : "M")}_{tag}.png", 1200, 900);
                        }
                        foreach (Fig o in armed) o.go.SetActive(true);
                    }
                    Kill(armed);
                }

                // (f) a group of six at the gameplay level among the current bodies, at normal camera distances.
                {
                    var figs = new List<Fig>();
                    var rng = new System.Random(7);
                    Fig cm = Current(false), cf = Current(true);
                    figs.AddRange(Variants.Select(v => QuatLod(v, 1)));
                    if (cm != null) figs.Insert(2, cm);
                    if (cf != null) figs.Insert(5, cf);
                    for (int i = 0; i < figs.Count; i++)
                    {
                        float a = i * 2.4f, r = 0.6f + (i % 3) * 0.9f;
                        Vector3 p = origin + side * (Mathf.Cos(a) * r * 1.4f) + facing * (Mathf.Sin(a) * r);
                        p.y = GroundY(p);
                        Vector3 look = Quaternion.Euler(0, (float)(rng.NextDouble() * 120 - 60), 0) * facing;
                        figs[i].go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look));
                    }
                    ClearView(origin, 6f, 30f, figs);
                    Pose(figs.Take(4), 0f, null, false, 1.0f);
                    Pose(figs.Skip(4).Take(2), 1.4f, null, false, 0.6f);
                    Pose(figs.Skip(6), 0f, "Swing", false, 0.7f, 0.3f);
                    foreach (var (d, file) in new[] { (8f, "f_group_8m.png"), (16f, "f_group_16m.png") })
                    {
                        Place(cam, origin, d, 2.2f, 1.0f, 50f);
                        Snap(cam, file, 1600, 900);
                    }
                    log.Append("group: current bodies are " + (cm != null ? K(Tris(cm.go)) : "-") + " / " + (cf != null ? K(Tris(cf.go)) : "-") + "\n");
                    Kill(figs);
                }
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            ShotDir = keepDir;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset u) u.useSRPBatcher = true;
            Debug.Log(log.ToString() + poseLog);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Put square tiles side by side into one PNG (and delete the tiles), a caption under each.</summary>
        static void Tile(string[] files, string outFile, int w, int h, string[] captions)
        {
            var outTex = new Texture2D(w * files.Length, h + 40, TextureFormat.RGB24, false);
            var fill = Enumerable.Repeat(new Color32(20, 20, 20, 255), outTex.width * outTex.height).ToArray();
            outTex.SetPixels32(fill);
            for (int i = 0; i < files.Length; i++)
            {
                string p = Path.Combine(ShotDir, files[i]);
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(p));
                outTex.SetPixels(i * w, 40, w, h, t.GetPixels());
                Object.DestroyImmediate(t);
                File.Delete(p);
            }
            outTex.Apply();
            File.WriteAllBytes(Path.Combine(ShotDir, outFile), outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            File.WriteAllText(Path.Combine(ShotDir, Path.GetFileNameWithoutExtension(outFile) + ".txt"), string.Join("  |  ", captions));
        }
    }
}
