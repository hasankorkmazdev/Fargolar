using UnityEngine;

namespace Fargolar
{
    /// <summary>İklim bölgeleri. Ayrıntı: Docs/Harita.md</summary>
    public enum Biome : byte
    {
        Deniz,
        Ova,
        Ayaz,
        Daglik,
        Ormanlik,
        Col,
        Nehir,
        /// <summary>Dağ geçidi: dağlık bölgede yalnız buradan geçilir.</summary>
        Gecit,
        /// <summary>Nehir yalnız köprüden geçilir. Haritada köprü resmi durur.</summary>
        Kopru,
    }

    /// <summary>
    /// İklim bölgelerinin sabit değerleri. Maske renkleri harita üreticisiyle (BIOME_RENK) aynıdır;
    /// maske PNG'si boyanırken bu renkler kullanılmalı (en yakın renk seçilir).
    /// Dağlık ve Nehir geçilmez; dağlar Geçit'ten, nehirler Köprü'den geçilir.
    /// </summary>
    public static class BiomeTable
    {
        public const int Count = 9;

        static readonly string[] names = { "Deniz", "Ova", "Ayaz", "Dağlık", "Ormanlık", "Çöl", "Nehir", "Geçit", "Köprü" };

        static readonly Color32[] mapColors =
        {
            new Color32(0xbc, 0xd7, 0xe3, 0xff), // Deniz
            new Color32(0xdf, 0xe6, 0xb0, 0xff), // Ova
            new Color32(0xee, 0xf3, 0xf7, 0xff), // Ayaz
            new Color32(0xc2, 0xad, 0x92, 0xff), // Dağlık
            new Color32(0x9c, 0xc2, 0x86, 0xff), // Ormanlık
            new Color32(0xed, 0xd5, 0x96, 0xff), // Çöl
            new Color32(0x5f, 0x9c, 0xc0, 0xff), // Nehir
            new Color32(0xa0, 0x52, 0x2d, 0xff), // Geçit
            new Color32(0xf4, 0xa2, 0x61, 0xff), // Köprü
        };

        // Hareket hızı çarpanı (Ova = 1). 0 = geçilemez. Geçici değerler.
        static readonly float[] speed = { 0f, 1f, 0.55f, 0f, 0.6f, 0.5f, 0f, 0.35f, 1f };

        // Bir avcının bir günde domuz vurma olasılığı. Geçici değerler.
        static readonly float[] boarChancePerDay = { 0f, 0.15f, 0.2f, 0.2f, 0.35f, 0.05f, 0.15f, 0.2f, 0.15f };

        // Bir avcının bir günde topladığı meyve sepeti. Geçici değerler.
        static readonly float[] fruitPerDay = { 0f, 1f, 0f, 0.5f, 2f, 0f, 0.5f, 0.5f, 0.5f };

        public static string Name(Biome b) => names[(int)b];
        public static Color32 MapColor(Biome b) => mapColors[(int)b];
        public static float Speed(Biome b) => speed[(int)b];
        public static bool Passable(Biome b) => speed[(int)b] > 0f;
        public static float BoarChancePerDay(Biome b) => boarChancePerDay[(int)b];
        public static float FruitPerDay(Biome b) => fruitPerDay[(int)b];

        /// <summary>Bir maske rengini en yakın iklim bölgesine çevirir.</summary>
        public static Biome Classify(Color32 c)
        {
            int best = 0;
            int bestDist = int.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                var m = mapColors[i];
                int dr = c.r - m.r, dg = c.g - m.g, db = c.b - m.b;
                int d = dr * dr + dg * dg + db * db;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return (Biome)best;
        }
    }
}
