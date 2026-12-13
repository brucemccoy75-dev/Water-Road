using UnityEditor;

namespace WaterRoad.EditorTools
{
    /// <summary>Painted icons and faces: clamped, trilinear, high-quality compression, no larger than they are.</summary>
    sealed class IconImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Icons/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = true;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.mipmapEnabled = true;
            t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            t.filterMode = UnityEngine.FilterMode.Trilinear;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.maxTextureSize = 512;
        }
    }
}
