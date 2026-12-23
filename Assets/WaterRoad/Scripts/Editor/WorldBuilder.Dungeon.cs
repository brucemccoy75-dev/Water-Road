using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn dungeon under the hill (DungeonLayout has the maps): built cell by cell from KayKit's
    /// CC0 dungeon kit (Kay Lousberg), darkened and wet: stone walls 5 m high, tiled floors and a tiled
    /// ceiling with joists, moss along the wall feet and wet streaks down the faces, iron pipes and
    /// grates, torches far enough apart that the dark between them matters. Stairs between floors,
    /// the Librarian's desk among the stacks, the lab behind its iron door, vats, sheeted tables, and the
    /// basement's pillared hall where the cat sits. Spawners, markers and the hill door's stairs too.
    /// Also makes the skeleton bodies NpcVisual loads (Resources/Dungeon, generated, not committed).
    /// Hook: BuildDungeon(terrain) from Build(), after the set pieces and before the NavMesh bake.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string KayKitDungeon = "Assets/WaterRoad/Art/KayKit/Dungeon/";
        const string KayKitSkeletons = "Assets/WaterRoad/Art/KayKit/Skeletons/";
        const string DungeonResources = Root + "/Resources/Dungeon";
        const float WallScaleY = DungeonLayout.WallHeight / 4f;   // KayKit walls are 4 m; ours are 5

        static readonly Dictionary<string, GameObject> kitCache = new Dictionary<string, GameObject>();
        static Material dStone, dFloor, dCeiling, dMoss, dWet, dIron, dRust, dWater, dWood, dBone, dSheet, dFlame, dGlowRed, dGlass;
        static System.Random drng;
        static readonly List<Vector3> lightsPlaced = new List<Vector3>();

        static readonly Vector3[] Dirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };   // N S E W
        static readonly int[] Dx = { 0, 0, 1, -1 }, Dy = { -1, 1, 0, 0 };

        static void BuildDungeon(Terrain terrain)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(KayKitDungeon + "wall.fbx") == null)
            {
                Debug.LogWarning("[WaterRoad] no KayKit dungeon kit under " + KayKitDungeon + ": the dungeon is not built");
                return;
            }
            kitCache.Clear();
            DungeonMaterials();
            BuildDungeonBodies();
            var root = new GameObject("Reborn Dungeon").transform;
            root.gameObject.AddComponent<DungeonMood>();
            foreach (DungeonLayout.Floor f in DungeonLayout.Floors) BuildFloor(f, root);
            HillDoor(terrain, root);
            CellarStone(root);
            Debug.Log("[WaterRoad] dungeon built: " + DungeonLayout.Floors.Length + " floors");
        }

        // ---- Materials and bodies ----

        static Material Textured(string name, Color tint, float smooth, string texture)
        {
            Material m = Mat(name, tint, smooth);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void DungeonMaterials()
        {
            string atlas = KayKitDungeon + "dungeon_texture.png";
            dStone = Textured("DungeonStone", new Color(0.6f, 0.64f, 0.6f), 0.32f, atlas);
            dFloor = Textured("DungeonFloor", new Color(0.52f, 0.55f, 0.5f), 0.42f, atlas);
            dCeiling = Textured("DungeonCeiling", new Color(0.33f, 0.35f, 0.34f), 0.2f, atlas);
            dBone = Textured("DungeonBone", new Color(0.82f, 0.8f, 0.72f), 0.15f, KayKitSkeletons + "skeleton_texture.png");
            dMoss = Mat("DungeonMoss", new Color32(0x3F, 0x5A, 0x2E, 255), 0.18f);
            dWet = Mat("DungeonWet", new Color(0.05f, 0.06f, 0.06f), 0.93f);
            dIron = Mat("DungeonIron", new Color32(0x3A, 0x3D, 0x40, 255), 0.55f);
            dRust = Mat("DungeonRust", new Color32(0x5A, 0x3A, 0x28, 255), 0.25f);
            dWater = Mat("DungeonWater", new Color(0.04f, 0.06f, 0.06f), 0.97f);
            dWood = Mat("DungeonWood", new Color32(0x3A, 0x2A, 0x1E, 255), 0.1f);
            dSheet = Mat("DungeonSheet", new Color(0.74f, 0.72f, 0.66f), 0.1f);
            dGlass = Mat("DungeonGlass", new Color(0.09f, 0.07f, 0.09f), 0.95f);
            dFlame = Emissive("DungeonFlame", new Color(1f, 0.55f, 0.2f), 4f);
            dGlowRed = Emissive("DungeonGlowRed", new Color(0.85f, 0.15f, 0.25f), 3f);
        }

        /// <summary>The skeletons as NpcVisual loads them: body, bone material, weapon in the hand slot.</summary>
        static void BuildDungeonBodies()
        {
            Directory.CreateDirectory(DungeonResources);
            if (!BuildSkeletonBodies())
                BuildKayKitBodies();
            BuildShadeMaterial();
        }

        static void BuildKayKitBodies()
        {
            var bodies = new (string body, (string weapon, string slot)[] gear)[]
            {
                ("Skeleton_Minion", new[] { ("Skeleton_Axe", "handslot.r") }),
                ("Skeleton_Warrior", new[] { ("Skeleton_Blade", "handslot.r"), ("Skeleton_Shield_Small_A", "handslot.l") }),
                ("Skeleton_Rogue", new[] { ("Skeleton_Crossbow", "handslot.r") }),
                ("Skeleton_Mage", new[] { ("Skeleton_Staff", "handslot.r") }),
                ("Skeleton_Bare", new (string, string)[0]),   // the reader: the minion's body, empty-handed
            };
            foreach (var (body, gear) in bodies)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitSkeletons + (body == "Skeleton_Bare" ? "Skeleton_Minion" : body) + ".fbx");
                if (src == null) { Debug.LogWarning("[WaterRoad] no " + body); continue; }
                var go = Object.Instantiate(src);
                go.name = body;
                // Weapons are set against the idle pose: hold still in Idle's first frame, then stand each
                // weapon up in the body's own frame (axe, blade and staff upright and tipped 20 degrees
                // forward, the shield face out, the crossbow pointing ahead) and let the hand carry it.
                var idleAnim = go.GetComponent<Animation>();
                if (idleAnim != null)
                    foreach (AnimationState st in idleAnim)
                        if (st.name.EndsWith("Idle")) { st.clip.SampleAnimation(go, 0f); break; }
                foreach (var (weapon, slot) in gear)
                {
                    Transform hand = FindDeep(go.transform, slot);
                    var w = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitSkeletons + weapon + ".fbx");
                    if (hand == null || w == null) { Debug.LogWarning($"[WaterRoad] {body}: no {slot} or {weapon}"); continue; }
                    var wi = Object.Instantiate(w, hand, false);
                    wi.name = weapon;
                    // KayKit's weapon files carry a 100x root scale and a -90 X turn (Blender's Z up):
                    // keep both, or the weapon is a centimetre long and lies on its side.
                    wi.transform.localPosition = Vector3.zero;
                    wi.transform.localScale = w.transform.localScale;
                    bool flat = weapon.Contains("Shield") || weapon.Contains("Crossbow");
                    float turn = weapon.Contains("Crossbow") ? 90f : 0f;
                    wi.transform.rotation = go.transform.rotation * Quaternion.Euler(flat ? 0f : 20f, turn, 0f) * w.transform.localRotation;
                }
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = dBone;
                    r.sharedMaterials = mats;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
                }
                var anim = go.GetComponent<Animation>();
                if (anim != null) anim.cullingType = AnimationCullingType.BasedOnRenderers;
                PrefabUtility.SaveAsPrefabAsset(go, $"{DungeonResources}/{body}.prefab");
                Object.DestroyImmediate(go);
            }
            // KayKit has no town skeletons: drop any left from a skeleton-model build so the town falls
            // back to NpcVisual's own bones.
            AssetDatabase.DeleteAsset($"{DungeonResources}/Skeleton_Town.prefab");
            AssetDatabase.DeleteAsset($"{DungeonResources}/Skeleton_Bound.prefab");
        }

        static void BuildShadeMaterial()
        {
            // The shades' see-through stuff, as an asset so its transparent variant is kept in builds.
            string shadePath = DungeonResources + "/Shade.mat";
            var shade = AssetDatabase.LoadAssetAtPath<Material>(shadePath);
            if (shade == null) { shade = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(shade, shadePath); }
            shade.shader = Shader.Find("Universal Render Pipeline/Lit");
            shade.SetFloat("_Surface", 1f);
            shade.SetFloat("_Blend", 0f);
            shade.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            shade.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            shade.SetFloat("_ZWrite", 0f);
            shade.SetOverrideTag("RenderType", "Transparent");
            shade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            shade.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            shade.SetColor("_BaseColor", new Color(0.72f, 0.82f, 0.9f, 0.36f));
            shade.EnableKeyword("_EMISSION");
            shade.SetColor("_EmissionColor", new Color(0.22f, 0.32f, 0.42f));
            EditorUtility.SetDirty(shade);
            AssetDatabase.SaveAssets();
        }

        // ---- The skeleton model (CGTrader, gitignored under Assets/ThirdParty/Skeleton) ----

        const float SkeletonHeadTop = 1.74f;   // top of the skull, in metres: a little under the players' 1.8

        /// <summary>The skeleton bodies from the CGTrader model when Tools/import_store_assets.py skeleton has
        /// put it in Assets/ThirdParty/Skeleton: the dungeon's four (same prefab names, so the enemy defs do
        /// not change) and the Reborn bank's two (town skeletons and the acolytes' bound pets). Each holds
        /// KayKit's weapons in its own hands. False when the model is not there (KayKit's are used).</summary>
        static bool BuildSkeletonBodies()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ArtImport.SkeletonFbx);
            if (src == null) return false;
            Material bone = SkeletonMaterial();
            // Only what each skeleton fights with and can drop is in its hands (Bruce, 12-13): the minion
            // and the guard the rusted mace (the guard its iron shield too), the archer its old bow, the mage
            // the burnt staff, the bank's skeletons the rusty sword. The reader and the bound pets drop
            // nothing to fight with, so they fight with their hands.
            var bodies = new (string body, (string weapon, bool left, float length)[] gear)[]
            {
                ("Skeleton_Minion", new[] { ("mace", false, 0.7f) }),
                ("Skeleton_Warrior", new[] { ("mace", false, 0.78f), ("Skeleton_Shield_Small_A", true, 0.62f) }),
                ("Skeleton_Rogue", new[] { ("bow", true, 1.2f) }),
                ("Skeleton_Mage", new[] { ("Skeleton_Staff", false, 1.65f) }),
                ("Skeleton_Town", new[] { ("Skeleton_Blade", false, 0.9f) }),
                ("Skeleton_Bare", new (string, bool, float)[0]),
                ("Skeleton_Bound", new (string, bool, float)[0]),
            };
            foreach (var (body, gear) in bodies)
            {
                var root = new GameObject(body);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "Model";
                go.transform.SetParent(root.transform, false);
                var anim = go.GetComponent<Animation>();
                AnimationClip idle = anim != null ? anim.GetClip("idle") : null;
                if (idle != null) { idle.SampleAnimation(go, 0f); anim.clip = idle; anim.playAutomatically = true; }
                if (anim != null) anim.cullingType = AnimationCullingType.BasedOnRenderers;

                // Stand it on the ground at our height: the skull's top bone sets the scale, the toes the floor.
                Transform head = FindDeep(go.transform, "Bip01_Head2"), lToe = FindDeep(go.transform, "Bip01_L_Toe0"), rToe = FindDeep(go.transform, "Bip01_R_Toe0");
                if (head != null && lToe != null && rToe != null)
                {
                    float floor = Mathf.Min(lToe.position.y, rToe.position.y);
                    float tall = head.position.y - floor;
                    if (tall > 0.01f) go.transform.localScale *= (SkeletonHeadTop - 0.07f) / tall;
                    floor = Mathf.Min(lToe.position.y, rToe.position.y) - 0.025f;
                    go.transform.localPosition -= new Vector3(0, floor, 0);
                }

                foreach (var (weapon, left, length) in gear)
                {
                    Transform hand = FindDeep(go.transform, left ? "Bip01_L_Hand" : "Bip01_R_Hand");
                    Transform fingers = FindDeep(go.transform, left ? "Bip01_L_Finger2" : "Bip01_R_Finger2");
                    GameObject wi = SkeletonWeapon(weapon);
                    if (hand == null || wi == null) { Debug.LogWarning($"[WaterRoad] {body}: no hand or {weapon}"); continue; }
                    // Sized to a real length (KayKit's are for its short, big-handed skeletons), then held in the
                    // palm standing in the body's frame: mace, blade and staff upright and tipped forward, the
                    // shield face out at the side, the bow upright in the left hand.
                    Bounds bb = WorldBounds(wi);
                    float longest = Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z));
                    if (longest > 1e-4f) wi.transform.localScale *= length / longest;
                    bool shield = weapon.Contains("Shield"), bow = weapon == "bow";
                    float tilt = shield ? 0f : bow ? 8f : 25f;
                    float turn = shield ? (left ? -90f : 90f) : bow ? 90f : 0f;
                    wi.transform.rotation = root.transform.rotation * Quaternion.Euler(tilt, turn, 0f);
                    Vector3 grip = fingers != null ? Vector3.Lerp(hand.position, fingers.position, 0.6f) : hand.position;
                    wi.transform.position = grip;
                    wi.transform.SetParent(hand, true);
                }

                // Two pinpricks of red where the eyes were.
                Transform skull = FindDeep(go.transform, "Bip01_Head1");
                if (skull != null && head != null)
                {
                    Vector3 eyes = Vector3.Lerp(skull.position, head.position, 0.55f) + root.transform.forward * 0.085f;
                    foreach (float sx in new[] { -0.032f, 0.032f })
                    {
                        var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.DestroyImmediate(eye.GetComponent<Collider>());
                        eye.name = "Eye";
                        eye.transform.position = eyes + root.transform.right * sx;
                        eye.transform.localScale = Vector3.one * 0.022f;
                        eye.GetComponent<Renderer>().sharedMaterial = dGlowRed;
                        eye.transform.SetParent(skull, true);
                    }
                }

                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "Eye" || r is MeshRenderer && r.sharedMaterial != null && (r.sharedMaterial.name.StartsWith("Skeleton") || r.sharedMaterial.name.StartsWith("Weapon") || r.sharedMaterial.name.StartsWith("Staff"))) continue;
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = r is SkinnedMeshRenderer ? bone : dBone;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; smr.localBounds = new Bounds(new Vector3(0, 0.9f, 0) / go.transform.localScale.y, Vector3.one * 2.6f / go.transform.localScale.y); }
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{DungeonResources}/{body}.prefab");
                Object.DestroyImmediate(root);
            }
            Debug.Log("[WaterRoad] skeleton bodies built from " + ArtImport.SkeletonFbx);
            return true;
        }

        /// <summary>A weapon standing along +Y with its grip at the origin: a KayKit skeleton weapon by file
        /// name, or one of the two KayKit has none of, blocked out in the item's colour ("mace", "bow").</summary>
        static GameObject SkeletonWeapon(string weapon)
        {
            var holder = new GameObject(weapon);
            GameObject P(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default)
            {
                var g = GameObject.CreatePrimitive(t);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(holder.transform, false);
                g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
                g.GetComponent<Renderer>().sharedMaterial = m;
                return g;
            }
            // The modelled weapons (Art/Blender/weapons.py) when they are built: the same sword, mace and staff
            // the players hold.
            string modelled = weapon switch { "mace" => "Mace", "Skeleton_Staff" => "Staff", "Skeleton_Blade" => "Sword", _ => null };
            var model = modelled != null ? AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Resources/Weapons/{modelled}.prefab") : null;
            if (model != null)
            {
                var mi = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(mi, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                mi.name = modelled;
                mi.transform.SetParent(holder.transform, false);
                mi.transform.localPosition = Vector3.zero;
                mi.transform.localRotation = Quaternion.identity;
                return holder;
            }
            switch (weapon)
            {
                case "mace":   // rusted_mace: an ash haft, an iron head with six flanges
                {
                    Material haft = Mat("SkeletonHaft", new Color32(0x4A, 0x3A, 0x2A, 255), 0.15f);
                    Material iron = Mat("SkeletonMace", new Color32(0x6E, 0x5A, 0x48, 255), 0.35f);
                    P(PrimitiveType.Cylinder, new Vector3(0, 0.25f, 0), new Vector3(0.035f, 0.38f, 0.035f), haft);
                    P(PrimitiveType.Sphere, new Vector3(0, 0.66f, 0), new Vector3(0.12f, 0.15f, 0.12f), iron);
                    for (int i = 0; i < 6; i++)
                        P(PrimitiveType.Cube, new Vector3(0, 0.66f, 0), new Vector3(0.2f, 0.17f, 0.02f), iron, new Vector3(0, i * 30f, 0));
                    P(PrimitiveType.Cylinder, new Vector3(0, -0.12f, 0), new Vector3(0.05f, 0.02f, 0.05f), iron);
                    return holder;
                }
                case "bow":    // old_bow: dark yew in three bent pieces, a pale string
                {
                    Material yew = Mat("SkeletonBow", new Color32(0x4A, 0x3A, 0x2A, 255), 0.2f);
                    Material cord = Mat("SkeletonBowString", new Color32(0xC9, 0xB4, 0x6A, 255), 0.1f);
                    P(PrimitiveType.Cube, Vector3.zero, new Vector3(0.04f, 0.42f, 0.035f), yew);
                    P(PrimitiveType.Cube, new Vector3(0, 0.39f, -0.05f), new Vector3(0.03f, 0.4f, 0.028f), yew, new Vector3(-16, 0, 0));
                    P(PrimitiveType.Cube, new Vector3(0, -0.39f, -0.05f), new Vector3(0.03f, 0.4f, 0.028f), yew, new Vector3(16, 0, 0));
                    P(PrimitiveType.Cube, new Vector3(0, 0, -0.105f), new Vector3(0.006f, 1.16f, 0.006f), cord);
                    return holder;
                }
            }
            var w = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitSkeletons + weapon + ".fbx");
            if (w == null) { Object.DestroyImmediate(holder); return null; }
            // KayKit's weapon roots carry a 100x scale and a -90 X turn (Blender's Z up): keep both.
            var wi = Object.Instantiate(w, holder.transform, false);
            wi.name = weapon;
            wi.transform.localPosition = Vector3.zero;
            wi.transform.localRotation = w.transform.localRotation;
            wi.transform.localScale = w.transform.localScale;
            return holder;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>URP Lit from the model's Unity 5 metal/roughness set: albedo, and metallic with
        /// smoothness in its alpha. Kept beside the model (gitignored) since it points at its textures.</summary>
        static Material SkeletonMaterial()
        {
            string path = ArtImport.SkeletonDir + "Skeleton_Body.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtImport.SkeletonDir + "Skeleton_Body_Albedo.png");
            var metal = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtImport.SkeletonDir + "Skeleton_Body_MetallicSmoothness.png");
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", new Color(0.93f, 0.91f, 0.86f));
            if (metal != null)
            {
                m.SetTexture("_MetallicGlossMap", metal);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", 0.55f);       // scales the map's alpha
                m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            else { m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.25f); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        // ---- Pieces ----

        static GameObject Kit(string name, Transform parent, Vector3 pos, float yaw, Vector3 scale, Material mat)
        {
            if (!kitCache.TryGetValue(name, out GameObject src))
            {
                src = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitDungeon + name + ".fbx");
                kitCache[name] = src;
            }
            if (src == null) { Debug.LogWarning("[WaterRoad] no KayKit piece " + name); return null; }
            var go = Object.Instantiate(src, parent, false);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.transform.localScale = scale;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        static GameObject Block(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, float yaw = 0f, PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(euler.x, yaw + euler.y, euler.z);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        /// <summary>A box players and the dead cannot pass; its top is never walkable.</summary>
        static GameObject Solid(Transform parent, string name, Vector3 center, Vector3 size, float yaw = 0f, bool walkable = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            if (!walkable) { var mod = go.AddComponent<NavMeshModifier>(); mod.overrideArea = true; mod.area = 1; }
            return go;
        }

        static void PointLight(Transform parent, Vector3 at, Color color, float range, float intensity, bool flicker)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<TorchFlicker>();
            lightsPlaced.Add(at);
        }

        static bool LightNear(Vector3 p, float d)
        {
            foreach (Vector3 q in lightsPlaced) if ((q - p).sqrMagnitude < d * d) return true;
            return false;
        }

        static float R() => (float)drng.NextDouble();

        static bool Solid(char c) => c == '#' || c == 'L';

        // ---- A floor ----

        static void BuildFloor(DungeonLayout.Floor f, Transform root)
        {
            var fr = new GameObject(Cap(f.name)).transform;
            fr.SetParent(root, false);
            drng = new System.Random(Seed + 7000 + f.index * 101);
            lightsPlaced.Clear();
            var walls = new GameObject("Walls").transform; walls.SetParent(fr, false);
            var floors = new GameObject("Floor").transform; floors.SetParent(fr, false);
            var props = new GameObject("Props").transform; props.SetParent(fr, false);
            var lights = new GameObject("Lights").transform; lights.SetParent(fr, false);
            float y0 = f.origin.y;

            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                {
                    char c = f.At(x, y);
                    if (c == '#') continue;
                    Vector3 cc = f.CellCenter(x, y);
                    // Ceiling over everything open (and over the shelves), with joists every third row.
                    Kit("floor_tile_large", floors, cc + Vector3.up * DungeonLayout.WallHeight, 0f, new Vector3(1f, -1f, 1f), dCeiling);
                    if (y % 3 == 0 && c != 'L') Block("Joist", floors, cc + Vector3.up * (DungeonLayout.WallHeight - 0.25f), new Vector3(4.02f, 0.35f, 0.4f), dWood);
                    if (c == 'L') { Solid(walls, "Shelves", cc + Vector3.up * 2.5f, new Vector3(4f, 5f, 4f)); continue; }
                    if (c != 'D') FloorTile(f, x, y, cc, floors, props);

                    for (int d = 0; d < 4; d++)
                    {
                        char n = f.At(x + Dx[d], y + Dy[d]);
                        if (Solid(n)) Wall(f, cc, d, n == 'L', walls, props, lights);
                    }
                    CellContent(f, x, y, c, cc, props, lights, fr);
                }

            Stairways(f, fr, props, lights);
            Spawns(f, fr);
            Markers(f, fr);
        }

        static void FloorTile(DungeonLayout.Floor f, int x, int y, Vector3 cc, Transform floors, Transform props)
        {
            char c = f.At(x, y);
            float yaw = 90f * drng.Next(4);
            string tile = c == ',' ? (R() < 0.5f ? "floor_dirt_large" : "floor_dirt_large_rocky")
                        : c == 'g' ? "floor_tile_big_grate"
                        : R() < 0.85f ? "floor_tile_large" : "floor_tile_large_rocks";
            Kit(tile, floors, cc, yaw, Vector3.one, dFloor);
            var col = Solid(floors, "Ground", cc + Vector3.down * 0.2f, new Vector3(4f, 0.4f, 4f), 0f, true);
            col.transform.SetParent(floors, true);
            if (c == 'w')
                Block("Water", floors, cc + Vector3.up * 0.07f, new Vector3(4f, 4f, 1f), dWater, 0f, PrimitiveType.Quad, new Vector3(90, 0, 0));
            // Damp: moss in the low places, more of it where the floor is wet.
            int moss = c == ',' || c == 'w' ? 2 + drng.Next(3) : R() < 0.18f ? 1 : 0;
            for (int i = 0; i < moss; i++)
            {
                Vector3 p = cc + new Vector3(R() * 3.2f - 1.6f, 0.03f, R() * 3.2f - 1.6f);
                Block("Moss", props, p, new Vector3(0.6f + R() * 1.4f, 0.05f, 0.5f + R() * 1.2f), dMoss, R() * 360f, PrimitiveType.Sphere);
            }
        }

        /// <summary>A wall on one side of an open cell, facing into it, with what grows and hangs on it.</summary>
        static void Wall(DungeonLayout.Floor f, Vector3 cc, int d, bool shelves, Transform walls, Transform props, Transform lights)
        {
            Vector3 dir = Dirs[d];
            Vector3 edge = cc + dir * (DungeonLayout.Cell / 2f);
            float yaw = Quaternion.LookRotation(-dir).eulerAngles.y;
            float r = R();
            string piece = shelves ? "wall_shelves" : r < 0.55f ? "wall" : r < 0.75f ? "wall_cracked" : r < 0.88f ? "wall_arched" : "wall_pillar";
            GameObject w = Kit(piece, walls, edge, yaw, new Vector3(1f, WallScaleY, 1f), dStone);
            if (w == null) return;
            var box = w.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 2f, 0); box.size = new Vector3(4f, 4f, 1f);
            var mod = w.AddComponent<NavMeshModifier>(); mod.overrideArea = true; mod.area = 1;
            if (shelves) { ShelfCandles(f, edge, dir, yaw, props, lights); return; }

            Vector3 face = edge - dir * 0.52f;
            Vector3 along = Quaternion.Euler(0, 90, 0) * dir;
            // Moss along the foot of the wall, and the wall weeping in dark streaks.
            if (R() < 0.45f || f.index == 2)
                Block("Moss", props, face + Vector3.up * 0.15f - dir * 0.05f, new Vector3(3.2f + R() * 0.8f, 0.3f + R() * 0.3f, 0.22f), dMoss, yaw);
            int streaks = R() < 0.5f ? drng.Next(1, 4) : 0;
            for (int i = 0; i < streaks; i++)
            {
                float h = 1.2f + R() * 2.6f;
                Block("Wet", props, face + along * (R() * 3f - 1.5f) + Vector3.up * (DungeonLayout.WallHeight - h / 2f - 0.1f) - dir * 0.02f,
                    new Vector3(0.18f + R() * 0.5f, h, 0.02f), dWet, yaw);
            }
            // Pipes that go nowhere: iron, rusting, along the top of some walls.
            if (R() < 0.3f)
            {
                Block("Pipe", props, face + Vector3.up * 4.25f - dir * 0.3f, new Vector3(0.2f, 2.02f, 0.2f), R() < 0.3f ? dRust : dIron, yaw, PrimitiveType.Cylinder, new Vector3(0, 0, 90));
                for (int k = -1; k <= 1; k += 2)
                    Block("Bracket", props, face + Vector3.up * 4.25f - dir * 0.15f + along * k * 1.4f, new Vector3(0.08f, 0.32f, 0.32f), dIron, yaw);
                if (R() < 0.25f)
                    Block("Pipe Down", props, face + Vector3.up * 2.1f - dir * 0.3f + along * 1.7f, new Vector3(0.18f, 2.1f, 0.18f), dIron, yaw, PrimitiveType.Cylinder);
            }
            // A torch, if the dark has gone on long enough.
            Vector3 torchAt = face - dir * 0.05f + Vector3.up * 2.4f;
            if (piece != "wall_pillar" && !LightNear(torchAt, f.index == 2 ? 9f : 8f) && R() < 0.9f)
            {
                GameObject t = Kit("torch_mounted", props, torchAt, yaw, Vector3.one * 1.1f, dWood);
                Block("Flame", props, torchAt + Vector3.up * 0.75f - dir * 0.45f, new Vector3(0.16f, 0.26f, 0.16f), dFlame, 0f, PrimitiveType.Sphere);
                PointLight(lights, torchAt + Vector3.up * 0.8f - dir * 0.9f, new Color(1f, 0.62f, 0.34f), 15f, 9f, true);
            }
        }

        /// <summary>The stacks: now and then a candle on a shelf, the only warm light in the library.</summary>
        static void ShelfCandles(DungeonLayout.Floor f, Vector3 edge, Vector3 dir, float yaw, Transform props, Transform lights)
        {
            Vector3 at = edge - dir * 0.95f + Vector3.up * 1.55f;
            if (LightNear(at, 9f) || R() > 0.4f) return;
            Kit("candle_triple", props, at, yaw, Vector3.one, dWood);
            Block("Flame", props, at + Vector3.up * 0.85f, new Vector3(0.07f, 0.12f, 0.07f), dFlame, 0f, PrimitiveType.Sphere);
            PointLight(lights, at + Vector3.up * 1f - dir * 0.4f, new Color(1f, 0.72f, 0.42f), 10f, 5f, true);
        }

        static void CellContent(DungeonLayout.Floor f, int x, int y, char c, Vector3 cc, Transform props, Transform lights, Transform fr)
        {
            switch (c)
            {
                case 'P':
                {
                    Kit(R() < 0.6f ? "pillar_decorated" : "pillar", props, cc, 90f * drng.Next(4), new Vector3(1f, WallScaleY, 1f), dStone);
                    Solid(props, "Pillar", cc + Vector3.up * 2.5f, new Vector3(1.7f, 5f, 1.7f));
                    if (R() < 0.6f) Block("Moss", props, cc + Vector3.up * 0.2f, new Vector3(2.1f, 0.35f, 2.1f), dMoss, R() * 90f);
                    break;
                }
                case 'b':
                {
                    string[] heap = { "barrel_large", "barrel_small_stack", "crates_stacked", "box_stacked", "box_large", "trunk_medium_A" };
                    int n = 1 + drng.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = cc + new Vector3(R() * 1.6f - 0.8f, 0, R() * 1.6f - 0.8f);
                        GameObject g = Kit(heap[drng.Next(heap.Length)], props, p, R() * 360f, Vector3.one, dWood);
                        SolidFromRenderers(g, props);
                    }
                    break;
                }
                case 'c':
                {
                    GameObject g = Kit(R() < 0.7f ? "bed_frame" : "bed_decorated", props, cc, Open(f, x, y - 1) || Open(f, x, y + 1) ? 0f : 90f, Vector3.one, dWood);
                    SolidFromRenderers(g, props);
                    break;
                }
                case 't':
                {
                    float yaw = Open(f, x - 1, y) && Open(f, x + 1, y) ? 90f : 0f;
                    GameObject g = Kit(R() < 0.5f ? "table_long" : "table_long_decorated_A", props, cc, yaw, Vector3.one, dWood);
                    SolidFromRenderers(g, props);
                    if (R() < 0.75f) Sheeted(props, cc + Vector3.up * 1.0f, yaw);
                    break;
                }
                case 'T':
                    Vat(props, lights, cc);
                    break;
                case 'B':
                {
                    GameObject desk = Kit("table_medium", props, cc, 0f, new Vector3(1.3f, 1f, 1f), dWood);
                    SolidFromRenderers(desk, props);
                    Kit("chair", props, cc + Vector3.back * 1.5f, 0f, Vector3.one, dWood);
                    Kit("candle_triple", props, cc + new Vector3(0.6f, 1f, 0.2f), 0f, Vector3.one, dWood);
                    Block("Flame", props, cc + new Vector3(0.6f, 1.85f, 0.2f), new Vector3(0.07f, 0.12f, 0.07f), dFlame, 0f, PrimitiveType.Sphere);
                    for (int i = 0; i < 5; i++)
                        Block("Book", props, cc + new Vector3(R() * 1.6f - 0.9f, 1.05f + i * 0.07f, R() * 0.8f - 0.4f), new Vector3(0.4f, 0.07f, 0.55f), i % 2 == 0 ? dRust : dWood, R() * 40f);
                    PointLight(lights, cc + new Vector3(0.6f, 2.4f, 0.2f), new Color(1f, 0.72f, 0.42f), 11f, 5f, true);
                    break;
                }
                case 'W':
                    // Where the dead come up: the flagstones are already cracked and lifted.
                    for (int i = 0; i < 3; i++)
                        Block("Lifted", props, cc + new Vector3(R() * 2.4f - 1.2f, 0.06f, R() * 2.4f - 1.2f), new Vector3(0.9f, 0.12f, 0.7f), dStone, R() * 360f, PrimitiveType.Cube, new Vector3(R() * 14f, 0, R() * 14f));
                    break;
                case 'X':
                    LabDoor(f, x, y, cc, props, lights, fr);
                    break;
            }
            // The basement's red: a few low lights that make the water look like something else.
            if (f.index == 2 && (c == 'w') && !LightNear(cc, 14f))
                PointLight(lights, cc + Vector3.up * 1.2f, new Color(0.75f, 0.18f, 0.3f), 9f, 2.5f, false);
        }

        static bool Open(DungeonLayout.Floor f, int x, int y) => !Solid(f.At(x, y));

        static void SolidFromRenderers(GameObject g, Transform parent)
        {
            if (g == null) return;
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            Solid(parent, g.name + " Block", b.center, b.size + new Vector3(0.1f, 0, 0.1f));
        }

        /// <summary>Somebody under a sheet on a lab table. Not dead: not anything.</summary>
        static void Sheeted(Transform props, Vector3 top, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Block("Body", props, top + Vector3.up * 0.18f, new Vector3(0.6f, 0.95f, 0.38f), dSheet, yaw, PrimitiveType.Capsule, new Vector3(90, 0, 0));
            Block("Head", props, top + Vector3.up * 0.2f + q * Vector3.forward * 1.15f, new Vector3(0.34f, 0.3f, 0.36f), dSheet, yaw, PrimitiveType.Sphere);
            Block("Feet", props, top + Vector3.up * 0.16f + q * Vector3.back * 1.05f, new Vector3(0.45f, 0.24f, 0.25f), dSheet, yaw);
        }

        /// <summary>A vat of something that glows the colour of the Reborn's eyes, banded in iron.</summary>
        static void Vat(Transform props, Transform lights, Vector3 cc)
        {
            Block("Vat Glass", props, cc + Vector3.up * 1.3f, new Vector3(2.2f, 1.3f, 2.2f), dGlass, 0f, PrimitiveType.Cylinder);
            Block("Vat Liquid", props, cc + Vector3.up * 1.15f, new Vector3(2.0f, 1.1f, 2.0f), dGlowRed, 0f, PrimitiveType.Cylinder);
            foreach (float h in new[] { 0.15f, 1.3f, 2.5f })
                Block("Band", props, cc + Vector3.up * h, new Vector3(2.32f, 0.08f, 2.32f), dIron, 0f, PrimitiveType.Cylinder);
            Block("Pipe Up", props, cc + Vector3.up * 3.8f, new Vector3(0.25f, 1.25f, 0.25f), dIron, 0f, PrimitiveType.Cylinder);
            Solid(props, "Vat", cc + Vector3.up * 1.3f, new Vector3(2.3f, 2.6f, 2.3f));
            PointLight(lights, cc + Vector3.up * 2.9f, new Color(0.85f, 0.2f, 0.32f), 8f, 2.8f, false);
        }

        /// <summary>The lab's iron door: no handle, no keyhole. It listens.</summary>
        static void LabDoor(DungeonLayout.Floor f, int x, int y, Vector3 cc, Transform props, Transform lights, Transform fr)
        {
            bool ns = Open(f, x, y - 1) && Open(f, x, y + 1);
            Vector3 outDir = ns ? Vector3.forward : Vector3.left;          // the hall side (north, or west)
            float yaw = Quaternion.LookRotation(outDir).eulerAngles.y;
            GameObject frame = Kit("wall_doorway", props, cc, yaw, new Vector3(1f, WallScaleY, 1f), dStone);
            Block("Iron Door", props, cc + Vector3.up * 1.7f, new Vector3(2.3f, 3.4f, 0.22f), dIron, yaw);
            for (int i = 0; i < 4; i++)
                for (int k = -1; k <= 1; k += 2)
                    Block("Rivet", props, cc + Vector3.up * (0.4f + i * 0.9f) + Quaternion.Euler(0, yaw, 0) * new Vector3(k * 0.95f, 0, 0.13f), Vector3.one * 0.09f, dRust, yaw);
            Block("Glow Under", props, cc - outDir * 0.15f + Vector3.up * 0.03f, new Vector3(2.2f, 0.04f, 0.3f), dGlowRed, yaw);
            Solid(props, "Door", cc + Vector3.up * 2.5f, new Vector3(4f, 5f, 1.2f), yaw);
            Talker(fr, DungeonLayout.LabDoor, cc + outDir * 1.4f, yaw);
            Talker(fr, DungeonLayout.LabDoorInside, cc - outDir * 1.4f, yaw + 180f);
            Marker(fr, DungeonLayout.LabOutside, "the iron door", cc + outDir * 3.4f, yaw, 3f);
            Marker(fr, DungeonLayout.LabInside, "the lab", cc - outDir * 3.4f, yaw + 180f, 3f);
        }

        static void Talker(Transform parent, string id, Vector3 at, float yaw)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.1f;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var t = go.AddComponent<Talker>();
            t.id = id;
            t.displayName = "Iron door";
            t.role = "";
        }

        static WorldMarker Marker(Transform parent, string id, string name, Vector3 at, float yaw, float radius)
        {
            var go = new GameObject("Marker " + id);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            return AddWorldMarker(go, id, name, radius);
        }

        // ---- Stairs ----

        static (Vector3 center, int minX, int minY, int maxX, int maxY) BlockOf(DungeonLayout.Floor f, char c)
        {
            int minX = 999, minY = 999, maxX = -1, maxY = -1;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    if (f.At(x, y) == c) { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            if (maxX < 0) return (Vector3.zero, -1, -1, -1, -1);
            return (f.Center(c), minX, minY, maxX, maxY);
        }

        /// <summary>Which side of a block is rock all along (for stairs up against it): 0 N, 1 S, 2 E, 3 W, or -1.</summary>
        static int RockSide(DungeonLayout.Floor f, int minX, int minY, int maxX, int maxY)
        {
            bool Row(int yy) { for (int x = minX; x <= maxX; x++) if (!Solid(f.At(x, yy))) return false; return true; }
            bool Col(int xx) { for (int y = minY; y <= maxY; y++) if (!Solid(f.At(xx, y))) return false; return true; }
            if (Row(minY - 1)) return 0;
            if (Col(minX - 1)) return 3;
            if (Col(maxX + 1)) return 2;
            if (Row(maxY + 1)) return 1;
            return -1;
        }

        static Vector3 SideEdge(DungeonLayout.Floor f, (Vector3 center, int minX, int minY, int maxX, int maxY) b, int side)
        {
            float halfW = (b.maxX - b.minX + 1) * DungeonLayout.Cell / 2f, halfH = (b.maxY - b.minY + 1) * DungeonLayout.Cell / 2f;
            return b.center + Dirs[side] * (side < 2 ? halfH : halfW);
        }

        static void Stairways(DungeonLayout.Floor f, Transform fr, Transform props, Transform lights)
        {
            int i = f.index;
            // The way you came in: stairs up against the rock, into the dark.
            char upChar = i == 0 ? 'U' : 'A';
            var up = BlockOf(f, upChar);
            if (up.minX >= 0)
            {
                string to = i == 0 ? DungeonLayout.HillLanding : DungeonLayout.StairsDown(i - 1);
                Vector3 foot = StairsUp(f, up, props, fr, "up_" + i, to, "Go up the stairs", out float away);
                // Arrivals stand at the foot, facing away from the stairs, into the floor.
                Marker(fr, DungeonLayout.Landing(i), Cap(f.name), foot, away, 4f);
            }
            // The basement's way back up to the hill.
            var exit = BlockOf(f, 'E');
            if (exit.minX >= 0) StairsUp(f, exit, props, fr, "out", DungeonLayout.HillLanding, "Climb the long stairs back up to the hill", out _);
            // And down.
            var down = BlockOf(f, 'D');
            if (down.minX >= 0) StairsDown(f, down, props, lights, fr);
        }

        /// <summary>Stairs rising against the block's rock side into the ceiling; returns where you stand at their foot.</summary>
        static Vector3 StairsUp(DungeonLayout.Floor f, (Vector3 center, int minX, int minY, int maxX, int maxY) b, Transform props, Transform fr, string id, string to, string prompt, out float awayYaw)
        {
            int side = RockSide(f, b.minX, b.minY, b.maxX, b.maxY);
            if (side < 0) side = 0;
            Vector3 wall = SideEdge(f, b, side);
            Vector3 into = -Dirs[side];
            float yaw = Quaternion.LookRotation(into).eulerAngles.y;      // KayKit stairs go down toward local +z
            awayYaw = yaw;
            // The box keeps everyone off the steps; sight goes by the steps' real shape (low at the front).
            GameObject steps = Kit("stairs_wide", props, wall, yaw, Vector3.one, dStone);
            if (steps != null)
                foreach (MeshFilter mf in steps.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Solid(props, "Stairs", wall + into * 2f + Vector3.up * 2.5f, new Vector3(7f, 5f, 4f), yaw).AddComponent<WaterRoad.Combat.SightThrough>();
            Vector3 foot = wall + into * 5f;
            var go = new GameObject("Stairs " + id);
            go.transform.SetParent(fr, false);
            go.transform.position = wall + into * 4.4f;
            var st = go.AddComponent<DungeonStairs>();
            st.id = id; st.to = to; st.prompt = prompt; st.range = 4.5f;
            return foot;
        }

        /// <summary>A NavMesh link (both ways) for stairs the baked NavMesh can't climb, so NPCs can follow
        /// people up and down them.</summary>
        internal static void StairLink(Transform parent, string name, Vector3 from, Vector3 to, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            var link = go.AddComponent<NavMeshLink>();
            link.startPoint = go.transform.InverseTransformPoint(from);
            link.endPoint = go.transform.InverseTransformPoint(to);
            link.width = width;
            link.bidirectional = true;
            link.autoUpdate = false;
        }

        /// <summary>A stairwell going down: a pit with stairs from the open side, railings on the rest,
        /// and at the bottom the way on. You walk down it; E at the bottom.</summary>
        static void StairsDown(DungeonLayout.Floor f, (Vector3 center, int minX, int minY, int maxX, int maxY) b, Transform props, Transform lights, Transform fr)
        {
            float depth = 5.1f;
            // The open side to come in from: N, W, E, S, the first whose cells are all open floor.
            int entry = -1;
            for (int s = 0; s < 4 && entry < 0; s++)
            {
                int[] order = { 0, 3, 2, 1 };
                int d = order[s];
                bool open = true;
                if (d < 2) { int yy = d == 0 ? b.minY - 1 : b.maxY + 1; for (int x = b.minX; x <= b.maxX; x++) open &= Open(f, x, yy) && f.At(x, yy) != 'D'; }
                else { int xx = d == 2 ? b.maxX + 1 : b.minX - 1; for (int y = b.minY; y <= b.maxY; y++) open &= Open(f, xx, y) && f.At(xx, y) != 'D'; }
                if (open) entry = d;
            }
            if (entry < 0) entry = 0;
            Vector3 top = SideEdge(f, b, entry);
            Vector3 downDir = -Dirs[entry];
            float yaw = Quaternion.LookRotation(downDir).eulerAngles.y;
            GameObject stairs = Kit("stairs_wide", props, top + Vector3.down * depth, yaw, Vector3.one, dStone);
            if (stairs != null)
                foreach (MeshFilter mf in stairs.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            // The pit: floor at the bottom, walls all round below the floor line.
            for (int y = b.minY; y <= b.maxY; y++)
                for (int x = b.minX; x <= b.maxX; x++)
                {
                    Vector3 cc = f.CellCenter(x, y) + Vector3.down * depth;
                    Kit("floor_tile_large", props, cc, 0f, Vector3.one, dFloor);
                    Solid(props, "Pit Floor", cc + Vector3.down * 0.2f, new Vector3(4f, 0.4f, 4f), 0f, true);
                    for (int d = 0; d < 4; d++)
                    {
                        if (f.At(x + Dx[d], y + Dy[d]) == 'D') continue;
                        Vector3 edge = cc + Dirs[d] * 2f;
                        GameObject w = Kit("wall", props, edge, Quaternion.LookRotation(-Dirs[d]).eulerAngles.y, new Vector3(1f, depth / 4f, 1f), dStone);
                        if (w != null) { var bc = w.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 2f, 0); bc.size = new Vector3(4f, 4f, 1f); }
                        // Railings on the open sides at the top, except where the stairs come in.
                        if (d != entry && Open(f, x + Dx[d], y + Dy[d]))
                        {
                            Vector3 railAt = f.CellCenter(x, y) + Dirs[d] * 1.9f;
                            Block("Rail", props, railAt + Vector3.up * 1.0f, new Vector3(4f, 0.1f, 0.1f), dIron, Quaternion.LookRotation(Dirs[d]).eulerAngles.y + 90f);
                            Block("Post", props, railAt + Vector3.up * 0.5f, new Vector3(0.12f, 1f, 0.12f), dIron);
                            Solid(props, "Rail Block", railAt + Vector3.up * 0.6f, new Vector3(4f, 1.2f, 0.3f), Quaternion.LookRotation(Dirs[d]).eulerAngles.y + 90f);
                        }
                    }
                }
            Vector3 bottom = b.center + downDir * 1.6f + Vector3.down * depth;
            // Bruce 12-16: companions stuck at the top. The kit's steps are too steep for the NavMesh, so a link
            // carries NPCs (followers) between the floor at the top and the pit floor at the bottom, both ways.
            StairLink(fr, "Stairwell Link " + f.index, top - downDir * 1.2f, bottom, 3f);
            PointLight(lights, bottom + Vector3.up * 2f, new Color(1f, 0.62f, 0.34f), 12f, 6f, true);
            var go = new GameObject("Stairs down_" + f.index);
            go.transform.SetParent(fr, false);
            go.transform.position = bottom;
            var st = go.AddComponent<DungeonStairs>();
            st.id = "down_" + f.index; st.to = DungeonLayout.Landing(f.index + 1); st.prompt = "Go on down"; st.range = 4.5f;
            // Coming back up from the next floor, you arrive at the top, beside the stairwell.
            Vector3 arrive = top + Dirs[entry] * 2.5f;
            Marker(fr, DungeonLayout.StairsDown(f.index), "the stairs down", arrive, Quaternion.LookRotation(Dirs[entry]).eulerAngles.y, 3f);
        }

        // ---- Spawns and markers ----

        static void DSpawner(Transform root, DungeonLayout.Floor f, char c, string name, string enemy, int minL, int maxL, int count, float radius,
            string camp = null, string nameOverride = null, float respawn = 600f)
        {
            Vector3 at = f.Center(c);
            if (at == f.origin) { Debug.LogWarning($"[WaterRoad] dungeon {f.id}: no '{c}' for {name}"); return; }
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at + Vector3.up * 0.2f;
            var s = go.AddComponent<NpcSpawner>();
            s.enemyId = enemy; s.minLevel = minL; s.maxLevel = maxL; s.count = count; s.radius = radius;
            s.linkedCamp = camp != null; s.campId = camp; s.nameOverride = nameOverride; s.respawnSeconds = respawn;
        }

        /// <summary>A spawner on a given cell (x across, y down the map).</summary>
        static void DSpawnAt(Transform root, DungeonLayout.Floor f, int cx, int cy, string name, string enemy, int minL, int maxL, int count, float radius,
            string camp = null, string nameOverride = null, float respawn = 600f)
        {
            char c = f.At(cx, cy);
            if (c == '#' || c == 'L' || c == 'X') { Debug.LogWarning($"[WaterRoad] dungeon {f.id}: {name} at ({cx},{cy}) is in rock"); return; }
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = f.CellCenter(cx, cy) + Vector3.up * 0.2f;
            var s = go.AddComponent<NpcSpawner>();
            s.enemyId = enemy; s.minLevel = minL; s.maxLevel = maxL; s.count = count; s.radius = radius;
            s.linkedCamp = camp != null; s.campId = camp; s.nameOverride = nameOverride; s.respawnSeconds = respawn;
        }

        /// <summary>A lone walker on a beat of cells, spawned at point <paramref name="start"/> of it.</summary>
        static void DPatrol(Transform root, DungeonLayout.Floor f, string name, string enemy, int minL, int maxL, int start,
            params (int x, int y)[] cells)
        {
            var beat = new Vector3[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                char c = f.At(cells[i].x, cells[i].y);
                if (c == '#' || c == 'L' || c == 'X') Debug.LogWarning($"[WaterRoad] dungeon {f.id}: {name} beat point {cells[i]} is in rock");
                beat[i] = f.CellCenter(cells[i].x, cells[i].y) + Vector3.up * 0.2f;
            }
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = beat[start];
            var s = go.AddComponent<NpcSpawner>();
            s.enemyId = enemy; s.minLevel = minL; s.maxLevel = maxL; s.count = 1; s.radius = 1f; s.respawnSeconds = 600f;
            s.patrol = beat;
        }

        /// <summary>Who lives where. Bruce 12-13: no crowd control in the game yet, so never more than
        /// about two on you at once. Every spot holds one or two, spots sit 16 m+ apart (more than the
        /// 12 m the dead notice you from), the landing rooms are empty, and the dungeon's dead and
        /// Reborn are not social enough to call the next room (ContentTables.Dungeon: social 2-3).</summary>
        static void Spawns(DungeonLayout.Floor f, Transform fr)
        {
            var root = new GameObject("Spawners").transform;
            root.SetParent(fr, false);
            switch (f.index)
            {
                case 0:   // the Cellars, 4-5 (Bruce 12-14; were 6-7)
                    DSpawnAt(root, f, 15, 3, "Cellar Dead", "bone_minion", 4, 4, 2, 2.5f, "d0_cellar");
                    DSpawnAt(root, f, 25, 3, "Cistern Shade", "pale_shade", 4, 5, 1, 2f);
                    DSpawnAt(root, f, 4, 11, "Ossuary Dead", "bone_minion", 4, 5, 2, 2.5f, "d0_ossuary");
                    // Two singles on cots in the bunk room's far corners, off the north-south way through it:
                    // as one pair by the door they followed a player into the cellar room next door (4 on you).
                    DSpawnAt(root, f, 10, 12, "Sleeper", "reborn_surgeon", 5, 5, 1, 1f);
                    DSpawnAt(root, f, 16, 12, "Sleeper by the Wall", "reborn_surgeon", 5, 5, 1, 1f);
                    Rare(root, "Sleeper by the Wall", 0.3f);
                    DSpawnAt(root, f, 22, 11, "Grate Shade", "pale_shade", 5, 5, 1, 1.5f);
                    DSpawnAt(root, f, 28, 10, "East Rat", "cellar_rat", 4, 4, 1, 1.5f);
                    DSpawnAt(root, f, 23, 16, "Stair Guard", "bone_guard", 5, 5, 1, 1.5f, "d0_stair");
                    DSpawnAt(root, f, 23, 16, "Stair Archer", "bone_archer", 5, 5, 1, 2.5f, "d0_stair");
                    DSpawnAt(root, f, 8, 18, "South Hall Dead", "bone_minion", 5, 5, 1, 1.5f);
                    DSpawnAt(root, f, 15, 17, "South Hall Rat", "cellar_rat", 4, 4, 1, 1.5f);
                    // Two guards walking the whole outer hall, the same way round and half a lap apart, so
                    // now and then one walks in on a fight (Bruce 12-14: "added zest").
                    DPatrol(root, f, "Hall Patrol", "bone_guard", 5, 5, 0,
                        (9, 7), (16, 7), (27, 7), (27, 12), (27, 16), (16, 17), (6, 17), (6, 13), (6, 8));
                    DPatrol(root, f, "Hall Patrol 2", "bone_guard", 5, 5, 4,
                        (9, 7), (16, 7), (27, 7), (27, 12), (27, 16), (16, 17), (6, 17), (6, 13), (6, 8));
                    break;
                case 1:   // the Stacks, 5-6 (were 7-8); the Librarian 6
                    DSpawnAt(root, f, 24, 3, "Readers", "bone_reader", 5, 6, 2, 2f, "d1_readers");
                    DSpawnAt(root, f, 12, 10, "Reader", "bone_reader", 5, 6, 1, 1.5f);
                    DSpawnAt(root, f, 25, 10, "Reader by the Wall", "bone_reader", 5, 6, 1, 1.5f);
                    DSpawner(root, f, 'B', "The Librarian", "librarian", 6, 6, 1, 1.5f, null, "the Librarian", 1200f);
                    DSpawnAt(root, f, 6, 12, "Hall Shade", "pale_shade", 6, 6, 1, 1.5f);
                    DSpawnAt(root, f, 3, 16, "Reading Room", "bone_guard", 5, 6, 1, 1.5f, "d1_reading");
                    DSpawnAt(root, f, 3, 16, "Reading Room Mage", "bone_mage", 6, 6, 1, 2.5f, "d1_reading");
                    DSpawnAt(root, f, 16, 16, "Study", "bone_guard", 6, 6, 1, 1.5f, "d1_study");
                    DSpawnAt(root, f, 16, 16, "Study Mage", "bone_mage", 6, 6, 1, 2.5f, "d1_study");
                    DSpawnAt(root, f, 20, 13, "Hall Guard", "bone_guard", 5, 6, 1, 1.5f);
                    DSpawnAt(root, f, 28, 13, "Hall Rat", "cellar_rat", 5, 5, 1, 1.5f);
                    DSpawner(root, f, '7', "Surgeons", "reborn_surgeon", 6, 6, 2, 2.5f, "d1_lab");
                    Rare(root, "Surgeons", 0.25f);
                    break;
                case 2:   // the Basement gate, 6 (was 8)
                    DSpawner(root, f, '1', "Basement Gate", "bone_guard", 6, 6, 1, 1.5f, "d2_gate");
                    DSpawner(root, f, '1', "Basement Gate Mage", "bone_mage", 6, 6, 1, 2.5f, "d2_gate");
                    break;
            }
        }

        static void Markers(DungeonLayout.Floor f, Transform fr)
        {
            switch (f.index)
            {
                case 0:
                    Marker(fr, "curio_dungeon_cellars", "the Cellars", f.Center('U'), 0f, 10f);
                    break;
                case 1:
                    Marker(fr, "curio_dungeon_stacks", "the Stacks", f.Center('B'), 0f, 16f);
                    Marker(fr, "curio_dungeon_lab", "the lab", f.Center('t'), 0f, 9f);
                    break;
                case 2:
                    Marker(fr, DungeonLayout.CatSpot, "the basement floor", f.Center('C'), 180f, 6f);
                    Marker(fr, "curio_dungeon_basement", "the Basement", f.Center('C'), 0f, 22f);
                    break;
            }
        }

        /// <summary>The town's sealed stair door in the hill: unsealed, it goes down.</summary>
        static void HillDoor(Terrain terrain, Transform root)
        {
            GameObject door = GameObject.Find("Reborn Stair Door");
            Vector3 at, fwd;
            if (door != null) { at = door.transform.position; fwd = door.transform.forward; }
            else
            {
                // No town yet: a stand-in door on the hill behind where the town will be.
                at = new Vector3(793f, 0f, 183f);
                at.y = terrain != null ? terrain.SampleHeight(at) : WorldLayout.GroundBase;
                fwd = Vector3.forward;
                Debug.LogWarning("[WaterRoad] no 'Reborn Stair Door' in the scene: the dungeon's hill door is a stand-in");
            }
            fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
            var go = new GameObject("Hill Stairs Down");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var st = go.AddComponent<DungeonStairs>();
            st.id = "hill"; st.to = DungeonLayout.Landing(0); st.prompt = "Go down into the dark"; st.range = 3.5f;
            Marker(root, DungeonLayout.HillLanding, "the stairs in the hill", at + fwd * 1.8f + Vector3.up * 0.2f, Quaternion.LookRotation(fwd).eulerAngles.y, 3f);
        }

        /// <summary>The Cellar Stone (Bruce 12-14): a rebirth stone in the Cellars' empty landing room, so a
        /// group can bind under the hill and wake near the fight. The usual stone, scaled down to stand
        /// under the 5 m ceiling, its glyphs cyan like the free stones; its safe ring is only the room.</summary>
        static void CellarStone(Transform root)
        {
            Vector3 p = DungeonLayout.CellarStone;
            var go = new GameObject("Monolith (Cellar Stone)");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 200f, 0));
            var mono = go.AddComponent<Monolith>();
            mono.id = DungeonLayout.CellarStoneId; mono.displayName = "the Cellar Stone"; mono.biome = "forest";
            mono.underground = true; mono.safeRadius = DungeonLayout.CellarStoneSafeRadius;

            Material basalt = Mat("Basalt", Basalt, 0.55f);
            Material glyph = Emissive("SignalCyan", SignalCyan, 2.2f);
            var art = MonolithArt();
            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            float top = 9f;
            if (art.body != null)
            {
                var body = MeshPart(model, "Body", art.body, basalt, glyph);
                body.AddComponent<MeshCollider>().sharedMesh = art.body;
                body.isStatic = true;
                var crown = MeshPart(model, "Crown", art.crown, basalt, glyph);
                crown.AddComponent<MonolithCrown>();
                top = Mathf.Max(art.body.bounds.max.y, art.crown.bounds.max.y + 0.2f);
            }
            else BlockMonolith(model, basalt, glyph);
            // Fit under the ceiling with a little air above the crown.
            float scale = Mathf.Min(1f, (DungeonLayout.WallHeight - 0.6f) / Mathf.Max(1f, top));
            model.localScale = Vector3.one * scale;

            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Ration Cylinder";
            cyl.transform.SetParent(go.transform, false);
            cyl.transform.localPosition = new Vector3(0, 0.3f, -1.4f);
            cyl.transform.localScale = new Vector3(0.35f, 0.3f, 0.35f);
            cyl.GetComponent<Renderer>().sharedMaterial = basalt;

            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, DungeonLayout.WallHeight - 1.2f, 0);
            l.type = LightType.Point; l.color = SignalCyan; l.range = 10f; l.intensity = 1.4f; l.shadows = LightShadows.None;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
