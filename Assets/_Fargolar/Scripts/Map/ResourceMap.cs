using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Kaynak sahaları. Her kaynak türünün bir gri tonlu katmanı (doku) vardır; katman haritanın tamamını kaplar.
    /// Piksel değeri 0 = kaynak yok, 255 = tam. Şimdilik sahalar düz boyanır (var/yok); ileride ara değerler yoğunluk olur.
    /// Katmanlar elle boyanır: Fargolar > Kaynak Sahalarını Boya. Haritayla aynı nesnede durur (BiomeMap'in alanını kullanır).
    /// </summary>
    [DefaultExecutionOrder(-89)]
    [RequireComponent(typeof(BiomeMap))]
    public class ResourceMap : MonoBehaviour
    {
        public static ResourceMap Instance { get; private set; }

        [Tooltip("ResourceType sırasıyla katmanlar. Read/Write açık olmalı (Map/Kaynaklar klasörü kendiliğinden ayarlanır). Boş = o kaynak hiçbir yerde yok.")]
        [SerializeField] Texture2D[] layers = new Texture2D[ResourceTable.Count];

        readonly Layer[] data = new Layer[ResourceTable.Count];
        readonly GameObject[] overlays = new GameObject[ResourceTable.Count];
        BiomeMap biomeMap;

        struct Layer
        {
            public byte[] Values;
            public int Width;
            public int Height;
        }

        void Awake()
        {
            Instance = this;
            biomeMap = GetComponent<BiomeMap>();
            for (int i = 0; i < ResourceTable.Count; i++)
            {
                var tex = layers != null && i < layers.Length ? layers[i] : null;
                if (!tex) continue;
                var pixels = tex.GetPixels32();
                var values = new byte[pixels.Length];
                for (int p = 0; p < pixels.Length; p++) values[p] = pixels[p].r;
                data[i] = new Layer { Values = values, Width = tex.width, Height = tex.height };
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Bu noktada kaynağın miktarı: 0 (yok) - 1 (tam).</summary>
        public float Amount(ResourceType type, Vector2 world)
        {
            var layer = data[(int)type];
            if (layer.Values == null || !ToPixel(layer, world, out int x, out int y)) return 0f;
            return layer.Values[y * layer.Width + x] / 255f;
        }

        public bool Has(ResourceType type, Vector2 world) => Amount(type, world) > 0f;

        /// <summary>Bu noktadaki kaynaklar.</summary>
        public List<ResourceType> At(Vector2 world)
        {
            var list = new List<ResourceType>();
            for (int i = 0; i < ResourceTable.Count; i++)
                if (Has((ResourceType)i, world)) list.Add((ResourceType)i);
            return list;
        }

        /// <summary>Bu noktadaki kaynakların adları ("Ağaç, Hayvan"); yoksa boş.</summary>
        public string Describe(Vector2 world)
        {
            var list = At(world);
            var names = new string[list.Count];
            for (int i = 0; i < list.Count; i++) names[i] = ResourceTable.Name(list[i]);
            return string.Join(", ", names);
        }

        /// <summary>En yakın kaynak sahası pikselinin ortası (kuş uçuşu, en çok maxDistance birim).</summary>
        public bool FindNearest(ResourceType type, Vector2 from, float maxDistance, out Vector2 point)
        {
            point = from;
            var layer = data[(int)type];
            if (layer.Values == null) return false;

            Rect r = biomeMap.WorldRect;
            float ppu = layer.Width / r.width;
            int cx = Mathf.FloorToInt((from.x - r.xMin) * ppu);
            int cy = Mathf.FloorToInt((from.y - r.yMin) * ppu);
            int reach = Mathf.CeilToInt(maxDistance * ppu);
            int best = int.MaxValue;
            for (int y = Mathf.Max(0, cy - reach); y <= Mathf.Min(layer.Height - 1, cy + reach); y++)
            {
                for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(layer.Width - 1, cx + reach); x++)
                {
                    if (layer.Values[y * layer.Width + x] == 0) continue;
                    int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d >= best) continue;
                    best = d;
                    point = new Vector2(r.xMin + (x + 0.5f) / ppu, r.yMin + (y + 0.5f) / ppu);
                }
            }
            return best <= reach * reach;
        }

        bool ToPixel(Layer layer, Vector2 world, out int x, out int y)
        {
            Rect r = biomeMap.WorldRect;
            x = Mathf.FloorToInt((world.x - r.xMin) / r.width * layer.Width);
            y = Mathf.FloorToInt((world.y - r.yMin) / r.height * layer.Height);
            return x >= 0 && y >= 0 && x < layer.Width && y < layer.Height;
        }

        // ---------------------------------------------------------------- Dev modu

        /// <summary>Dev modu katmanı: yalnız verilen kaynağın sahası renkli görünür (null = hepsi kapalı).</summary>
        public void ShowOverlay(ResourceType? type)
        {
            for (int i = 0; i < ResourceTable.Count; i++)
            {
                bool visible = type.HasValue && (int)type.Value == i;
                if (visible && !overlays[i]) overlays[i] = BuildOverlay((ResourceType)i);
                if (overlays[i] && overlays[i].activeSelf != visible) overlays[i].SetActive(visible);
            }
        }

        GameObject BuildOverlay(ResourceType type)
        {
            var layer = data[(int)type];
            if (layer.Values == null) return null;

            Color32 color = ResourceTable.OverlayColor(type);
            var colors = new Color32[layer.Values.Length];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Color32(color.r, color.g, color.b, (byte)(layer.Values[i] * 0.55f));

            var tex = new Texture2D(layer.Width, layer.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixels32(colors);
            tex.Apply();

            Rect r = biomeMap.WorldRect;
            var sprite = Sprite.Create(tex, new Rect(0, 0, layer.Width, layer.Height), Vector2.zero, layer.Width / r.width);
            var go = new GameObject("KaynakKatmani_" + ResourceTable.FileName(type));
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -55; // haritanın üstünde, yürünebilirlik katmanının altında
            var mapRenderer = GetComponent<SpriteRenderer>();
            if (mapRenderer) sr.sharedMaterial = mapRenderer.sharedMaterial;
            return go;
        }
    }
}
