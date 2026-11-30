using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Files of the resource field layers: Map/ResourceFields/{Type}.png. Grayscale PNG, 0 = none, 255 = full.
    /// Half the size of the climate mask (one pixel ~0.08 world units). Used by the painting tool and ProjectSetup.
    /// </summary>
    public static class ResourceLayers
    {
        public const string Dir = "Assets/_Fargolar/Map/ResourceFields";
        const string MaskPath = "Assets/_Fargolar/Map/ClimateMask.png";

        public static string PathOf(ResourceType type) => $"{Dir}/{ResourceTable.FileName(type)}.png";

        /// <summary>Size of a new layer: half the climate mask.</summary>
        public static Vector2Int NewLayerSize()
        {
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
            return mask ? new Vector2Int(mask.width / 2, mask.height / 2) : new Vector2Int(1024, 576);
        }

        /// <summary>Creates missing layer files as empty (black).</summary>
        public static void EnsureFiles()
        {
            Directory.CreateDirectory(Dir);
            var size = NewLayerSize();
            bool created = false;
            for (int i = 0; i < ResourceTable.Count; i++)
            {
                string path = PathOf((ResourceType)i);
                if (File.Exists(path)) continue;
                Write(path, new byte[size.x * size.y], size.x, size.y);
                created = true;
            }
            if (created) AssetDatabase.Refresh();
        }

        /// <summary>Reads the file directly (independent of import settings). values[y * width + x], y from bottom to top.</summary>
        public static bool Read(string path, out byte[] values, out int width, out int height)
        {
            values = null;
            width = height = 0;
            if (!File.Exists(path)) return false;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return false;
                width = tex.width;
                height = tex.height;
                var pixels = tex.GetPixels32();
                values = new byte[pixels.Length];
                for (int i = 0; i < pixels.Length; i++) values[i] = pixels[i].r;
                return true;
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        public static void Write(string path, byte[] values, int width, int height)
        {
            var pixels = new Color32[values.Length];
            for (int i = 0; i < values.Length; i++) pixels[i] = new Color32(values[i], values[i], values[i], 255);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                tex.SetPixels32(pixels);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        public static Texture2D[] LoadAssets()
        {
            var layers = new Texture2D[ResourceTable.Count];
            for (int i = 0; i < layers.Length; i++)
                layers[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf((ResourceType)i));
            return layers;
        }
    }

    /// <summary>
    /// Every texture in the Map/ResourceFields folder is imported as data: readable, uncompressed, no mips.
    /// This way the settings are not forgotten even if a file is added by hand or edited in another program.
    /// </summary>
    class ResourceLayerImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ResourceLayers.Dir + "/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
        }
    }
}
