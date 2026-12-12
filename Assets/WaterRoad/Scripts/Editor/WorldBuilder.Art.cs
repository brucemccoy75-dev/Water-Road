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
                            RocksFbx = "Assets/WaterRoad/Art/Rocks.fbx", CuriosFbx = "Assets/WaterRoad/Art/Curios.fbx";

        static Vector3 CairnSpot => WorldLayout.OnBank(WorldLayout.StartX + 13f, 23f);
        static Vector3 HaloSpot => WorldLayout.OnBank(392f, 112f);
        const float DockX = WorldLayout.VillageX + 16f;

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
            AssetDatabase.SaveAssets();
            ArtImport.ReimportAll();
        }

        /// <summary>A copy of one mesh object out of an art FBX, materials and all; null if it is not there.</summary>
        static GameObject ArtPiece(string fbx, string mesh, Transform parent, string name = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Transform src = model != null ? model.transform.Find(mesh) : null;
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

        static void BuildArtPieces(Terrain terrain)
        {
            var root = new GameObject("Art Pieces").transform;

            // ---- The dock below the village, and a dugout tied at its end ----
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
