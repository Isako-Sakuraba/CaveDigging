using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Unity.Profiling;

// The streamer owns generated textures. Each delivered texture is a lease: release it
// when the corresponding SpriteRenderer/Sprite no longer references it.
public class VoronoiBlockStreamer : MonoBehaviour
{
    [Min(0)] public int prefetchMargin = 2;
    [Min(1)] public int maxBlocksPerFrame = 4;
    [Min(0.001f)] public float blockWorldSize = 1f;
    [Min(1)] public int maxCachedTextures = 1024;
    [Min(0)] public int evictionMargin = 4;
    [Min(0f)] public float maxGenerationMilliseconds = 3f;

    private static readonly ProfilerMarker QueueMarker = new ProfilerMarker("VoronoiStreamer.RebuildQueue");
    private static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("VoronoiStreamer.Generate");
    private static readonly ProfilerMarker EvictMarker = new ProfilerMarker("VoronoiStreamer.Evict");
    private sealed class Entry
    {
        public Vector2Int position;
        public Texture2D texture;
        public int leases;
        public long lastUse;
        public bool retired;
    }
    private readonly Dictionary<Vector2Int, Entry> textures = new Dictionary<Vector2Int, Entry>();
    private readonly Dictionary<Texture2D, Entry> tracked = new Dictionary<Texture2D, Entry>();
    private readonly List<Vector2Int> pending = new List<Vector2Int>();
    private readonly List<Vector2Int> removal = new List<Vector2Int>();
    private Camera viewCamera;
    private Func<Vector2Int, VoronoiSettings> settingsForBlock;
    private int seed, nextPending, previousLimit;
    private RectInt previousArea, visibleArea, keepArea;
    private bool hasArea, capacityBlocked;
    private long accessCounter;

    // Each event subscriber receives one lease and must call ReleaseTexture.
    public event Action<Vector2Int, Texture2D> BlockReady;
    public int CachedBlockCount { get { return textures.Count; } }

    public void Initialize(Camera camera, int caveSeed, Func<Vector2Int, VoronoiSettings> resolver)
    {
        if (camera == null) throw new ArgumentNullException(nameof(camera));
        if (resolver == null) throw new ArgumentNullException(nameof(resolver));
        ClearCache();
        viewCamera = camera; seed = caveSeed; settingsForBlock = resolver;
    }

    // A successful lookup acquires one lease. Release it after removing all references.
    public bool TryGetTexture(Vector2Int blockPosition, out Texture2D texture)
    {
        if (textures.TryGetValue(blockPosition, out var entry))
        {
            entry.leases++; entry.lastUse = ++accessCounter;
            texture = entry.texture; return true;
        }
        texture = null; return false;
    }

    public void ReleaseTexture(Texture2D texture)
    {
        if (texture == null || !tracked.TryGetValue(texture, out var entry) || entry.leases <= 0) return;
        entry.leases--; capacityBlocked = false;
        if (entry.leases == 0)
        {
            if (entry.retired) DestroyEntry(entry);
            else if (hasArea && !keepArea.Contains(entry.position)) Retire(entry);
            else if (tracked.Count > Mathf.Max(1, maxCachedTextures)) Evict();
        }
    }

    // Forget a changed block immediately, but retain its old texture until all users release it.
    public void Invalidate(Vector2Int blockPosition)
    {
        if (textures.TryGetValue(blockPosition, out var entry)) Retire(entry);
        hasArea = false; capacityBlocked = false;
    }

    public void RefreshPending() { hasArea = false; capacityBlocked = false; }

    // Leased textures remain alive until ReleaseTexture, including after invalidation.
    public void ClearCache()
    {
        removal.Clear();
        foreach (var pair in textures) removal.Add(pair.Key);
        foreach (var position in removal) if (textures.TryGetValue(position, out var entry)) Retire(entry);
        removal.Clear(); pending.Clear(); nextPending = 0; hasArea = false; capacityBlocked = false;
    }

    private void Retire(Entry entry)
    {
        textures.Remove(entry.position);
        entry.retired = true;
        if (entry.leases == 0) DestroyEntry(entry);
    }

    private void DestroyEntry(Entry entry)
    {
        tracked.Remove(entry.texture);
        if (entry.texture != null) Destroy(entry.texture);
    }

