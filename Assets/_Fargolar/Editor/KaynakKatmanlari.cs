using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Kaynak sahası katmanlarının dosyaları: Map/Kaynaklar/{Tür}.png. Gri tonlu PNG, 0 = yok, 255 = tam.
    /// Boyutu iklim maskesinin yarısıdır (bir piksel ~0.08 dünya birimi). Boyama aracı ve Kurulum kullanır.
    /// </summary>
    public static class KaynakKatmanlari
    {
        public const string Dir = "Assets/_Fargolar/Map/Kaynaklar";
        const string MaskPath = "Assets/_Fargolar/Map/IklimMaskesi.png";

        public static string PathOf(ResourceType type) => $"{Dir}/{ResourceTable.FileName(type)}.png";

        /// <summary>Yeni katmanın boyutu: iklim maskesinin yarısı.</summary>
        public static Vector2Int NewLayerSize()
        {
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
            return mask ? new Vector2Int(mask.width / 2, mask.height / 2) : new Vector2Int(1024, 576);
        }

        /// <summary>Eksik katman dosyalarını boş (siyah) oluşturur.</summary>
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

        /// <summary>Dosyayı doğrudan okur (içe aktarma ayarlarından bağımsız). values[y * width + x], y aşağıdan yukarı.</summary>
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
    /// Map/Kaynaklar klasörüne giren her doku veri olarak içe aktarılır: okunabilir, sıkıştırmasız, mip yok.
    /// Böylece dosya elle eklense ya da başka programda düzenlense de ayar unutulmaz.
    /// </summary>
    class KaynakKatmaniIceAktarma : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(KaynakKatmanlari.Dir + "/")) return;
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
