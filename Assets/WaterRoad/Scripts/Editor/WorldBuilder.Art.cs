using UnityEditor;
using UnityEngine;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The Blender art (Art/Blender/*.py, exported to Assets/WaterRoad/Art): palette materials, loading
    /// a piece by mesh name, and the pieces that are placed rather than scattered: the dock and its
    /// dugout, the phone cairn by the Waking Stone, and the fallen halo in the woods.
    /// Every caller keeps its blocked-out fallback for when an FBX is missing.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const string HutsFbx = "Assets/WaterRoad/Art/Huts.fbx", DockFbx = "Assets/WaterRoad/Art/Dock.fbx",
                            RocksFbx = "Assets/WaterRoad/Art/Rocks.fbx", CuriosFbx = "Assets/WaterRoad/Art/Curios.fbx",
                            MouthWallFbx = "Assets/WaterRoad/Art/MouthWall.fbx", WeaponsFbx = "Assets/WaterRoad/Art/Weapons.fbx";

        static Vector3 CairnSpot => WorldLayout.OnBank(WorldLayout.StartX + 13f, 23f);
        static Vector3 HaloSpot => WorldLayout.OnBank(392f, 112f);
        const float DockX = WorldLayout.FordHamletX - 12f;   // the Ford's dock, where Sela fishes

        /// <summary>Palette materials the art uses that nothing else made yet. Existing ones are left alone.</summary>
        static void EnsureArtPalette()
        {
            void Need(string name, Color c, float smooth, float emit = 0f)
            {
                if (AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/{name}.mat") != null) return;
                if (emit > 0) Emissive(name, c, emit); else Mat(name, c, smooth);
            }
            Need("Bark", Bark, 0.1f);
            Need("Driftwood", Color.Lerp(Bark, StoneGrey, 0.45f), 0.08f);
            Need("Thatch", Color.Lerp(DryGrass, Ochre, 0.35f), 0.05f);
            Need("Tent Hide", Color.Lerp(Ochre, Bark, 0.4f), 0.05f);
            Need("Rope", DryGrass, 0.05f);
            Need("Stone", StoneGrey, 0.15f);
            Need("Rock", StoneGrey, 0.2f);
            Need("Leaves", Moss, 0.1f);
            Need("Charcoal", Color.Lerp(Basalt, StoneGrey, 0.15f), 0.05f);
            Need("Basalt", Basalt, 0.55f);
            Need("SignalCyan", SignalCyan, 0.4f, 2.2f);
            Need("Plastic", FogWhite, 0.45f);
            Need("Phone", Slate, 0.7f);
            // The Reborn's iron (Art/Blender/reborn.py).
            Need("Reborn Iron", Hex(0x3E3B40), 0.45f);
            Need("Reborn Weld", Hex(0x7A746F), 0.4f);
            Need("Reborn Rust", Hex(0x6A3F2E), 0.1f);
            Need("Reborn Purple", Hex(0x4A2A5C), 0.05f);
            Need("Reborn Ember", Hex(0xE0402A), 0f, 3f);
            // The held weapons (Art/Blender/weapons.py): matte, worn metal and earthy wood/leather (12-16).
            Need("Weapon Steel", Hex(0x8E918D), 0.42f);
            Need("Weapon Edge", Hex(0xB4B6AE), 0.45f);
            Need("Weapon Fuller", Hex(0x737670), 0.4f);
            Need("Weapon Iron", Hex(0x4F4C48), 0.3f);
            Need("Weapon Bronze", Hex(0x7A5E3A), 0.35f);
            Need("Weapon Leather", Hex(0x5A3D29), 0.08f);
            Need("Weapon Cord", Hex(0xA88F58), 0.05f);
            Need("Weapon Wood", Hex(0x6E4E33), 0.1f);
            Need("Weapon Ash", Hex(0x8C7457), 0.1f);
            Need("Staff Stone", Hex(0x7FD6CF), 0.5f, 0.9f);
            // The Reborn estate (Art/Blender/estate.py, Bruce 12-23); patterns and glows: WorldBuilder.Reborn.cs EstateMaterials.
            Need("Estate Stone", Hex(0x6E6468), 0.12f);
            Need("Estate Trim", Hex(0x554C50), 0.15f);
            Need("Estate Roof", Hex(0x3A343C), 0.2f);
            Need("Estate Window", Hex(0xFF8A4A), 0.5f, 1.6f);
            Need("Estate Dark", Hex(0x0C0B10), 0.6f);
            Need("Estate Wood", Hex(0x4A3A30), 0.1f);
            Need("Estate Hedge", Hex(0x66804C), 0f);
            Need("Estate Yew", Hex(0x27331F), 0f);
            Need("Estate Grave", Hex(0x8D8A84), 0.1f);
            Need("Estate Pane", Hex(0x9FB8AE), 0.6f);
            Need("Estate Soil", Hex(0x3B2F28), 0f);
            Need("Estate Flower", Hex(0x8A3FB5), 0.3f, 0.35f);
            Need("Estate Stem", Hex(0x3C5A33), 0.05f);
            Need("Estate Apple", Hex(0xB3201C), 0.6f);
            Need("Estate Clock", Hex(0xFFB070), 0.5f, 1.8f);
            // The rooms inside the house (Art/Blender/house.py, 12-23); patterns and glows: WorldBuilder.House.cs HouseMaterials.
            Need("House Panel", Hex(0x4A3226), 0.35f);
            Need("House Wood", Hex(0x5E4230), 0.3f);
            Need("House Boards", Hex(0x5B4333), 0.32f);
            Need("House Paper", Hex(0x5C3A5A), 0.05f);
            Need("House Plaster", Hex(0x7D766C), 0.05f);
            Need("House Nursery", Hex(0x6C8286), 0.05f);
            Need("House Paint", Hex(0xA9A294), 0.25f);
            Need("House Ceiling", Hex(0x4E4844), 0.05f);
            Need("House Flags", Hex(0x6B6660), 0.3f);
            Need("House Stone", Hex(0x67626A), 0.15f);
            Need("House Cloth", Hex(0x53305E), 0.05f);
            Need("House Linen", Hex(0xC9BDA4), 0.05f);
            Need("House Gold", Hex(0xB58A3C), 0.65f);
            Need("House Black", Hex(0x15131A), 0.5f);
            Need("House Moon", Hex(0x8FA0E8), 0.5f, 0.9f);
            Need("House Flame", Hex(0xFFA850), 0.5f, 4f);
            Need("House Wax", Hex(0xE0D2B0), 0.3f);
            Need("House China", Hex(0xD8D2C6), 0.7f);
            Need("House Meat", Hex(0x8A4A24), 0.4f);
            Need("House Red", Hex(0x8E2420), 0.25f);
            Need("House Blue", Hex(0x2F4F7C), 0.25f);
            Need("House Green", Hex(0x3F5A34), 0.2f);
            Need("House Bone", Hex(0xCFC6AC), 0.2f);
            Need("House Vat", Hex(0xC2304A), 0.6f, 1.6f);
            // The temple ruins and the hoodoos (Art/Blender/ruins.py, Bruce 12-17).
            Need("Ruin Stone", Hex(0x8C8574), 0.12f);
            Need("Ruin Stone Dark", Hex(0x6B665B), 0.1f);
            Need("Ruin Stone Warm", Hex(0x978A70), 0.12f);
            Need("Ruin Lichen", Hex(0xA6A68A), 0.08f);
            Need("Ruin Block", Hex(0xA39983), 0.15f);
            Need("Ruin Moss", Hex(0x58733B), 0.05f);
            Need("Ruin Moss Dark", Hex(0x3D5A2D), 0.05f);
            Need("Ruin Paint", Hex(0x8E4A36), 0.1f);
            Need("Ruin Paint Teal", Hex(0x4C7A74), 0.1f);
            Need("Ruin Earth", Hex(0x866848), 0.05f);
            Need("Ruin Root", Hex(0x5A4431), 0.08f);
            Need("Ruin Vine", Hex(0x3F5B2B), 0.05f);
            Need("Badland Rust", Hex(0xA8603A), 0.05f);
            Need("Badland Ochre", Hex(0xB97A4C), 0.05f);
            Need("Badland Cream", Hex(0xCBA676), 0.05f);
            Need("Badland Deep", Hex(0x8F543A), 0.05f);
            Need("Badland Cap", Hex(0x6E5A4A), 0.08f);
            // Every palette material onto the stylized shader (opaque ones; glass and water stay as they are).
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { $"{Root}/Materials" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)) continue;
                WaterRoad.World.Look.Apply(m, m.name.StartsWith("Body") ? WaterRoad.World.Look.Kind.Person : LookKind(m.name));
                EditorUtility.SetDirty(m);
            }
            // Architect tech glows in HDR so the bloom catches it.
            var cyan = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/SignalCyan.mat");
            if (cyan != null) { cyan.EnableKeyword("_EMISSION"); cyan.SetColor("_EmissionColor", SignalCyan * 4f); EditorUtility.SetDirty(cyan); }
            // The Reborn's ember stays red when it blooms: little green or blue, or the tonemapper turns it peach.
            var ember = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Reborn Ember.mat");
            if (ember != null) { ember.EnableKeyword("_EMISSION"); ember.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.04f) * 2.4f); EditorUtility.SetDirty(ember); }
            // The staff's river stone: a faint inner light, not a lamp.
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Materials/Staff Stone.mat");
            if (stone != null) { stone.EnableKeyword("_EMISSION"); stone.SetColor("_EmissionColor", Hex(0x7FD6CF) * 0.9f); EditorUtility.SetDirty(stone); }
            AssetDatabase.SaveAssets();
            ArtImport.ReimportAll();
            BuildWeaponPrefabs();
        }

        /// <summary>The held weapon models (Art/Blender/weapons.py) as Resources/Weapons/{Sword,Mace,Staff}
        /// prefabs: each stands along +Y with the middle of its grip at the origin, the way GearVisual and
        /// the skeletons hold a weapon. Missing FBX: nothing is made and the blocked-out sticks stay.</summary>
        [MenuItem("Water Road/Build Weapon Models")]
        public static void BuildWeaponPrefabs()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponsFbx) == null) { Debug.LogWarning("[WaterRoad] no " + WeaponsFbx + ": run Art/Blender/weapons.py"); return; }
            string dir = $"{Root}/Resources/Weapons";
            System.IO.Directory.CreateDirectory(dir);
            foreach (string kind in WaterRoad.WeaponModels.Kinds)
            {
                var go = ArtPiece(WeaponsFbx, "Weapon_" + kind, null, kind);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{kind}.prefab");
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[WaterRoad] weapon models built: " + ArtImport.Describe(WeaponsFbx));
        }

        /// <summary>A copy of one mesh object out of an art FBX, materials and all; null if it is not there.</summary>
        static GameObject ArtPiece(string fbx, string mesh, Transform parent, string name = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Transform src = model != null ? model.transform.Find(mesh) : null;
            // An FBX holding a single object comes in as that object at the root.
            if (src == null && model != null && model.transform.childCount == 0 && model.GetComponent<MeshFilter>() != null) src = model.transform;
            if (src == null) { Debug.LogWarning($"[WaterRoad] no art {mesh} in {fbx}"); return null; }
            var go = Object.Instantiate(src.gameObject, parent, false);
            go.name = name ?? mesh;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        static Mesh ArtMesh(string fbx, string mesh)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx))
                if (o is Mesh m && m.name == mesh) return m;
            return null;
        }

        /// <summary>A prefab asset made from one art mesh (for the scatter), with a mesh collider.</summary>
        static GameObject ArtPrefab(string fbx, string mesh, string name)
        {
            var go = ArtPiece(fbx, mesh, null, name);
            if (go == null) return null;
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            go.isStatic = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials) if (m != null && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Dir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static readonly string[] HutArt = { "Hut_Round", "Hut_Long", "Hut_Workshop" };

        static void ArtExclusions()
        {
            exclusions.Add((new Vector2(CairnSpot.x, CairnSpot.z), 5f));
            exclusions.Add((new Vector2(HaloSpot.x, HaloSpot.z), 15f));
            Vector3 d = WorldLayout.OnBank(DockX, 18f);
            exclusions.Add((new Vector2(d.x, d.z), 9f));
        }

        /// <summary>The great wall across the river's mouth at the west end, the water boiling at its foot.</summary>
        static void BuildMouthWall(Terrain terrain)
        {
            float x = WorldLayout.MouthWallX;
            var root = new GameObject("River Mouth").transform;
            root.position = new Vector3(x, WorldLayout.WaterLevel, WorldLayout.SizeZ / 2f);
            GameObject wall = ArtPiece(MouthWallFbx, "MouthWall", root);
            if (wall == null)
            {
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "MouthWall";
                Object.DestroyImmediate(wall.GetComponent<Collider>());
                wall.transform.SetParent(root, false);
                wall.transform.localPosition = new Vector3(0, 40f, 0);
                wall.transform.localScale = new Vector3(12f, 110f, 660f);
                wall.GetComponent<Renderer>().sharedMaterial = Mat("Basalt", Basalt, 0.55f);
            }
            wall.isStatic = true;
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 40f, 0);
            box.size = new Vector3(14f, 120f, 660f);

            // Where the wall stands in water: the foam runs along that stretch of its foot.
            float zMin = float.MaxValue, zMax = float.MinValue;
            for (float z = 60f; z < WorldLayout.SizeZ - 60f; z += 2f)
                if (terrain.SampleHeight(new Vector3(x + 9f, 0, z)) < WorldLayout.WaterLevel - 0.2f) { zMin = Mathf.Min(zMin, z); zMax = Mathf.Max(zMax, z); }
            if (zMin < zMax)
            {
                var foam = new GameObject("Foam").AddComponent<WaterRoad.World.MouthFoam>();
                foam.transform.SetParent(root, false);
                foam.transform.position = new Vector3(x + 7f, WorldLayout.WaterLevel, 0f);
                foam.zMin = zMin; foam.zMax = zMax; foam.waterY = WorldLayout.WaterLevel + 0.05f;
                Debug.Log($"[WaterRoad] river mouth: water along the wall from z {zMin:0} to {zMax:0}");
            }
        }

        static void BuildArtPieces(Terrain terrain)
        {
            var root = new GameObject("Art Pieces").transform;
            BuildMouthWall(terrain);

            // ---- The dock below the Ford, and a dugout tied at its end ----
            // Find where the bank comes down to a metre above the water; the dock starts there and runs out.
            float land = 30f;
            for (float off = 34f; off > 6f; off -= 0.5f)
            {
                Vector3 q = WorldLayout.OnBank(DockX, off);
                if (terrain.SampleHeight(q) <= WorldLayout.WaterLevel + 1.0f) { land = off + 0.5f; break; }
            }
            Vector3 start = WorldLayout.OnBank(DockX, land);
            start.y = WorldLayout.WaterLevel + 1.0f;
            Vector3 riverward = (WorldLayout.OnBank(DockX, 0f) - WorldLayout.OnBank(DockX, land)).normalized;
            var dock = ArtPiece(DockFbx, "Dock", root);
            if (dock != null)
            {
                // The dock model runs out along its local +Z (Blender -Y comes in as Unity +Z): point that at the river.
                dock.transform.SetPositionAndRotation(start, Quaternion.LookRotation(riverward, Vector3.up));
                dock.AddComponent<MeshCollider>().sharedMesh = dock.GetComponent<MeshFilter>().sharedMesh;
                dock.isStatic = true;
                var canoe = ArtPiece(DockFbx, "Canoe", root);
                if (canoe != null)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, riverward).normalized;
                    Vector3 cp = start + riverward * 11.5f + side * 2.6f;
                    cp.y = WorldLayout.WaterLevel - 0.18f;
                    canoe.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(riverward, Vector3.up) * Quaternion.Euler(0, 6f, 0));
                }
                AddWorldMarker(dock, "village_dock", "the dock", 6f);
            }

            // ---- The phone cairn: moderns' offering by the Waking Stone ----
            Vector3 c = CairnSpot; c.y = terrain.SampleHeight(c);
            var cairn = ArtPiece(CuriosFbx, "Phone_Cairn", root);
            if (cairn != null)
            {
                Vector3 toRiver = (WorldLayout.OnBank(CairnSpot.x, 0f) - c); toRiver.y = 0;
                cairn.transform.SetPositionAndRotation(c - Vector3.up * 0.05f, Quaternion.LookRotation(toRiver.normalized, Vector3.up));   // the chair looks at the river
                var col = cairn.AddComponent<CapsuleCollider>();
                col.radius = 0.75f; col.height = 2.4f; col.center = new Vector3(0, 1.1f, 0);
                AddWorldMarker(cairn, "curio_cairn", "the phone cairn", 6f);
            }

            // ---- The fallen halo: a piece of something enormous, half sunk in the forest floor ----
            Vector3 h = HaloSpot; h.y = terrain.SampleHeight(h);
            var halo = ArtPiece(CuriosFbx, "Fallen_Halo", root);
            if (halo != null)
            {
                halo.transform.SetPositionAndRotation(h - Vector3.up * 0.35f, Quaternion.Euler(0, 63f, 0));
                halo.AddComponent<MeshCollider>().sharedMesh = halo.GetComponent<MeshFilter>().sharedMesh;
                halo.isStatic = true;
                AddWorldMarker(halo, "curio_halo", "the fallen halo", 12f);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(halo.transform, false);
                glow.transform.localPosition = new Vector3(0, 1.6f, 0);
                glow.type = LightType.Point;
                glow.color = SignalCyan;
                glow.range = 7f;
                glow.intensity = 0.8f;
            }
        }

    }
}