    private void Update()
    {
        if (viewCamera == null || settingsForBlock == null) return;
        if (!TryGetVisibleArea(out RectInt visible)) return;
        int margin = Mathf.Max(0, prefetchMargin);
        var area = Expand(visible, margin);
        var retention = Expand(area, Mathf.Max(0, evictionMargin));
        bool changed = !hasArea || area != previousArea || visible != visibleArea || retention != keepArea;
        visibleArea = visible; keepArea = retention;
        int limit = Mathf.Max(1, maxCachedTextures);
        bool limitChanged = previousLimit != limit; previousLimit = limit;
        if (changed)
        {
            previousArea = area; hasArea = true;
            RebuildQueue(area, visible);
            Evict();
        }
        else if (limitChanged) Evict();
        if (changed || limitChanged) capacityBlocked = false;
        if (capacityBlocked) return;
        int countBudget = Mathf.Max(1, maxBlocksPerFrame);
        long start = Stopwatch.GetTimestamp();
        double timeBudget = Math.Max(0.0, maxGenerationMilliseconds);
        while (countBudget-- > 0 && nextPending < pending.Count)
        {
            if (timeBudget > 0 && (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency >= timeBudget) break;
            if (tracked.Count >= limit)
            {
                Evict(true);
                if (tracked.Count >= limit) { capacityBlocked = true; break; } // Await release or a larger configured limit.
            }
            Vector2Int position = pending[nextPending++];
            if (!area.Contains(position) || textures.ContainsKey(position)) continue;
            VoronoiSettings settings = settingsForBlock(position);
            if (settings == null) continue;
            Texture2D texture;
            using (GenerateMarker.Auto()) texture = VoronoiGenerator.Generate(settings, seed, position);
            var entry = new Entry { position = position, texture = texture, lastUse = ++accessCounter };
            textures.Add(position, entry); tracked.Add(texture, entry);
            var subscribers = BlockReady;
            if (subscribers != null)
            {
                var listeners = subscribers.GetInvocationList();
                entry.leases += listeners.Length;
                foreach (Action<Vector2Int, Texture2D> listener in listeners) listener(position, texture);
            }
            if (tracked.Count > limit) Evict();
        }
    }

    private static RectInt Expand(RectInt rect, int margin)
    {
        return new RectInt(rect.xMin - margin, rect.yMin - margin, rect.width + margin * 2, rect.height + margin * 2);
    }

    private void RebuildQueue(RectInt area, RectInt visible)
    {
        using (QueueMarker.Auto())
        {
            pending.Clear(); nextPending = 0;
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
            {
                var position = new Vector2Int(x, y);
                if (!textures.ContainsKey(position)) pending.Add(position);
            }
            Vector3 center = viewCamera.transform.position;
            float size = Mathf.Max(.001f, blockWorldSize);
            pending.Sort((a, b) =>
            {
                bool av = visible.Contains(a), bv = visible.Contains(b);
                if (av != bv) return av ? -1 : 1;
                double ax = (a.x + .5) * size - center.x, ay = (a.y + .5) * size - center.y;
                double bx = (b.x + .5) * size - center.x, by = (b.y + .5) * size - center.y;
                int distance = (ax * ax + ay * ay).CompareTo(bx * bx + by * by);
                if (distance != 0) return distance;
                int row = a.y.CompareTo(b.y); return row != 0 ? row : a.x.CompareTo(b.x);
            });
        }
    }

    private void Evict(bool makeRoom = false)
    {
        using (EvictMarker.Auto())
        {
            removal.Clear();
            foreach (var pair in textures)
                if (!keepArea.Contains(pair.Key) && pair.Value.leases == 0) removal.Add(pair.Key);
            foreach (var position in removal) if (textures.TryGetValue(position, out var entry)) Retire(entry);
            removal.Clear();
            int target = Mathf.Max(1, maxCachedTextures) - (makeRoom ? 1 : 0);
            while (tracked.Count > target)
            {
                Entry oldest = null;
                foreach (var entry in textures.Values)
                {
                    // Do not thrash the active generation region or destroy a leased texture.
                    if (entry.leases != 0 || previousArea.Contains(entry.position)) continue;
                    if (oldest == null || entry.lastUse < oldest.lastUse) oldest = entry;
                }
                if (oldest == null) break; // Live leases and the active area are never evicted.
                Retire(oldest);
            }
        }
    }

    private bool TryGetVisibleArea(out RectInt result)
    {
        result = default;
        var plane = new Plane(Vector3.forward, Vector3.zero);
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int y = 0; y <= 1; y++)
        for (int x = 0; x <= 1; x++)
        {
            Ray ray = viewCamera.ViewportPointToRay(new Vector3(x, y, 0));
            if (!plane.Raycast(ray, out float distance)) return false;
            Vector3 point = ray.GetPoint(distance);
            minX = Mathf.Min(minX, point.x); maxX = Mathf.Max(maxX, point.x);
            minY = Mathf.Min(minY, point.y); maxY = Mathf.Max(maxY, point.y);
        }
        float size = Mathf.Max(.001f, blockWorldSize);
        int left = Mathf.FloorToInt(minX / size), bottom = Mathf.FloorToInt(minY / size);
        int right = Mathf.FloorToInt(maxX / size), top = Mathf.FloorToInt(maxY / size);
        result = new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        return true;
    }

    private void OnDestroy() { ClearCache(); }
}
