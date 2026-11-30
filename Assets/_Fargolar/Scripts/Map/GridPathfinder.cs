using System.Collections.Generic;
using UnityEngine;

namespace Fargolar
{
    /// <summary>
    /// A* pathfinding on a grid. Each cell has a speed multiplier;
    /// cost = path length / speed, so the fastest path is found. Speed 0 = impassable.
    /// Where the path crosses bridge or pass cells, that part follows the bridge or trail line
    /// (the party walks right over the bridge and along the trail).
    /// </summary>
    public class GridPathfinder
    {
        static readonly int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] dy = { 0, 0, 1, -1, 1, -1, 1, -1 };
        const float Sqrt2 = 1.41421356f;
        /// <summary>The path's entry and exit cells snap to a bridge or trail point if they are at most this close to it.</summary>
        const float SnapDistance = 1.5f;
        public const byte CorridorBridge = 1;
        public const byte CorridorTrail = 2;

        readonly int w;
        readonly int h;
        readonly float cellSize;
        readonly Vector2 origin;
        readonly float[] speed;
        readonly byte[] corridorCell;

        readonly float[] g;
        readonly int[] parent;
        readonly int[] openStamp;
        readonly int[] closedStamp;
        int stamp;

        readonly List<float> heapKeys = new List<float>();
        readonly List<int> heapValues = new List<int>();

        /// <param name="corridorCell">Whether a cell is a bridge (CorridorBridge) or a pass (CorridorTrail); 0 = neither.</param>
        public GridPathfinder(int width, int height, float cellSize, Vector2 origin, float[] speed, byte[] corridorCell = null)
        {
            w = width;
            h = height;
            this.cellSize = cellSize;
            this.origin = origin;
            this.speed = speed;
            this.corridorCell = corridorCell;
            g = new float[w * h];
            parent = new int[w * h];
            openStamp = new int[w * h];
            closedStamp = new int[w * h];
        }

