using UnityEngine;

namespace Fargolar
{
    /// <summary>Climate zones (biomes). Details: Docs/Harita.md</summary>
    public enum Biome : byte
    {
        Sea,
        Plains,
        Tundra,
        Mountains,
        Forest,
        Desert,
        River,
        /// <summary>Mountain pass: the only way through mountainous terrain.</summary>
        Pass,
        /// <summary>A river can only be crossed at a bridge. A bridge image sits on the map.</summary>
        Bridge,
    }

    /// <summary>
    /// Fixed values per biome. Mask colors match the map generator (BIOME_RENK);
    /// use these colors when painting the mask PNG (the nearest color is picked).
    /// Mountains and River are impassable; mountains are crossed at a Pass, rivers at a Bridge.
    /// </summary>
    public static class BiomeTable
    {
        public const int Count = 9;

        static readonly string[] names = { "Deniz", "Ova", "Ayaz", "Dağlık", "Ormanlık", "Çöl", "Nehir", "Geçit", "Köprü" };

        static readonly Color32[] mapColors =
        {
            new Color32(0xbc, 0xd7, 0xe3, 0xff), // Sea
            new Color32(0xdf, 0xe6, 0xb0, 0xff), // Plains
            new Color32(0xee, 0xf3, 0xf7, 0xff), // Tundra
            new Color32(0xc2, 0xad, 0x92, 0xff), // Mountains
            new Color32(0x9c, 0xc2, 0x86, 0xff), // Forest
            new Color32(0xed, 0xd5, 0x96, 0xff), // Desert
            new Color32(0x5f, 0x9c, 0xc0, 0xff), // River
            new Color32(0xa0, 0x52, 0x2d, 0xff), // Pass
            new Color32(0xf4, 0xa2, 0x61, 0xff), // Bridge
        };

        // Movement speed multiplier (Plains = 1). 0 = impassable. Placeholder values.
        static readonly float[] speed = { 0f, 1f, 0.55f, 0f, 0.6f, 0.5f, 0f, 0.35f, 1f };

        // Chance that one hunter bags a boar in one day. Placeholder values.
        static readonly float[] boarChancePerDay = { 0f, 0.15f, 0.2f, 0.2f, 0.35f, 0.05f, 0.15f, 0.2f, 0.15f };

        // Baskets of fruit one hunter gathers in one day. Placeholder values.
        static readonly float[] fruitPerDay = { 0f, 1f, 0f, 0.5f, 2f, 0f, 0.5f, 0.5f, 0.5f };

        public static string Name(Biome b) => names[(int)b];
        public static Color32 MapColor(Biome b) => mapColors[(int)b];
        public static float Speed(Biome b) => speed[(int)b];
        public static bool Passable(Biome b) => speed[(int)b] > 0f;
        public static float BoarChancePerDay(Biome b) => boarChancePerDay[(int)b];
        public static float FruitPerDay(Biome b) => fruitPerDay[(int)b];

        /// <summary>Maps a mask color to the nearest biome.</summary>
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
