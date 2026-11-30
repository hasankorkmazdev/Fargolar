using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fargolar.EditorTools
{
    /// <summary>
    /// Imports the images under UI/Images (written by Tools/ArayuzResimleri/arayuz_resmi.py) as UI sprites
    /// and sets their 9-slice borders; these borders are used when USS does not set -unity-slice-*.
    /// No manual setup needed: Unity runs this automatically whenever an image is added or changed.
    /// </summary>
    class UiImageImporter : AssetPostprocessor
    {
        const string Folder = "Assets/_Fargolar/UI/Images/";

        /// <summary>
        /// 9-slice borders as a fraction of the image width/height (left, bottom, right, top).
        /// Borders do not stretch; the part between them does. An image not in the list (the seal) never stretches.
        /// </summary>
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            ["modal_paper"] = new Vector4(0.12f, 0.12f, 0.12f, 0.12f), // torn edges and stains
            ["modal_roll"] = new Vector4(0.2f, 0f, 0.2f, 0f),           // knobs, rod and ring at the ends
            ["modal_button"] = new Vector4(0.15f, 0.3f, 0.15f, 0.3f),      // iron frame
        };

        /// <summary>Increase this number when the rules change; Unity then reimports the images.</summary>
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false; // UI is drawn at close to its native size on screen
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
