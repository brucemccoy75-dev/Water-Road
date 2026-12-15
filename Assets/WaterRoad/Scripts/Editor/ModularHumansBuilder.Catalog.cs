using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Slot = WaterRoad.ModularHuman.Slot;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// Water Road > Build Human Catalog: what the game's player bodies are made from at runtime
    /// (HumanCatalog in Resources/Humans). A bare rig prefab per sex, every part (head, hands, eyes, brows,
    /// the five hair styles and the beard, each Ranger and Peasant piece) as its game and far level from the
    /// slimming pass, the materials, and each outfit texture's mean colour where the pieces sample it.
    /// </summary>
    public static partial class ModularHumansBuilder
    {
        public const string CatalogPath = "Assets/WaterRoad/Resources/Humans/HumanCatalog.asset";
        const string LodsPath = Dir + "Slim/Q_Lods.asset";
        static readonly Color SkinMean = new Color32(166, 120, 88, 255), HairMean = new Color32(142, 142, 139, 255);

        [MenuItem("Water Road/Build Human Catalog")]
        public static void BuildCatalog()
        {
            AssetDatabase.Refresh();
            var lods = AssetDatabase.LoadAssetAtPath<ModularHumanLods>(LodsPath);
            if (lods == null) throw new System.Exception("[HumanCatalog] no " + LodsPath + " (run the slimming pass)");
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            var cat = AssetDatabase.LoadAssetAtPath<HumanCatalog>(CatalogPath);
            bool made = cat == null;
            if (made) cat = ScriptableObject.CreateInstance<HumanCatalog>();
            cat.parts = new List<HumanCatalog.Part>();
            var log = new StringBuilder("[HumanCatalog] built\n");
            int missing = 0;

            void Add(string key, Mesh mesh, string[] bones, bool hasHands = false)
            {
                Mesh[] l = lods.Find(mesh);
                Mesh[] levels = l != null && l.Length >= 3 && l[1] != null && l[2] != null ? new[] { l[1], l[2] } : new[] { mesh };
                if (levels.Length == 1) { missing++; log.Append($"  {key}: no reduced levels, full mesh\n"); }
                foreach (var lv in levels) { int fixedN = FixNormals(lv); if (fixedN > 0) log.Append($"  {key}: {fixedN} zero normals repaired in {lv.name}\n"); }
                cat.parts.Add(new HumanCatalog.Part { key = key, levels = levels, bones = bones, hasHands = hasHands });
            }

            var means = new Dictionary<(string, int), List<Color>>();
            foreach (bool female in new[] { false, true })
            {
                string s = female ? "F" : "M";
                SkinnedMeshRenderer body = FullBody(female);
                Add(s + "/Head", HeadMesh(female), BoneNames(body));
                Add(s + "/Hands", HandsMesh(female), BoneNames(body));
                SkinnedMeshRenderer eyes = BodyPart(female, "Eyes"), brows = BodyPart(female, "Eyebrows");
                if (eyes != null) Add(s + "/Eyes", eyes.sharedMesh, BoneNames(eyes));
                if (brows != null) Add(s + "/Brows", brows.sharedMesh, BoneNames(brows));
                foreach (string outfit in new[] { "Ranger", "Peasant" })
                    foreach (Slot slot in HumanBodies.Clothing)
                    {
                        SkinnedMeshRenderer p = Piece(female, outfit, slot);
                        if (p == null) continue;
                        Add($"{s}/{outfit}/{slot}", p.sharedMesh, BoneNames(p), slot == Slot.Arms && HasHands(p));
                        var mids = new float[3];
                        for (int tex = 1; tex <= 3; tex++)
                        {
                            if (!means.TryGetValue((outfit, tex), out var list)) means[(outfit, tex)] = list = new List<Color>();
                            var mine = SampleUv(p.sharedMesh, Dir + $"Textures/T_{outfit}_{tex}.png").ToList();
                            list.AddRange(mine);
                            mids[tex - 1] = MeanLum(mine);
                        }
                        cat.parts[cat.parts.Count - 1].mids = mids;
                    }
                // The rig: the outfit kit's skeleton and avatar, nothing worn.
                ModularHuman rig = Bare(female, "Q_Rig_" + s);
                try
                {
                    rig.LodTransitions = cat.transitions;
                    var saved = PrefabUtility.SaveAsPrefabAsset(rig.gameObject, PrefabDir + "Q_Rig_" + s + ".prefab");
                    if (female) cat.femaleRig = saved; else cat.maleRig = saved;
                }
                finally { Object.DestroyImmediate(rig.gameObject); }
            }
            foreach (string style in HumanLook.HairFiles.Where(h => h != null).Append("Hair_Beard"))
            {
                SkinnedMeshRenderer h = HairPiece(style);
                Add("Hair/" + style, h.sharedMesh, BoneNames(h));
            }

            cat.skinMale = SkinMat(false); cat.skinFemale = SkinMat(true);
            cat.hair1 = HairMat(1); cat.hair2 = HairMat(2);
            cat.eye = Mat("Q_Eye", "T_Eye_Brown", 0.1f, 0f);
            cat.skinMean = SkinMean; cat.hairMean = HairMean;
            for (int tex = 1; tex <= 3; tex++)
            {
                cat.ranger[tex - 1] = OutfitMat("Ranger", tex);
                cat.peasant[tex - 1] = OutfitMat("Peasant", tex);
                cat.rangerMean[tex - 1] = Mean(means[("Ranger", tex)]);
                cat.peasantMean[tex - 1] = Mean(means[("Peasant", tex)]);
                // The dye's mid point: the mean linear luminance the pieces sample (Stylized _DyeMid).
                cat.ranger[tex - 1].SetFloat("_DyeMid", MeanLum(means[("Ranger", tex)]));
                cat.peasant[tex - 1].SetFloat("_DyeMid", MeanLum(means[("Peasant", tex)]));
                EditorUtility.SetDirty(cat.ranger[tex - 1]); EditorUtility.SetDirty(cat.peasant[tex - 1]);
                log.Append($"  dye mid Ranger {tex} {cat.ranger[tex - 1].GetFloat("_DyeMid"):F3}, Peasant {tex} {cat.peasant[tex - 1].GetFloat("_DyeMid"):F3}\n");
                log.Append($"  mean Ranger {tex} #{ColorUtility.ToHtmlStringRGB(cat.rangerMean[tex - 1])}, Peasant {tex} #{ColorUtility.ToHtmlStringRGB(cat.peasantMean[tex - 1])}\n");
            }
            if (made) AssetDatabase.CreateAsset(cat, CatalogPath);
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            log.Append($"  {cat.parts.Count} parts ({missing} without reduced levels)\n");
            log.Append("  " + MeasureCatalogMounts());
            Debug.Log(log.ToString());
        }

        static readonly Dictionary<string, Texture2D> pngs = new Dictionary<string, Texture2D>();

        /// <summary>The texture's colour at each vertex's UV (gamma), read from the PNG on disk.</summary>
        static IEnumerable<Color> SampleUv(Mesh m, string png)
        {
            if (!pngs.TryGetValue(png, out Texture2D t))
            {
                t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(png));
                pngs[png] = t;
            }
            foreach (Vector2 uv in m.uv) yield return t.GetPixelBilinear(uv.x, uv.y);
        }

        static float MeanLum(List<Color> cs)
        {
            if (cs.Count == 0) return 0.2f;
            double sum = 0;
            foreach (Color c in cs) { Color l = c.linear; sum += 0.2126 * l.r + 0.7152 * l.g + 0.0722 * l.b; }
            return (float)(sum / cs.Count);
        }

        static Color Mean(List<Color> cs)
        {
            if (cs.Count == 0) return Color.gray;
            Vector3 sum = Vector3.zero;
            foreach (Color c in cs) sum += new Vector3(c.r, c.g, c.b);
            sum /= cs.Count;
            return new Color(sum.x, sum.y, sum.z, 1f);
        }

        /// <summary>Build each sex in ranger sleeves and bracers from the catalog, idle on the players' animator,
        /// and measure the blade and shield mounts there (the values HumanBodies keeps as constants).</summary>
        public static string MeasureCatalogMounts()
        {
            var sb = new StringBuilder();
            foreach (bool female in new[] { false, true })
            {
                var look = new HumanLook { Female = female, Hair = 1 };
                ModularHuman mh = HumanBodies.Create(null, look, "measure");
                if (mh == null) { sb.Append("mounts: no bodies (the Human pack animations are missing)\n"); break; }
                try
                {
                    var outfit = HumanBodies.OutfitFor(look, "measure", null);
                    outfit[Slot.Arms] = new HumanBodies.Piece { outfit = "Ranger", tex = 1 };
                    outfit[Slot.Bracers] = new HumanBodies.Piece { outfit = "Ranger", tex = 1 };
                    HumanBodies.Dress(mh, look, outfit);
                    Animator a = mh.Anim;
                    a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    a.Rebind();
                    a.SetFloat("Speed", 0f);
                    a.SetBool("Grounded", true);
                    for (int i = 0; i < 30; i++) a.Update(1f / 30f);
                    var m = MeasureMounts(mh);
                    sb.Append(female ? "F " : "M ").Append(m.log).Append('\n');
                    sb.Append($"    exact: blade new Vector3({m.blade.pos.x:F4}f, {m.blade.pos.y:F4}f, {m.blade.pos.z:F4}f) new Quaternion({m.blade.rot.x:F5}f, {m.blade.rot.y:F5}f, {m.blade.rot.z:F5}f, {m.blade.rot.w:F5}f); " +
                              $"shield new Vector3({m.shield.pos.x:F4}f, {m.shield.pos.y:F4}f, {m.shield.pos.z:F4}f) new Quaternion({m.shield.rot.x:F5}f, {m.shield.rot.y:F5}f, {m.shield.rot.z:F5}f, {m.shield.rot.w:F5}f)\n");
                }
                finally { Object.DestroyImmediate(mh.gameObject); }
            }
            return sb.ToString();
        }

        /// <summary>Batch: checks every catalog mesh for NaN or zero normals, bad tangents, unnormalised weights
        /// and singular bindposes, any of which shows in game as a NaN pixel the bloom spreads into a white blob.</summary>
        public static void AuditCatalogBatch()
        {
            int bad = 0;
            var cat = WaterRoad.HumanCatalog.Get();
            foreach (var part in cat.parts)
                for (int l = 0; l < part.levels.Length; l++)
                {
                    var m = part.levels[l];
                    if (m == null) { Debug.Log($"[Audit] {part.key} L{l}: null"); bad++; continue; }
                    var v = m.vertices; var n = m.normals; var t = m.tangents; var w = m.boneWeights; var bp = m.bindposes;
                    int nanV = 0, zeroN = 0, badT = 0, badW = 0, badB = 0, idx = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (float.IsNaN(v[i].x + v[i].y + v[i].z) || float.IsInfinity(v[i].x + v[i].y + v[i].z)) nanV++;
                        if (i < n.Length && !(n[i].sqrMagnitude > 0.25f)) zeroN++;
                        if (i < t.Length && !(new Vector3(t[i].x, t[i].y, t[i].z).sqrMagnitude > 0.25f)) badT++;
                        if (i < w.Length)
                        {
                            float s = w[i].weight0 + w[i].weight1 + w[i].weight2 + w[i].weight3;
                            if (!(Mathf.Abs(s - 1f) < 0.02f)) badW++;
                            int mx = Mathf.Max(Mathf.Max(w[i].boneIndex0, w[i].boneIndex1), Mathf.Max(w[i].boneIndex2, w[i].boneIndex3));
                            if (mx >= bp.Length || (part.bones != null && mx >= part.bones.Length)) idx++;
                        }
                    }
                    foreach (var b in bp) if (float.IsNaN(b.determinant) || Mathf.Abs(b.determinant) < 1e-8f) badB++;
                    bool fail = nanV + zeroN + badT + badW + badB + idx > 0 || w.Length != v.Length;
                    if (fail) bad++;
                    Debug.Log($"[Audit] {(fail ? "BAD" : "ok")} {part.key} L{l}: verts {v.Length} normals {n.Length} tangents {t.Length} weights {w.Length} bindposes {bp.Length} bones {part.bones?.Length} | nanV {nanV} zeroN {zeroN} badT {badT} badW {badW} badBind {badB} badIdx {idx}");
                }
            Debug.Log($"[Audit] done, {bad} bad");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>The decimated levels came out with a few zero-length normals; in the shader those normalise to NaN
        /// and the bloom turns one NaN pixel into a white blob the size of a person. Each one gets the area-weighted
        /// normal of the faces round it, else of another vertex at the same spot, else up. Saves the mesh asset.</summary>
        static int FixNormals(Mesh m)
        {
            var n = m.normals; var v = m.vertices;
            var bad = new List<int>();
            for (int i = 0; i < n.Length; i++) if (!(n[i].sqrMagnitude > 0.25f)) bad.Add(i);
            if (bad.Count == 0) return 0;
            var acc = new Vector3[v.Length];
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var t = m.GetTriangles(sm);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    Vector3 f = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
                    acc[t[k]] += f; acc[t[k + 1]] += f; acc[t[k + 2]] += f;
                }
            }
            foreach (int i in bad)
            {
                Vector3 r = acc[i];
                if (!(r.sqrMagnitude > 1e-14f))
                    for (int j = 0; j < v.Length; j++)
                        if (j != i && (v[j] - v[i]).sqrMagnitude < 1e-8f && n[j].sqrMagnitude > 0.25f) { r = n[j]; break; }
                n[i] = r.sqrMagnitude > 1e-14f ? r.normalized : Vector3.up;
            }
            m.normals = n;
            EditorUtility.SetDirty(m);
            return bad.Count;
        }

        public static void BuildCatalogBatch()
        {
            int code = 0;
            try { BuildCatalog(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}

namespace WaterRoad.EditorTools
{
    public static partial class ModularHumansBuilder
    {
        /// <summary>Gear sets for the lineup shot: (label, female, look, item ids).</summary>
        static readonly (string label, bool female, string look, string[] items)[] GearSets =
        {
            ("Nothing worn", false, "m3214", new string[0]),
            ("Dawn pile", true, "f4120", new[] { "cloth_shirt", "cloth_pants", "cloth_wraps" }),
            ("Hide and fur", false, "m1031", new[] { "hide_cap", "fur_wrap", "hide_wraps", "hide_leggings", "reed_sandals", "rope_belt" }),
            ("Canvas", true, "f5340", new[] { "welding_mask", "work_jacket", "work_gloves", "cargo_pants", "boots", "bone_bracers" }),
            ("Iron", false, "m3501", new[] { "iron_cap", "mail_shirt", "mail_sleeves", "iron_gauntlets", "iron_greaves", "hobnail_boots", "tool_belt", "grey_cloak" }),
            ("Reborn", true, "f2210", new[] { "purple_hood", "purple_robe", "iron_bracers", "iron_mitts", "purple_trousers", "felt_boots", "purple_sash" }),
            ("Greg's", false, "m0141", new[] { "creed_helm", "architect_plate", "takers_fists", "lattice_greaves", "steel_toe_boots", "chosen_banner", "wide_belt" }),
        };

        /// <summary>Batch: a row of bodies from the catalog, one per gear set, idle in the valley; then the same
        /// row armed (sword and shield); to `-shotdir` (default modular-players-shots).</summary>
        public static void GearShots()
        {
            int code = 0;
            var log = new StringBuilder("[HumanCatalog] gear shots\n");
            string[] args = System.Environment.GetCommandLineArgs();
            int di = System.Array.IndexOf(args, "-shotdir");
            ShotDir = di >= 0 && di + 1 < args.Length ? args[di + 1] : @"C:\Users\bruce\Neighborhood Watch\modular-players-shots";
            Directory.CreateDirectory(ShotDir);
            try
            {
                Camera cam = ShotWorld(log);
                var gd = WaterRoad.Data.GameData.Get();
                var figs = new List<Fig>();
                foreach (var set in GearSets)
                {
                    HumanLook.TryParse(set.look, out HumanLook look);
                    ModularHuman mh = HumanBodies.Create(null, look, set.label);
                    var worn = new WaterRoad.Data.ItemDef[HumanBodies.AppearanceSlots.Length];
                    foreach (string id in set.items)
                    {
                        var d = gd.Item(id);
                        if (d == null) { log.Append($"  no item {id}\n"); continue; }
                        int i = System.Array.IndexOf(HumanBodies.AppearanceSlots, d.slot);
                        if (i >= 0) worn[i] = d;
                    }
                    HumanBodies.Dress(mh, look, HumanBodies.OutfitFor(look, set.label, worn));
                    log.Append($"  {set.label}: {HumanBodies.Describe(mh)}\n");
                    figs.Add(new Fig { go = mh.gameObject, anim = mh.Anim, label = set.label, female = look.Female, mh = mh });
                }
                const int W = 2000, H = 860;
                PlaceRow(figs, 1.05f, origin);
                ClearView(origin, figs.Count * 0.6f + 1f, 12f, figs);
                Frame(cam, origin, figs.Count * 1.05f + 0.5f, 0.92f, 1.1f, 28f, W, H);
                Pose(figs, 0f, null, false, 1.0f);
                foreach (Fig f in figs) Label(f, cam);
                Snap(cam, "gear_lineup.png", W, H);
                ClearLabels();
                // Close-ups, three at a time.
                for (int part = 0; part * 3 < figs.Count; part++)
                {
                    var three = figs.Skip(part * 3).Take(3).ToList();
                    foreach (Fig f in figs) f.go.SetActive(three.Contains(f));
                    PlaceRow(three, 0.95f, origin);
                    Pose(three, 0f, null, false, 1.0f);
                    Frame(cam, origin, 3 * 0.95f + 0.3f, 1.0f, 1.2f, 26f, 1600, 1000);
                    foreach (Fig f in three) Label(f, cam);
                    Snap(cam, $"gear_close_{part + 1}.png", 1600, 1000);
                    ClearLabels();
                }
                foreach (Fig f in figs) f.go.SetActive(true);
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u) u.useSRPBatcher = true;
            Debug.Log(log.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
