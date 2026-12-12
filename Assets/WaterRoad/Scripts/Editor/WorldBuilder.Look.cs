using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WaterRoad.EditorTools
{
    /// <summary>
    /// The look: one global post-processing Volume (ACES, contrast and saturation up, split toning
    /// with blue-violet shadows and gold highlights, bloom for the architect glow, a light vignette),
    /// the camera's post-processing and anti-aliasing switched on, and stronger SSAO for contact
    /// shadows. The sky and fog colours live in World/Atmosphere.cs, per biome.
    /// </summary>
    public static partial class WorldBuilder
    {
        const string LookProfilePath = "Assets/WaterRoad/Settings/Look.asset";

        static VolumeProfile LookProfile()
        {
            if (!AssetDatabase.IsValidFolder("Assets/WaterRoad/Settings")) AssetDatabase.CreateFolder("Assets/WaterRoad", "Settings");
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookProfilePath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, LookProfilePath);
            }
            T Get<T>() where T : VolumeComponent
            {
                if (!p.TryGet(out T c)) { c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); }
                c.active = true;
                return c;
            }
            var tone = Get<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var col = Get<ColorAdjustments>();
            col.postExposure.Override(0.35f);    // ACES darkens; give it back
            col.contrast.Override(20f);
            col.saturation.Override(20f);
            var split = Get<SplitToning>();
            split.shadows.Override(new Color(0.42f, 0.4f, 0.62f));     // blue-violet
            split.highlights.Override(new Color(0.9f, 0.74f, 0.45f));  // gold
            split.balance.Override(-12f);
            var bloom = Get<Bloom>();
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.96f, 0.9f));
            var vig = Get<Vignette>();
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(new Color(0.09f, 0.07f, 0.06f));
            var wb = Get<WhiteBalance>();
            wb.temperature.Override(8f);
            EditorUtility.SetDirty(p);
            return p;
        }

        static void BuildLook(Camera cam)
        {
            var go = new GameObject("Look Volume");
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10;
            v.sharedProfile = LookProfile();

            var data = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;

            // Contact shadows: SSAO on the PC renderer, stronger than the template's.
            var rd = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rd != null)
                foreach (var f in rd.rendererFeatures)
                {
                    if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                    var so = new SerializedObject(f);
                    var s = so.FindProperty("m_Settings");
                    s.FindPropertyRelative("Intensity").floatValue = 0.9f;
                    s.FindPropertyRelative("Radius").floatValue = 0.5f;
                    s.FindPropertyRelative("DirectLightingStrength").floatValue = 0.3f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    f.SetActive(true);
                    EditorUtility.SetDirty(rd);
                }
        }
    }
}
