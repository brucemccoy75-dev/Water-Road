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
    /// TEST ONLY (branch modular-humans). Water Road > Build Modular Humans assembles characters from
    /// Quaternius' CC0 free tiers (Universal Base Characters: two Superhero-proportion bodies, hair;
    /// Modular Character Outfits - Fantasy: Ranger and Peasant, male and female) on one shared skeleton per
    /// sex, the outfit kit's own Regular rig. Only the head is cut out of the full body (the outfits cover
    /// the rest, hands included), every part is rebound to the shared bones by name, and the result is a
    /// prefab per variant under Art/Quaternius/Prefabs plus a test scene. Nothing in the live game
    /// references any of it.
    /// </summary>
    public static partial class ModularHumansBuilder
    {
        public const string Dir = ArtImport.QuaterniusDir;
        const string Gen = Dir + "Generated/";
        const string MatDir = Dir + "Materials/";
        const string PrefabDir = Dir + "Prefabs/";
        public const string TestScene = "Assets/WaterRoad/Scenes/ModularHumansTest.unity";

        // Skin from PersonBody's palette; hair in the earth colours.
        public static readonly Color[] Skins =
        {
            new Color32(0xE0, 0xB8, 0x92, 255), new Color32(0xC0, 0x8A, 0x64, 255), new Color32(0xA0, 0x6E, 0x4A, 255),
            new Color32(0x86, 0x5A, 0x3C, 255), new Color32(0x6B, 0x4A, 0x32, 255),
        };
        static readonly Color HairBrown = new Color32(0x4A, 0x34, 0x24, 255), HairBlond = new Color32(0xC9, 0xA8, 0x6A, 255),
            HairAuburn = new Color32(0x7A, 0x3A, 0x20, 255), HairBlack = new Color32(0x26, 0x22, 0x20, 255), HairGrey = new Color32(0x9A, 0x96, 0x90, 255);
        // Mean colour of the textures the tints multiply (read off the PNGs), so a tint lands on the target colour.
        static readonly Color SkinTexMean = new Color32(166, 120, 88, 255), HairTexMean = new Color32(142, 142, 139, 255);

        public static Color TintFor(Color target, Color mean) =>
            new Color(target.linear.r / mean.linear.r, target.linear.g / mean.linear.g, target.linear.b / mean.linear.b, 1f).gamma;

        public class Variant
        {
            public string name, label;
            public bool female;
            public Color skin, hair;
            public string hairStyle;      // null: none
            public bool beard, hideHair;
            public (Slot slot, string outfit, int tex)[] parts;
        }

        static readonly Slot[] RangerAll = { Slot.Hood, Slot.Torso, Slot.Belt, Slot.Arms, Slot.Bracers, Slot.Shoulders, Slot.Legs, Slot.Kneepads, Slot.Feet };
        static (Slot, string, int)[] All(string outfit, int tex, params Slot[] slots) => slots.Select(s => (s, outfit, tex)).ToArray();

        public static readonly Variant[] Variants =
        {
            new Variant { name = "Q_Ranger_M", label = "Ranger (M)", skin = Skins[1], hair = HairBrown, hairStyle = "Hair_Buzzed", beard = true, hideHair = true,
                parts = All("Ranger", 1, RangerAll) },
            new Variant { name = "Q_Peasant_M", label = "Peasant (M)", skin = Skins[3], hair = HairBlack, hairStyle = "Hair_SimpleParted", beard = true,
                parts = All("Peasant", 2, Slot.Torso, Slot.Arms, Slot.Legs, Slot.Feet) },
            new Variant { name = "Q_Scout_M", label = "Scout (M)", skin = Skins[0], hair = HairBlond, hairStyle = "Hair_Buzzed",
                parts = All("Ranger", 3, Slot.Torso, Slot.Belt, Slot.Arms, Slot.Legs, Slot.Feet) },
            new Variant { name = "Q_Peasant_F", label = "Peasant (F)", female = true, skin = Skins[1], hair = HairAuburn, hairStyle = "Hair_Long",
                parts = All("Peasant", 1, Slot.Torso, Slot.Arms, Slot.Legs, Slot.Feet) },
            new Variant { name = "Q_Ranger_F", label = "Ranger (F)", female = true, skin = Skins[4], hair = HairBlack, hairStyle = "Hair_Buns",
                parts = All("Ranger", 2, Slot.Torso, Slot.Belt, Slot.Arms, Slot.Bracers, Slot.Shoulders, Slot.Legs, Slot.Kneepads, Slot.Feet) },
            new Variant { name = "Q_Mixed_F", label = "Mixed kit (F)", female = true, skin = Skins[2], hair = HairGrey, hairStyle = "Hair_BuzzedFemale",
                parts = All("Ranger", 1, Slot.Torso, Slot.Belt, Slot.Legs).Concat(All("Peasant", 3, Slot.Arms, Slot.Feet)).ToArray() },
        };

        static string Sex(bool female) => female ? "Female" : "Male";

        // ------------------------------------------------------------------ materials

        static Material Mat(string name, string tex, float mute, float grime)
        {
            Directory.CreateDirectory(MatDir);
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(WaterRoad.World.Look.Shader()); AssetDatabase.CreateAsset(m, path); }
            m.shader = WaterRoad.World.Look.Shader();
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Textures/" + tex + ".png"));
            WaterRoad.World.Look.Apply(m, WaterRoad.World.Look.Kind.Person);
            WaterRoad.World.Look.BlendIn(m, mute, grime);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material SkinMat(bool female) => Mat("Q_Skin_" + Sex(female), $"T_Superhero_{Sex(female)}_Light", 0.15f, 0.2f);
        public static Material HairMat(int n) => Mat("Q_Hair_" + n, "T_Hair_" + n, 0.25f, 0.3f);
        public static Material OutfitMat(string outfit, int tex) => Mat($"Q_{outfit}_{tex}", $"T_{outfit}_{tex}", 0.35f, 0.6f);

        // ------------------------------------------------------------------ parts

        static GameObject Model(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) throw new System.Exception("[ModularHumans] missing " + path);
            return go;
        }

        public static string SkeletonFbx(bool female) => Dir + $"Outfits/{Sex(female)}_Ranger.fbx";

        static Slot? SlotOf(string meshName)
        {
            string n = meshName.ToLowerInvariant();
            if (n.EndsWith("_head_hood")) return Slot.Hood;
            if (n.EndsWith("_body_belts")) return Slot.Belt;
            if (n.EndsWith("_body")) return Slot.Torso;
            if (n.EndsWith("_arms_bracer")) return Slot.Bracers;
            if (n.EndsWith("_arms")) return Slot.Arms;
            if (n.Contains("_acc_pauldron")) return Slot.Shoulders;
            if (n.EndsWith("_legs")) return Slot.Legs;
            if (n.EndsWith("_feet_kneepads")) return Slot.Kneepads;
            if (n.EndsWith("_feet_boots") || n.EndsWith("_feet")) return Slot.Feet;
            return null;
        }

        /// <summary>The renderer for `slot` in an outfit file (Male_Ranger.fbx ...).</summary>
        public static SkinnedMeshRenderer Piece(bool female, string outfit, Slot slot) =>
            Model(Dir + $"Outfits/{Sex(female)}_{outfit}.fbx").GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => SlotOf(r.name) == slot);

        public static SkinnedMeshRenderer HairPiece(string style) =>
            Model(Dir + $"Hair/{style}.fbx").GetComponentInChildren<SkinnedMeshRenderer>(true);

        static SkinnedMeshRenderer BodyPart(bool female, string name) =>
            Model(Dir + $"Bodies/Superhero_{Sex(female)}_FullBody.fbx").GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.name == name);

        static SkinnedMeshRenderer FullBody(bool female) =>
            Model(Dir + $"Bodies/Superhero_{Sex(female)}_FullBody.fbx").GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .OrderByDescending(r => r.sharedMesh.triangles.Length).First();

        /// <summary>The head (and neck) cut out of the full body: triangles whose three corners are each
        /// weighted at least half to Head + neck_01. Same vertices, bones and bind poses as the body, so it
        /// skins the same way.</summary>
        public static Mesh HeadMesh(bool female) => BodyCut(female, "Head", n => n == "Head" || n == "neck_01");

        /// <summary>Forearms and hands from the full body, for sleeves that stop short (the male peasant's
        /// arms piece has no hands at all).</summary>
        public static Mesh HandsMesh(bool female) => BodyCut(female, "Hands", n =>
            n.StartsWith("lowerarm_") || n.StartsWith("hand_") || n.StartsWith("index_") || n.StartsWith("middle_") ||
            n.StartsWith("ring_") || n.StartsWith("pinky_") || n.StartsWith("thumb_"));

        static Mesh BodyCut(bool female, string part, System.Func<string, bool> wanted, float keep = 0.5f)
        {
            SkinnedMeshRenderer body = FullBody(female);
            Mesh src = body.sharedMesh;
            bool[] on = body.bones.Select(b => b != null && wanted(b.name)).ToArray();
            BoneWeight[] w = src.boneWeights;
            float Score(int v)
            {
                BoneWeight b = w[v];
                return (on[b.boneIndex0] ? b.weight0 : 0) + (on[b.boneIndex1] ? b.weight1 : 0) + (on[b.boneIndex2] ? b.weight2 : 0) + (on[b.boneIndex3] ? b.weight3 : 0);
            }
            int[] tris = src.triangles;
            var kept = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
                if (Score(tris[i]) >= keep && Score(tris[i + 1]) >= keep && Score(tris[i + 2]) >= keep)
                    kept.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
            Mesh m = Object.Instantiate(src);
            m.name = $"Q_{part}_{Sex(female)}";
            m.subMeshCount = 1;
            m.SetTriangles(kept, 0);
            m.RecalculateBounds();
            Directory.CreateDirectory(Gen);
            string path = Gen + m.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>True when an arms piece carries hands of its own (any weight on a finger bone).</summary>
        public static bool HasHands(SkinnedMeshRenderer arms)
        {
            if (arms == null) return false;
            bool[] finger = arms.bones.Select(b => b != null && (b.name.StartsWith("index_") || b.name.StartsWith("middle_"))).ToArray();
            return arms.sharedMesh.boneWeights.Any(b => finger[b.boneIndex0] && b.weight0 > 0.3f);
        }
        // ------------------------------------------------------------------ assembly

        /// <summary>A bare character: the shared skeleton of its sex (the outfit kit's Regular rig), an
        /// Animator with that rig's Humanoid avatar, a ModularHuman, and nothing worn.</summary>
        public static ModularHuman Bare(bool female, string name)
        {
            string fbx = SkeletonFbx(female);
            GameObject go = Object.Instantiate(Model(fbx));
            go.name = name;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Object.DestroyImmediate(r.gameObject);
            Transform skel = go.transform.Find("Armature") ?? go.transform.GetChild(0);
            Transform root = skel.GetComponentsInChildren<Transform>(true).First(t => t.name == "root");
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().First();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var mh = go.AddComponent<ModularHuman>();
            mh.Init(skel, root);
            return mh;
        }

        static string[] BoneNames(SkinnedMeshRenderer r) => r.bones.Select(b => b != null ? b.name : "").ToArray();

        public static ModularHuman Assemble(Variant v, ModularHumanLods lods = null)
        {
            ModularHuman mh = Bare(v.female, v.name);
            mh.Lods = lods;
            var skin = new[] { SkinMat(v.female) };
            SkinnedMeshRenderer body = FullBody(v.female);
            mh.Equip(Slot.Head, HeadMesh(v.female), BoneNames(body), skin, TintFor(v.skin, SkinTexMean));
            SkinnedMeshRenderer eyes = BodyPart(v.female, "Eyes"), brows = BodyPart(v.female, "Eyebrows");
            if (eyes != null) mh.Equip(Slot.Eyes, eyes, new[] { Mat("Q_Eye", "T_Eye_Brown", 0.1f, 0f) });
            Color hairTint = TintFor(v.hair, HairTexMean);
            if (brows != null) mh.Equip(Slot.Brows, brows, new[] { HairMat(v.female ? 2 : 1) }, hairTint);
            if (v.hairStyle != null)
            {
                int tex = v.hairStyle == "Hair_Long" || v.hairStyle == "Hair_Buns" ? 2 : 1;
                mh.Equip(Slot.Hair, HairPiece(v.hairStyle), new[] { HairMat(tex) }, hairTint);
            }
            if (v.beard) mh.Equip(Slot.Beard, HairPiece("Hair_Beard"), new[] { HairMat(1) }, hairTint);
            foreach (var (slot, outfit, tex) in v.parts)
            {
                SkinnedMeshRenderer p = Piece(v.female, outfit, slot);
                if (p == null) { Debug.LogWarning($"[ModularHumans] {v.name}: no {slot} in {outfit}"); continue; }
                mh.Equip(slot, p, new[] { OutfitMat(outfit, tex) });
                if (slot == Slot.Arms && !HasHands(p)) mh.Equip(Slot.Hands, HandsMesh(v.female), BoneNames(body), skin, TintFor(v.skin, SkinTexMean));
            }
            // A hood hides the hair under it (hair poking through the cloth is the usual clip).
            if (v.hideHair && mh.Worn.ContainsKey(Slot.Hood)) mh.Show(Slot.Hair, false);
            return mh;
        }

        [MenuItem("Water Road/Build Modular Humans (test)")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(PrefabDir);
            var log = new StringBuilder("[ModularHumans] built\n");
            foreach (Variant v in Variants)
            {
                ModularHuman mh = Assemble(v);
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(mh.gameObject, PrefabDir + v.name + ".prefab");
                    log.Append($"{v.name}: {mh.Triangles()} triangles, {mh.Worn.Count} parts\n");
                }
                finally { Object.DestroyImmediate(mh.gameObject); }
            }
            AssetDatabase.SaveAssets();
            BuildTestScene();
            Debug.Log(log.ToString());
        }

        public static GameObject LoadVariant(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + name + ".prefab");

        public static void BuildBatch()
        {
            int code = 0;
            try { Build(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
