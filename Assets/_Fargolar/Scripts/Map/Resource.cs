using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Natural resource types. Each type has a hand-painted field layer on the map (ResourceMap).
    /// Changing the order re-maps the layer files too; add new types at the end. Details: Docs/Kaynaklar.md
    /// </summary>
    public enum ResourceType : byte
    {
        Wood,
        Wildlife,
        Farmland,
        Fruit,
        Ore,
        Stone,
    }

    public static class ResourceTable
    {
        public const int Count = 6;

        static readonly string[] names = { "Ağaç", "Hayvan", "Tarım", "Meyve", "Maden", "Taş" };

        /// <summary>Name of the layer file (Map/ResourceFields/{name}.png).</summary>
        static readonly string[] fileNames = { "Wood", "Wildlife", "Farmland", "Fruit", "Ore", "Stone" };

        /// <summary>Color of the field in dev mode and in the painting tool.</summary>
        static readonly Color32[] overlayColors =
        {
            new Color32(0x2e, 0xa0, 0x43, 0xff), // Wood: green
            new Color32(0xd9, 0x48, 0x2b, 0xff), // Wildlife: russet
            new Color32(0xf2, 0xc2, 0x1b, 0xff), // Farmland: wheat yellow
            new Color32(0xc2, 0x3b, 0xb8, 0xff), // Fruit: purple
            new Color32(0x3a, 0x7b, 0xe0, 0xff), // Ore: blue
            new Color32(0x9a, 0x9a, 0x9a, 0xff), // Stone: grey
        };

        public static string Name(ResourceType t) => names[(int)t];
        public static string FileName(ResourceType t) => fileNames[(int)t];
        public static Color32 OverlayColor(ResourceType t) => overlayColors[(int)t];
    }
}
