using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Dünya haritasının iklim verisi. Maske dokusunun her pikseli bir iklim bölgesidir.
    /// Haritanın sol alt köşesi bu nesnenin konumudur.
    /// Hareket, yol bulma ızgarasının hücrelerine göre olur (CellBiome); kural harita üreticisiyle aynıdır.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class BiomeMap : MonoBehaviour
    {
        public static BiomeMap Instance { get; private set; }

        [Tooltip("İklim maskesi. Read/Write açık olmalı. Renkler: BiomeTable.")]
        [SerializeField] Texture2D mask;
        [Tooltip("Maskede kaç piksel 1 dünya birimine denk gelir.")]
        [SerializeField] float pixelsPerUnit = 20f;
        [Tooltip("Yol bulma ızgarasında bir hücre kaç maske pikseli. Harita üreticisi belirler (HaritaBilgisi.json), Kurulum ayarlar.")]
        [SerializeField] int pathCellPixels = 4;

        byte[] biomes;
        int width;
        int height;
        byte[] cellBiomes;
        int cellsX;
        int cellsY;
        GameObject walkOverlay;

        public GridPathfinder Pathfinder { get; private set; }

        /// <summary>Haritanın dünyadaki alanı. Maskeden hesaplanır; editörde (oyun çalışmazken) de geçerli.</summary>
        public Rect WorldRect => mask
            ? new Rect(transform.position, new Vector2(mask.width / pixelsPerUnit, mask.height / pixelsPerUnit))
            : new Rect(transform.position, Vector2.zero);

        void Awake()
        {
            Instance = this;
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            width = mask.width;
            height = mask.height;
            var pixels = mask.GetPixels32();
            biomes = new byte[pixels.Length];

            // Maskede az sayıda renk olduğu için sınıflandırmayı önbelleğe al.
            var cache = new Dictionary<int, byte>();
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                int key = (c.r << 16) | (c.g << 8) | c.b;
                if (!cache.TryGetValue(key, out byte value))
                {
                    value = (byte)BiomeTable.Classify(c);
                    cache[key] = value;
                }
                biomes[i] = value;
            }

            BuildPathfinder();
        }

        /// <summary>
        /// Bir hücrenin arazisi (harita üreticisindeki hucre_durumu ile aynı kural):
        /// köprü pikseli varsa Köprü, nehir pikseli varsa Nehir, ortası geçilebilirse o arazi,
        /// ortası Dağlık ve içinde geçit pikseli varsa Geçit, yoksa ortadaki arazi.
        /// </summary>
        Biome CellBiomeFromMask(int cx, int cy)
        {
            int cell = pathCellPixels;
            int px0 = cx * cell;
            int py0 = cy * cell;
            var center = (Biome)biomes[(py0 + cell / 2) * width + px0 + cell / 2];

            bool river = false, bridge = false, pass = false;
            for (int y = py0; y < py0 + cell; y++)
            {
                for (int x = px0; x < px0 + cell; x++)
                {
                    switch ((Biome)biomes[y * width + x])
                    {
                        case Biome.Nehir: river = true; break;
                        case Biome.Kopru: bridge = true; break;
                        case Biome.Gecit: pass = true; break;
                    }
                }
            }

            if (bridge && center != Biome.Deniz) return Biome.Kopru;
            if (river) return Biome.Nehir;
            if (BiomeTable.Passable(center)) return center;
            if (pass && center == Biome.Daglik) return Biome.Gecit;
            return center;
        }

        void BuildPathfinder()
        {
            int cell = pathCellPixels;
            cellsX = width / cell;
            cellsY = height / cell;
            cellBiomes = new byte[cellsX * cellsY];
            var speeds = new float[cellsX * cellsY];
            var corridors = new byte[cellsX * cellsY];

            for (int cy = 0; cy < cellsY; cy++)
            {
                for (int cx = 0; cx < cellsX; cx++)
                {
                    var b = CellBiomeFromMask(cx, cy);
                    cellBiomes[cy * cellsX + cx] = (byte)b;
                    speeds[cy * cellsX + cx] = BiomeTable.Speed(b);
                    corridors[cy * cellsX + cx] = b == Biome.Kopru ? GridPathfinder.CorridorBridge
                        : b == Biome.Gecit ? GridPathfinder.CorridorTrail : (byte)0;
                }
            }

            Pathfinder = new GridPathfinder(cellsX, cellsY, cell / pixelsPerUnit, transform.position, speeds, corridors);
        }

        /// <summary>Yol bulur; nehir köprünün, dağ geçidi patikanın üstünden geçilir.</summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to)
        {
            var bridges = new List<Vector2[]>(Bridge.All.Count);
            foreach (var bridge in Bridge.All) bridges.Add(new[] { bridge.EndA, bridge.EndB });
            var trails = new List<Vector2[]>(Trail.All.Count);
            foreach (var trail in Trail.All) trails.Add(trail.Points);
            return Pathfinder.FindPath(from, to, bridges, trails);
        }

        public bool Contains(Vector2 world) => WorldRect.Contains(world);

        /// <summary>Bu noktadaki hareket arazisi (yol bulma hücresine göre).</summary>
        public Biome GetBiome(Vector2 world)
        {
            Vector2 local = (world - (Vector2)transform.position) * pixelsPerUnit / pathCellPixels;
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y);
            if (x < 0 || y < 0 || x >= cellsX || y >= cellsY) return Biome.Deniz;
            return (Biome)cellBiomes[y * cellsX + x];
        }

        /// <summary>Maskede bu noktaya boyanmış renk (dev modunda boyamaya yardım için).</summary>
        public Biome GetMaskBiome(Vector2 world)
        {
            Vector2 local = world - (Vector2)transform.position;
            int x = Mathf.FloorToInt(local.x * pixelsPerUnit);
            int y = Mathf.FloorToInt(local.y * pixelsPerUnit);
            if (x < 0 || y < 0 || x >= width || y >= height) return Biome.Deniz;
            return (Biome)biomes[y * width + x];
        }

        /// <summary>
        /// Dev modu katmanı: geçilmez kara kırmızı, geçit sarı, köprü mavi. Haritanın üstünde, yerleşimlerin altında.
        /// </summary>
        public void SetWalkOverlay(bool visible)
        {
            if (visible && !walkOverlay) BuildWalkOverlay();
            if (walkOverlay && walkOverlay.activeSelf != visible) walkOverlay.SetActive(visible);
        }

        void BuildWalkOverlay()
        {
            var colors = new Color32[cellsX * cellsY];
            var blocked = new Color32(220, 30, 30, 110);
            var pass = new Color32(255, 210, 20, 190);
            var bridge = new Color32(30, 220, 255, 220);
            for (int i = 0; i < colors.Length; i++)
            {
                var b = (Biome)cellBiomes[i];
                colors[i] = b == Biome.Gecit ? pass
                    : b == Biome.Kopru ? bridge
                    : b != Biome.Deniz && !BiomeTable.Passable(b) ? blocked
                    : new Color32(0, 0, 0, 0);
            }

            var tex = new Texture2D(cellsX, cellsY, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixels32(colors);
            tex.Apply();

            float cellWorld = pathCellPixels / pixelsPerUnit;
            var sprite = Sprite.Create(tex, new Rect(0, 0, cellsX, cellsY), Vector2.zero, 1f / cellWorld);
            walkOverlay = new GameObject("YurunebilirlikKatmani");
            walkOverlay.transform.SetParent(transform, false);
            var sr = walkOverlay.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -50;
            var mapRenderer = GetComponent<SpriteRenderer>();
            if (mapRenderer) sr.sharedMaterial = mapRenderer.sharedMaterial;
        }
    }
}
