using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// UI/Resimler altındaki resimleri (Tools/ArayuzResimleri/arayuz_resmi.py yazar) arayüz sprite'ı olarak
    /// içe aktarır ve 9-slice kenar paylarını koyar; USS'te -unity-slice-* yazılmazsa bu paylar kullanılır.
    /// Elle ayar gerekmez: resim her eklendiğinde ya da değiştiğinde Unity bunu kendiliğinden çalıştırır.
    /// </summary>
    class ArayuzResmiAyari : AssetPostprocessor
    {
        const string Folder = "Assets/_Fargolar/UI/Resimler/";

        /// <summary>
        /// 9-slice kenar payları, resmin genişliğine/yüksekliğine oranla (sol, alt, sağ, üst).
        /// Paylar esnemez; aradaki kısım esner. Listede olmayan resim (mühür) hiç esnemez.
        /// </summary>
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            ["parsomen_kagit"] = new Vector4(0.12f, 0.12f, 0.12f, 0.12f), // yırtık kenarlar ve lekeler
            ["parsomen_rulo"] = new Vector4(0.2f, 0f, 0.2f, 0f),           // uçlardaki tokmak, çubuk ve halka
            ["buton_ahsap"] = new Vector4(0.15f, 0.3f, 0.15f, 0.3f),      // demir çerçeve
        };

        /// <summary>Kurallar değişince sayıyı artır; Unity resimleri yeniden içe aktarır.</summary>
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false; // arayüz ekrana yakın boyda çizilir
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (!Borders.TryGetValue(name, out var b)) return;
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            ti.spriteBorder = new Vector4(Mathf.Round(b.x * w), Mathf.Round(b.y * h), Mathf.Round(b.z * w), Mathf.Round(b.w * h));
        }
    }
}
