using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Doğal kaynak türleri. Her türün haritada elle boyanmış bir saha katmanı vardır (ResourceMap).
    /// Sıra değişirse katman dosyaları da yeniden eşleşir; sona ekle. Ayrıntı: Docs/Kaynaklar.md
    /// </summary>
    public enum ResourceType : byte
    {
        Agac,
        Hayvan,
        Tarim,
        Meyve,
        Maden,
        Tas,
    }

    public static class ResourceTable
    {
        public const int Count = 6;

        static readonly string[] names = { "Ağaç", "Hayvan", "Tarım", "Meyve", "Maden", "Taş" };

        /// <summary>Katman dosyasının adı (Map/Kaynaklar/{ad}.png).</summary>
        static readonly string[] fileNames = { "Agac", "Hayvan", "Tarim", "Meyve", "Maden", "Tas" };

        /// <summary>Dev modu ve boyama aracında sahanın rengi.</summary>
        static readonly Color32[] overlayColors =
        {
            new Color32(0x2e, 0xa0, 0x43, 0xff), // Ağaç: yeşil
            new Color32(0xd9, 0x48, 0x2b, 0xff), // Hayvan: kızıl
            new Color32(0xf2, 0xc2, 0x1b, 0xff), // Tarım: buğday sarısı
            new Color32(0xc2, 0x3b, 0xb8, 0xff), // Meyve: mor
            new Color32(0x3a, 0x7b, 0xe0, 0xff), // Maden: mavi
            new Color32(0x9a, 0x9a, 0x9a, 0xff), // Taş: gri
        };

        public static string Name(ResourceType t) => names[(int)t];
        public static string FileName(ResourceType t) => fileNames[(int)t];
        public static Color32 OverlayColor(ResourceType t) => overlayColors[(int)t];
    }
}
