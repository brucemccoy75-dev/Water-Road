using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Reborn house's inside, the dungeon (the rooms themselves: WorldBuilder.House.cs): the skeleton bodies
    /// NpcVisual loads (Resources/Dungeon, generated, not committed), the front door, the rebirth stone in the
    /// cloakroom, and the small helpers for boxes, lights, markers and talkers.
    /// Hook: BuildDungeon(terrain) from Build(), after the set pieces and before the NavMesh bake.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string KayKitSkeletons = "Assets/WaterRoad/Art/KayKit/Skeletons/";
        const string DungeonResources = Root + "/Resources/Dungeon";
        
        static Material dBone, dGlowRed;


        static void BuildDungeon(Terrain terrain)
        {
            DungeonMaterials();
            BuildDungeonBodies();
            var root = new GameObject("Reborn Dungeon").transform;
            root.gameObject.AddComponent<DungeonMood>();
            BuildHouse(root);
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
            dBone = Textured("DungeonBone", new Color(0.82f, 0.8f, 0.72f), 0.15f, KayKitSkeletons + "skeleton_texture.png");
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
        }

        static void Talker(Transform parent, string id, Vector3 at, float yaw)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            go.transform.position = at + Vector3.up * 0.1f;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var t = go.AddComponent<Talker>();
            t.id = id;
            t.displayName = "The iron door";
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

        /// <summary>The front door of the Reborn house: into the entrance hall.</summary>
        static void HillDoor(Terrain terrain, Transform root)
        {
            GameObject door = GameObject.Find("Reborn House Door");
            Vector3 at, fwd;
            if (door != null) { at = door.transform.position; fwd = door.transform.forward; }
            else
            {
                // No town yet: a stand-in door on the hill behind where the town will be.
                at = new Vector3(738f, 0f, 250f);
                at.y = terrain != null ? terrain.SampleHeight(at) : WorldLayout.GroundBase;
                fwd = Vector3.forward;
                Debug.LogWarning("[WaterRoad] no 'Reborn House Door' in the scene: the dungeon's front door is a stand-in");
            }
            fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
            var go = new GameObject("Front Door");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var st = go.AddComponent<DungeonStairs>();
            st.id = "hill"; st.to = DungeonLayout.Landing(0); st.prompt = "Open the door"; st.range = 3.5f;
            Marker(root, DungeonLayout.HillLanding, "the door of the Reborn house", at + fwd * 3f + Vector3.up * 0.2f, Quaternion.LookRotation(fwd).eulerAngles.y, 3f);
        }

        /// <summary>The rebirth stone in the cloakroom off the entrance hall (Bruce 12-14: a group can bind inside and
        /// wake near the fight). The usual stone, scaled down to stand under the ceiling, its glyphs cyan like the free
        /// stones; its safe ring is only the cloakroom.</summary>
        static void CellarStone(Transform root)
        {
            Vector3 p = DungeonLayout.CellarStone;
            float ceiling = HouseLayout.Find("cloak").height;
            var go = new GameObject("Monolith (Cloakroom Stone)");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, 200f, 0));
            var mono = go.AddComponent<Monolith>();
            mono.id = DungeonLayout.CellarStoneId; mono.displayName = "the Cloakroom Stone"; mono.biome = "forest";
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
            float scale = Mathf.Min(1f, (ceiling - 0.6f) / Mathf.Max(1f, top));
            model.localScale = Vector3.one * scale;

            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "Ration Cylinder";
            cyl.transform.SetParent(go.transform, false);
            cyl.transform.localPosition = new Vector3(0, 0.3f, -1.4f);
            cyl.transform.localScale = new Vector3(0.35f, 0.3f, 0.35f);
            cyl.GetComponent<Renderer>().sharedMaterial = basalt;

            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, ceiling - 1.2f, 0);
            l.type = LightType.Point; l.color = SignalCyan; l.range = 10f; l.intensity = 1.4f; l.shadows = LightShadows.None;
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
