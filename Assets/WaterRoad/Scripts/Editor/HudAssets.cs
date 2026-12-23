using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using WaterRoad.World;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// What the UI Toolkit HUD needs on disk: the panel settings (scale with screen, 1920 x 1080
    /// reference) with the default runtime theme, and a top-down picture of the valley for the
    /// minimap, rendered when the world is built.
    /// </summary>
    public static class HudAssets
    {
        const string PanelPath = "Assets/WaterRoad/Resources/UI/HudPanel.asset";
        const string ThemePath = "Assets/WaterRoad/Resources/UI/WaterRoadTheme.tss";
        public const string MapPath = "Assets/WaterRoad/World/Map.png";

        [MenuItem("Water Road/Build HUD Assets")]
        public static PanelSettings Panel()
        {
            var p = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(p, PanelPath);
            }
            p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            p.referenceResolution = new Vector2Int(1920, 1080);
            p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            p.match = 0.5f;
            p.sortingOrder = 0;
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        /// <summary>Render the built valley from above (no fog) into the minimap picture.</summary>
        public static Texture2D RenderMap()
        {
            const int w = 2048, h = 820;
            var camGo = new GameObject("Map Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = WorldLayout.SizeZ / 2f;
            cam.aspect = WorldLayout.SizeX / WorldLayout.SizeZ;
            cam.nearClipPlane = 1f; cam.farClipPlane = 1000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.24f, 0.22f);
            camGo.transform.SetPositionAndRotation(new Vector3(WorldLayout.SizeX / 2f, 500f, WorldLayout.SizeZ / 2f), Quaternion.Euler(90, 0, 0));
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            // Compile shaders before drawing: after a shader was reimported in the same build, async
            // compilation drew the trees as placeholders and the map came out with red canopies.
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            cam.Render();
            // That alone was not enough (a 12-13 evening map still had red canopies, which Bruce saw as
            // hundreds of red pips near the Waking Stone): let any compile still running finish, then draw again.
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (ShaderUtil.anythingCompiling && waited.Elapsed.TotalSeconds < 120) System.Threading.Thread.Sleep(100);
            cam.Render();
            ShaderUtil.allowAsyncCompilation = asyncShaders;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            // A painted look: lift and warm it a little so it reads like a map, not a photo.
            var px = tex.GetPixels();
            Terrain terrain = Terrain.activeTerrain;
            Color water = new Color(0.24f, 0.45f, 0.47f), deep = new Color(0.14f, 0.3f, 0.34f);
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (terrain != null)
                {
                    // Paint water from the terrain, not from the camera (the river shader needs a depth texture).
                    float wx = (i % w + 0.5f) / w * WorldLayout.SizeX, wz = (i / w + 0.5f) / h * WorldLayout.SizeZ;
                    float under = WorldLayout.WaterLevel - terrain.SampleHeight(new Vector3(wx, 0, wz));
                    if (under > 0.05f) { px[i] = Color.Lerp(water, deep, Mathf.Clamp01(under / 6f)); continue; }
                }
                // The maze is not on anybody's map: a plain dark hedge-green from above.
                float mx = (i % w + 0.5f) / w * WorldLayout.SizeX, mz = (i / w + 0.5f) / h * WorldLayout.SizeZ;
                if (EstateLayout.InMaze(mx, mz, 0.6f)) c = new Color(0.17f, 0.23f, 0.13f) * (0.94f + 0.12f * Mathf.PerlinNoise(mx * 0.3f, mz * 0.3f));
                float l = c.grayscale;
                c = Color.Lerp(new Color(l, l, l), c, 1.15f);
                px[i] = Color.Lerp(c, new Color(0.95f, 0.88f, 0.72f), 0.12f);
            }
            tex.SetPixels(px);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderSettings.fog = fog;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            System.IO.File.WriteAllBytes(MapPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(MapPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(MapPath);
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048;
            imp.isReadable = true;   // the minimap paints walked trails onto a copy (World/TrailMap.cs)
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
        }
    }
}
