using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// Biome data of the world map. Each pixel of the mask texture is one biome.
    /// The map's bottom-left corner is this object's position.
    /// Movement follows the cells of the pathfinding grid (CellBiome); the rule matches the map generator.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class BiomeMap : MonoBehaviour
    {
        public static BiomeMap Instance { get; private set; }

        [Tooltip("Biome mask. Read/Write must be enabled. Colors: BiomeTable.")]
        [SerializeField] Texture2D mask;
        [Tooltip("How many mask pixels make up 1 world unit.")]
        [SerializeField] float pixelsPerUnit = 20f;
        [Tooltip("Mask pixels per pathfinding grid cell. Decided by the map generator (MapInfo.json), applied by ProjectSetup.")]
        [SerializeField] int pathCellPixels = 4;

        byte[] biomes;
        int width;
        int height;
        byte[] cellBiomes;
        int cellsX;
        int cellsY;
        GameObject walkOverlay;

        public GridPathfinder Pathfinder { get; private set; }

        /// <summary>The map's area in world space. Computed from the mask; also valid in the editor (when the game is not running).</summary>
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

            // The mask has only a few colors, so cache the classification.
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
        /// A cell's terrain (same rule as hucre_durumu in the map generator):
        /// Bridge if it has a bridge pixel, River if it has a river pixel, the center terrain if that is passable,
        /// Pass if the center is Mountains and the cell has a pass pixel, otherwise the center terrain.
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
                        case Biome.River: river = true; break;
                        case Biome.Bridge: bridge = true; break;
                        case Biome.Pass: pass = true; break;
                    }
                }
            }

            if (bridge && center != Biome.Sea) return Biome.Bridge;
            if (river) return Biome.River;
            if (BiomeTable.Passable(center)) return center;
            if (pass && center == Biome.Mountains) return Biome.Pass;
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
                    corridors[cy * cellsX + cx] = b == Biome.Bridge ? GridPathfinder.CorridorBridge
                        : b == Biome.Pass ? GridPathfinder.CorridorTrail : (byte)0;
                }
            }

            Pathfinder = new GridPathfinder(cellsX, cellsY, cell / pixelsPerUnit, transform.position, speeds, corridors);
        }

        /// <summary>Finds a path; rivers are crossed over the bridge, mountain passes along the trail.</summary>
        public List<Vector2> FindPath(Vector2 from, Vector2 to)
        {
            var bridges = new List<Vector2[]>(Bridge.All.Count);
            foreach (var bridge in Bridge.All) bridges.Add(new[] { bridge.EndA, bridge.EndB });
            var trails = new List<Vector2[]>(Trail.All.Count);
            foreach (var trail in Trail.All) trails.Add(trail.Points);
            return Pathfinder.FindPath(from, to, bridges, trails);
        }

        public bool Contains(Vector2 world) => WorldRect.Contains(world);

        /// <summary>Movement terrain at this point (based on the pathfinding cell).</summary>
        public Biome GetBiome(Vector2 world)
        {
            Vector2 local = (world - (Vector2)transform.position) * pixelsPerUnit / pathCellPixels;
            int x = Mathf.FloorToInt(local.x);
            int y = Mathf.FloorToInt(local.y);
            if (x < 0 || y < 0 || x >= cellsX || y >= cellsY) return Biome.Sea;
            return (Biome)cellBiomes[y * cellsX + x];
        }

        /// <summary>The color painted on the mask at this point (helps with painting in dev mode).</summary>
        public Biome GetMaskBiome(Vector2 world)
        {
            Vector2 local = world - (Vector2)transform.position;
            int x = Mathf.FloorToInt(local.x * pixelsPerUnit);
            int y = Mathf.FloorToInt(local.y * pixelsPerUnit);
            if (x < 0 || y < 0 || x >= width || y >= height) return Biome.Sea;
            return (Biome)biomes[y * width + x];
        }

        /// <summary>
        /// Dev mode overlay: impassable land red, passes yellow, bridges blue. Above the map, below the settlements.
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
                colors[i] = b == Biome.Pass ? pass
                    : b == Biome.Bridge ? bridge
                    : b != Biome.Sea && !BiomeTable.Passable(b) ? blocked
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
            walkOverlay = new GameObject("WalkabilityOverlay");
            walkOverlay.transform.SetParent(transform, false);
            var sr = walkOverlay.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -50;
            var mapRenderer = GetComponent<SpriteRenderer>();
            if (mapRenderer) sr.sharedMaterial = mapRenderer.sharedMaterial;
        }
    }
}