        public Vector2Int ToCell(Vector2 world)
        {
            Vector2 l = (world - origin) / cellSize;
            return new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(l.x), 0, w - 1), Mathf.Clamp(Mathf.FloorToInt(l.y), 0, h - 1));
        }

        public Vector2 CellCenter(int x, int y) => origin + new Vector2((x + 0.5f) * cellSize, (y + 0.5f) * cellSize);

        bool Passable(Vector2Int c) => speed[c.y * w + c.x] > 0f;

        float SpeedAtWorld(Vector2 world)
        {
            var c = ToCell(world);
            return speed[c.y * w + c.x];
        }

        /// <summary>The point itself if it is passable, otherwise the center of the nearest passable cell.</summary>
        public bool TryGetNearestPassable(Vector2 world, float maxDistance, out Vector2 result)
        {
            var c = ToCell(world);
            if (Passable(c))
            {
                result = world;
                return true;
            }
            if (TryFindNearestPassable(c, CellsFor(maxDistance), out var n))
            {
                result = CellCenter(n.x, n.y);
                return true;
            }
            result = world;
            return false;
        }

        /// <summary>How many cells a distance in world units spans (so searches keep the same reach even if the cell size changes).</summary>
        int CellsFor(float distance) => Mathf.Max(1, Mathf.CeilToInt(distance / cellSize));

        bool TryFindNearestPassable(Vector2Int c, int maxRadius, out Vector2Int result)
        {
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int y = c.y - r; y <= c.y + r; y++)
                {
                    for (int x = c.x - r; x <= c.x + r; x++)
                    {
                        if (Mathf.Abs(x - c.x) != r && Mathf.Abs(y - c.y) != r) continue;
                        if (x < 0 || y < 0 || x >= w || y >= h) continue;
                        if (speed[y * w + x] > 0f)
                        {
                            result = new Vector2Int(x, y);
                            return true;
                        }
                    }
                }
            }
            result = c;
            return false;
        }

        /// <summary>
        /// Returns a passable path from start to target (excluding the start point).
        /// If the target is impassable, goes to the nearest passable point. Null if there is no path.
        /// bridges: the two ends of each bridge, trails: the points of each trail. Where the path crosses bridge or
        /// pass cells, that part runs over the bridge or along the trail.
        /// </summary>
        public List<Vector2> FindPath(Vector2 fromWorld, Vector2 toWorld, IList<Vector2[]> bridges = null, IList<Vector2[]> trails = null)
        {
            var s = ToCell(fromWorld);
            var t = ToCell(toWorld);

            if (!Passable(s) && !TryFindNearestPassable(s, CellsFor(3f), out s)) return null;
            if (!Passable(t))
            {
                if (!TryFindNearestPassable(t, CellsFor(12.5f), out t)) return null;
                toWorld = CellCenter(t.x, t.y);
            }
            if (s == t) return new List<Vector2> { toWorld };

            stamp++;
            heapKeys.Clear();
            heapValues.Clear();

            int si = s.y * w + s.x;
            int ti = t.y * w + t.x;
            g[si] = 0f;
            parent[si] = -1;
            openStamp[si] = stamp;
            Push(Heuristic(s.x, s.y, t), si);

            bool found = false;
            while (heapValues.Count > 0)
            {
                int cur = Pop();
                if (closedStamp[cur] == stamp) continue;
                closedStamp[cur] = stamp;
                if (cur == ti)
                {
                    found = true;
                    break;
                }

                int cx = cur % w;
                int cy = cur / w;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int ni = ny * w + nx;
                    if (speed[ni] <= 0f || closedStamp[ni] == stamp) continue;

                    bool diagonal = d >= 4;
                    // Prevent corner cutting (so the path does not leak from the shore into the sea).
                    if (diagonal && (speed[cy * w + nx] <= 0f || speed[ny * w + cx] <= 0f)) continue;

                    float step = diagonal ? Sqrt2 : 1f;
                    float cost = step * 0.5f * (1f / speed[cur] + 1f / speed[ni]);
                    float ng = g[cur] + cost;
                    if (openStamp[ni] != stamp || ng < g[ni])
                    {
                        openStamp[ni] = stamp;
                        g[ni] = ng;
                        parent[ni] = cur;
                        Push(ng + Heuristic(nx, ny, t), ni);
                    }
                }
            }

            if (!found) return null;

            var route = new List<int>();
            for (int i = ti; i != si; i = parent[i]) route.Add(i);
            route.Reverse();

            // Turn the cell path into points; the part through bridge and pass cells follows the line (fixed points).
            var points = new List<Vector2>(route.Count);
            var fixedPoint = new List<bool>(route.Count);
            int last = route.Count - 1;
            for (int k = 0; k <= last; k++)
            {
                int c = route[k];
                byte kind = corridorCell != null ? corridorCell[c] : (byte)0;
                var lines = kind == CorridorBridge ? bridges : kind == CorridorTrail ? trails : null;
                if (lines != null && lines.Count > 0)
                {
                    int end = k;
                    while (end < last && corridorCell[route[end + 1]] == kind) end++;
                    // If the segment touches the start or end of the path (the party stands in a pass or the target is
                    // in a pass, e.g. Koç), the entry is the party's position and the exit is the target.
                    bool startsHere = k == 0 && corridorCell[si] == kind;
                    bool endsHere = end == last;
                    Vector2 entry = startsHere ? fromWorld : CellCenter(c % w, c / w);
                    Vector2 exit = endsHere ? toWorld : CellCenter(route[end] % w, route[end] / w);
                    bool wholeBridge = kind == CorridorBridge && !startsHere && !endsHere;
                    if (TrySnap(entry, exit, lines, wholeBridge, out var snapped))
                    {
                        foreach (var p in snapped)
                        {
                            points.Add(p);
                            fixedPoint.Add(true);
                        }
                        k = end;
                        continue;
                    }
                }
                points.Add(CellCenter(c % w, c / w));
                fixedPoint.Add(false);
            }
            if (fixedPoint[fixedPoint.Count - 1])
            {
                points.Add(toWorld);
                fixedPoint.Add(false);
            }
            else
            {
                points[points.Count - 1] = toWorld;
            }

            // Segments between fixed points are smoothed separately; bridge ends are never skipped.
            var result = new List<Vector2>(points.Count);
            Vector2 anchor = fromWorld;
            int segmentStart = 0;
            for (int i = 0; i < points.Count; i++)
            {
                if (!fixedPoint[i] && i < points.Count - 1) continue;
                result.AddRange(Smooth(anchor, points.GetRange(segmentStart, i - segmentStart + 1)));
                anchor = points[i];
                segmentStart = i + 1;
            }
            return result;
        }

        /// <summary>
        /// The part of the best-fitting line for the entry and exit points, from its point nearest the entry to its
        /// point nearest the exit. wholeLine (when passing through a bridge): both ends are always taken.
        /// </summary>
        static bool TrySnap(Vector2 entry, Vector2 exit, IList<Vector2[]> lines, bool wholeLine, out List<Vector2> snapped)
        {
            float best = float.MaxValue;
            int bestLine = -1, bestI = 0, bestJ = 0;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                if (line == null || line.Length < 2) continue;
                int i = Nearest(line, entry, out float di);
                int j = Nearest(line, exit, out float dj);
                if (wholeLine && i == j) j = line.Length - 1 - i;
                if (i == j || di > SnapDistance || dj > SnapDistance) continue;
                if (di + dj < best)
                {
                    best = di + dj;
                    bestLine = l;
                    bestI = i;
                    bestJ = j;
                }
            }

            snapped = null;
            if (bestLine < 0) return false;
            snapped = new List<Vector2>(Mathf.Abs(bestJ - bestI) + 1);
            int step = bestJ > bestI ? 1 : -1;
            for (int k = bestI; k != bestJ + step; k += step) snapped.Add(lines[bestLine][k]);
            return true;
        }

        static int Nearest(Vector2[] line, Vector2 p, out float distance)
        {
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < line.Length; i++)
            {
                float d = (line[i] - p).sqrMagnitude;
                if (d < bestSq)
                {
                    bestSq = d;
                    best = i;
                }
            }
            distance = Mathf.Sqrt(bestSq);
            return best;
        }

        static float Heuristic(int x, int y, Vector2Int t)
        {
            int ax = Mathf.Abs(x - t.x);
            int ay = Mathf.Abs(y - t.y);
            return Mathf.Max(ax, ay) + (Sqrt2 - 1f) * Mathf.Min(ax, ay);
        }

        /// <summary>
        /// Smooths the grid path: if going straight from a point to a later point
        /// does not increase the total time, the points in between are dropped.
        /// </summary>
        List<Vector2> Smooth(Vector2 start, List<Vector2> points)
        {
            var all = new List<Vector2>(points.Count + 1) { start };
            all.AddRange(points);

            var prefix = new float[all.Count];
            for (int i = 1; i < all.Count; i++)
            {
                float c = LineCost(all[i - 1], all[i]);
                prefix[i] = prefix[i - 1] + (c < 0f ? 1e6f : c);
            }

            var result = new List<Vector2>();
            int anchor = 0;
            while (anchor < all.Count - 1)
            {
                int best = anchor + 1;
                for (int j = anchor + 2; j < all.Count; j++)
                {
                    float direct = LineCost(all[anchor], all[j]);
                    if (direct < 0f || direct > (prefix[j] - prefix[anchor]) * 1.02f + 0.01f) break;
                    best = j;
                }
                result.Add(all[best]);
                anchor = best;
            }
            return result;
        }

        /// <summary>Travel time along a straight line; -1 if it crosses anything impassable.</summary>
        float LineCost(Vector2 a, Vector2 b)
        {
            float len = Vector2.Distance(a, b);
            if (len < 1e-4f) return 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / (cellSize * 0.5f)));
            float seg = len / n;
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = SpeedAtWorld(Vector2.Lerp(a, b, (i + 0.5f) / n));
                if (s <= 0f) return -1f;
                total += seg / s;
            }
            return total;
        }

        void Push(float key, int value)
        {
            heapKeys.Add(key);
            heapValues.Add(value);
            int i = heapKeys.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (heapKeys[p] <= heapKeys[i]) break;
                Swap(i, p);
                i = p;
            }
        }

        int Pop()
        {
            int top = heapValues[0];
            int last = heapKeys.Count - 1;
            heapKeys[0] = heapKeys[last];
            heapValues[0] = heapValues[last];
            heapKeys.RemoveAt(last);
            heapValues.RemoveAt(last);

            int i = 0;
            int count = heapKeys.Count;
            while (true)
            {
                int l = i * 2 + 1;
                int r = l + 1;
                int m = i;
                if (l < count && heapKeys[l] < heapKeys[m]) m = l;
                if (r < count && heapKeys[r] < heapKeys[m]) m = r;
                if (m == i) break;
                Swap(i, m);
                i = m;
            }
            return top;
        }

        void Swap(int a, int b)
        {
            (heapKeys[a], heapKeys[b]) = (heapKeys[b], heapKeys[a]);
            (heapValues[a], heapValues[b]) = (heapValues[b], heapValues[a]);
        }
    }
}
