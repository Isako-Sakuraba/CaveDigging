using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

// Visual overlay only. The caller retains ownership of cave geometry and source sprites.
public sealed class CaveContourEffects : MonoBehaviour
{
    private static readonly ProfilerMarker FullMarker = new ProfilerMarker("CaveContour.FullRefresh");
    private static readonly ProfilerMarker LocalMarker = new ProfilerMarker("CaveContour.LocalRefresh");
    private static readonly ProfilerMarker ShadowMarker = new ProfilerMarker("CaveContour.ShadowChunk");
    [Header("Contact shadow")]
    public bool showContactShadow = true;
    [Range(0f, 1f)] public float shadowIntensity = .28f;
    [Range(0, 64)] public int shadowWidthPixels = 22;
    [Range(1, 32)] public int shadowChunkSize = 16;
    [Header("Exposed rock corners")]
    public bool roundCorners = true;
    [Range(0, 32)] public int cornerRadiusPixels = 5;

    private const int PixelsPerBlock = 64;
    private struct BlockVisual { public SpriteRenderer renderer; public Sprite source, copy; public int flags, radius; }
    private readonly Dictionary<Vector2Int, BlockVisual> visuals = new Dictionary<Vector2Int, BlockVisual>();
    private RectInt area;
    private Func<Vector2Int, bool> isSolid;
    private Func<Vector2Int, SpriteRenderer> findRenderer;
    private Transform outputParent;
    private Vector2 origin;
    private float blockSize;
    private sealed class ShadowChunk
    {
        public RectInt bounds;
        public GameObject obj;
        public Texture2D texture;
        public Sprite sprite;
        public Color32[] pixels;
    }
    private readonly Dictionary<Vector2Int, ShadowChunk> shadowChunks = new Dictionary<Vector2Int, ShadowChunk>();
    private readonly HashSet<Vector2Int> dirtyChunks = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> dirtyBlocks = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> dirtyCorners = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> dirtyShadowCells = new HashSet<Vector2Int>();
    private readonly Dictionary<Vector2Int, List<GameObject>> innerObjects = new Dictionary<Vector2Int, List<GameObject>>();
    private readonly Stack<GameObject> cornerPool = new Stack<GameObject>();
    private readonly Dictionary<Sprite, Color[]> cornerColorCache = new Dictionary<Sprite, Color[]>();
    private readonly Dictionary<Vector2Int, Sprite> sampledSprites = new Dictionary<Vector2Int, Sprite>();
    private int maskRadius, previousChunkSize;
    private Vector2[][] cachedVertices = new Vector2[16][];
    private ushort[][] cachedTriangles = new ushort[16][];
    private int geometryRadius = -1;
    private Texture2D cornerMask;
    private Sprite cornerSprite;
    private readonly List<GameObject> cornerObjects = new List<GameObject>();
    private readonly Dictionary<Vector2Int, int> innerCorners = new Dictionary<Vector2Int, int>();
    private bool previousShadow, previousRound;
    private float previousIntensity;
    private int previousWidth, previousRadius;
    private bool ready, needsRefresh;
    private bool backgroundVisible = true;

    // origin is the lower-left corner of block (0,0), in outputParent's local coordinates.
    // The resolver must also answer queries just outside area.
    public void Initialize(RectInt bounds, Func<Vector2Int, bool> solid,
        Func<Vector2Int, SpriteRenderer> rendererForBlock, Transform parent, Vector2 gridOrigin, float blockWorldSize = 1f)
    {
        if (solid == null || rendererForBlock == null || parent == null) throw new ArgumentNullException();
        if (bounds.width <= 0 || bounds.height <= 0 || blockWorldSize <= 0f) throw new ArgumentOutOfRangeException();
        Release();
        area = bounds; isSolid = solid; findRenderer = rendererForBlock;
        outputParent = parent; origin = gridOrigin; blockSize = blockWorldSize;
        ready = true;
        Refresh();
    }

    // Call after the occupancy or block renderers change. It does not change colliders or source textures.
    public void Refresh() { if (ready) needsRefresh = true; }

    // Queue edits until Update; the occupancy resolver must already reflect the change.
    public void RefreshBlock(Vector2Int blockPosition) { if (ready) dirtyBlocks.Add(blockPosition); }

    private void Rebuild()
    {
        using (FullMarker.Auto())
        {
            needsRefresh = false;
            dirtyBlocks.Clear(); dirtyCorners.Clear(); dirtyChunks.Clear(); dirtyShadowCells.Clear();
            int radius = roundCorners ? Mathf.Clamp(cornerRadiusPixels, 0, 32) : 0;
            if (previousChunkSize != Mathf.Clamp(shadowChunkSize, 1, 32)) ReleaseShadow();
            if (maskRadius != radius) ReleaseInnerCorners();
            EnsureCornerMask(radius);
            cornerColorCache.Clear(); sampledSprites.Clear();
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
            {
                var p = new Vector2Int(x, y);
                UpdateOuterCell(p, radius);
                UpdateInnerCell(p, radius);
            }
            BuildShadow(radius);
            previousShadow = showContactShadow; previousRound = roundCorners;
            previousIntensity = shadowIntensity; previousWidth = shadowWidthPixels; previousRadius = cornerRadiusPixels;
            previousChunkSize = Mathf.Clamp(shadowChunkSize, 1, 32);
        }
    }

    private void UpdateOuterCell(Vector2Int p, int radius)
    {
        visuals.TryGetValue(p, out BlockVisual old);
        SpriteRenderer renderer = isSolid(p) ? findRenderer(p) : null;
        Sprite current = renderer != null ? renderer.sprite : null;
        Sprite source = old.renderer == renderer && current == old.copy ? old.source : current;
        int flags = radius == 0 || renderer == null || source == null ? 0 :
            (Rounded(p, -1, -1) ? 1 : 0) | (Rounded(p, 1, -1) ? 2 : 0) |
            (Rounded(p, 1, 1) ? 4 : 0) | (Rounded(p, -1, 1) ? 8 : 0);
        if (old.copy != null && old.renderer == renderer && old.source == source &&
            current == old.copy && old.flags == flags && old.radius == radius) return;
        if (old.copy != null)
        {
            if (old.renderer != null && old.renderer.sprite == old.copy) old.renderer.sprite = old.source;
            Destroy(old.copy); visuals.Remove(p);
        }
        if (flags == 0) return;
        if (geometryRadius != radius) { geometryRadius = radius; Array.Clear(cachedVertices, 0, 16); Array.Clear(cachedTriangles, 0, 16); }
        Rect rect = source.rect;
        Vector2 pivot = new Vector2(source.pivot.x / rect.width, source.pivot.y / rect.height);
        Sprite copy = Sprite.Create(source.texture, rect, pivot, source.pixelsPerUnit, 0, SpriteMeshType.Tight, source.border);
        ApplyCorners(copy, radius, flags);
        visuals[p] = new BlockVisual { renderer = renderer, source = source, copy = copy, flags = flags, radius = radius };
        renderer.sprite = copy;
    }

    private void RebuildLocal()
    {
        using (LocalMarker.Auto())
        {
            int radius = roundCorners ? Mathf.Clamp(cornerRadiusPixels, 0, 32) : 0;
            int shadowHalo = 1 + (Mathf.Clamp(shadowWidthPixels, 0, 64) + 63) / 64;
            foreach (var p in dirtyBlocks)
            {
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var q = p + new Vector2Int(dx, dy);
                    if (area.Contains(q)) dirtyCorners.Add(q);
                }
                for (int dy = -shadowHalo; dy <= shadowHalo; dy++)
                for (int dx = -shadowHalo; dx <= shadowHalo; dx++)
                {
                    var q = p + new Vector2Int(dx, dy);
                    if (area.Contains(q)) { dirtyShadowCells.Add(q); dirtyChunks.Add(ChunkKey(q)); }
                }
            }
            foreach (var p in dirtyBlocks)
            {
                if (sampledSprites.TryGetValue(p, out var sampledSprite)) { cornerColorCache.Remove(sampledSprite); sampledSprites.Remove(p); }
                if (visuals.TryGetValue(p, out var old) && old.source != null) cornerColorCache.Remove(old.source);
                var renderer = findRenderer(p);
                if (renderer != null && renderer.sprite != null) cornerColorCache.Remove(renderer.sprite);
            }
            foreach (var p in dirtyCorners) UpdateOuterCell(p, radius);
            foreach (var p in dirtyCorners) UpdateInnerCell(p, radius);
            foreach (var key in dirtyChunks) BuildShadowChunk(key, radius, dirtyShadowCells);
            dirtyBlocks.Clear(); dirtyCorners.Clear(); dirtyChunks.Clear();
        }
    }

    private bool Rounded(Vector2Int p, int dx, int dy)
    {
        return !isSolid(p + new Vector2Int(dx, 0)) && !isSolid(p + new Vector2Int(0, dy))
            && !isSolid(p + new Vector2Int(dx, dy));
    }

    private void ApplyCorners(Sprite sprite, int radius, int flags)
    {
        if (cachedVertices[flags] != null) { sprite.OverrideGeometry(cachedVertices[flags], cachedTriangles[flags]); return; }
        var perimeter = new List<Vector2>();
        AddCorner(perimeter, (flags & 1) != 0, radius, 0, 0, 180);
        AddCorner(perimeter, (flags & 2) != 0, radius, 64, 0, 270);
        AddCorner(perimeter, (flags & 4) != 0, radius, 64, 64, 0);
        AddCorner(perimeter, (flags & 8) != 0, radius, 0, 64, 90);
        var vertices = new Vector2[perimeter.Count + 1];
        var triangles = new ushort[perimeter.Count * 3];
        vertices[0] = new Vector2(32f, 32f);
        for (int i = 0; i < perimeter.Count; i++)
        {
            vertices[i + 1] = perimeter[i];
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (ushort)(i + 1);
            triangles[i * 3 + 2] = (ushort)((i + 1) % perimeter.Count + 1);
        }
        cachedVertices[flags] = vertices; cachedTriangles[flags] = triangles;
        sprite.OverrideGeometry(vertices, triangles);
    }

    private static void AddCorner(List<Vector2> points, bool rounded, int r, int x, int y, int startDegrees)
    {
        if (!rounded) { points.Add(new Vector2(x, y)); return; }
        float cx = x == 0 ? r : 64 - r, cy = y == 0 ? r : 64 - r;
        // Quantize the arc to the same pixel grid as the block texture.
        for (int i = 0; i <= 5; i++)
        {
            float angle = (startDegrees + i * 18f) * Mathf.Deg2Rad;
            Vector2 point = new Vector2(Mathf.Round(cx + r * Mathf.Cos(angle)), Mathf.Round(cy + r * Mathf.Sin(angle)));
            if (points.Count == 0 || points[points.Count - 1] != point) points.Add(point);
        }
    }

    private void EnsureCornerMask(int radius)
    {
        if (radius == 0 || cornerSprite != null) return;
        var pixels = new Color32[radius * radius];
        for (int y = 0; y < radius; y++)
        for (int x = 0; x < radius; x++)
        {
            float dx = radius - (x + .5f), dy = radius - (y + .5f);
            pixels[y * radius + x] = new Color32(255, 255, 255, dx * dx + dy * dy >= radius * radius ? (byte)255 : (byte)0);
        }
        cornerMask = new Texture2D(radius, radius, TextureFormat.RGBA32, false)
            { name = "Cave inner corner mask", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        cornerMask.SetPixels32(pixels); cornerMask.Apply();
        cornerSprite = Sprite.Create(cornerMask, new Rect(0, 0, radius, radius), new Vector2(.5f, .5f),
            64f / blockSize, 0, SpriteMeshType.FullRect);
        maskRadius = radius;
    }

    private void UpdateInnerCell(Vector2Int p, int radius)
    {
        if (innerObjects.TryGetValue(p, out var previous))
        {
            foreach (var obj in previous) { obj.SetActive(false); cornerPool.Push(obj); cornerObjects.Remove(obj); }
            innerObjects.Remove(p);
        }
        innerCorners.Remove(p);
        if (radius == 0 || isSolid(p)) return;
        for (int dy = -1; dy <= 1; dy += 2)
        for (int dx = -1; dx <= 1; dx += 2)
        {
            if (!isSolid(p + new Vector2Int(dx, 0)) ||
                !isSolid(p + new Vector2Int(0, dy)) ||
                !isSolid(p + new Vector2Int(dx, dy))) continue;
            if (!TryCornerColor(p, dx, dy, out Color color)) continue;
            int flag = dx < 0 ? (dy < 0 ? 1 : 8) : (dy < 0 ? 2 : 4);
            innerCorners.TryGetValue(p, out int flags);
            innerCorners[p] = flags | flag;
            var obj = cornerPool.Count != 0 ? cornerPool.Pop() : new GameObject("Cave inner corner", typeof(SpriteRenderer));
            obj.transform.SetParent(outputParent, false);
            float left = p.x + (dx < 0 ? 0f : 1f - radius / 64f);
            float bottom = p.y + (dy < 0 ? 0f : 1f - radius / 64f);
            obj.transform.localPosition = origin + new Vector2((left + radius / 128f) * blockSize, (bottom + radius / 128f) * blockSize);
            var renderer = obj.GetComponent<SpriteRenderer>();
            renderer.sprite = cornerSprite; renderer.flipX = dx > 0; renderer.flipY = dy > 0;
            renderer.color = color; renderer.sortingOrder = 1;
            obj.SetActive(true);
            cornerObjects.Add(obj);
            if (!innerObjects.TryGetValue(p, out var list)) innerObjects[p] = list = new List<GameObject>(4);
            list.Add(obj);
        }
    }

    private bool TryCornerColor(Vector2Int p, int dx, int dy, out Color color)
    {
        // Prefer the horizontal neighbour, then the vertical one if its texture is unavailable.
        for (int i = 0; i < 2; i++)
        {
            var position = p + (i == 0 ? new Vector2Int(dx, 0) : new Vector2Int(0, dy));
            SpriteRenderer renderer = findRenderer(position);
            if (renderer == null || renderer.sprite == null || !renderer.sprite.texture.isReadable) continue;
            Sprite sprite = visuals.TryGetValue(position, out var visual) && renderer.sprite == visual.copy ? visual.source : renderer.sprite;
            Rect rect = sprite.rect;
            int x = i == 0 ? (dx < 0 ? (int)rect.width - 1 : 0) : (dx < 0 ? 0 : (int)rect.width - 1);
            int y = i == 0 ? (dy < 0 ? 0 : (int)rect.height - 1) : (dy < 0 ? (int)rect.height - 1 : 0);
            if (!cornerColorCache.TryGetValue(sprite, out var sampled))
            {
                sampled = new Color[4];
                sampled[0] = sprite.texture.GetPixel((int)rect.x, (int)rect.y);
                sampled[1] = sprite.texture.GetPixel((int)rect.x + (int)rect.width - 1, (int)rect.y);
                sampled[2] = sprite.texture.GetPixel((int)rect.x, (int)rect.y + (int)rect.height - 1);
                sampled[3] = sprite.texture.GetPixel((int)rect.x + (int)rect.width - 1, (int)rect.y + (int)rect.height - 1);
                cornerColorCache[sprite] = sampled;
            }
            sampledSprites[position] = sprite;
            int index = (x > 0 ? 1 : 0) + (y > 0 ? 2 : 0);
            color = sampled[index] * renderer.color;
            color.a = 1f;
            return true;
        }
        color = default;
        return false;
    }

    private void ReleaseInnerCorners()
    {
        foreach (var obj in cornerObjects) if (obj != null) Destroy(obj);
        foreach (var obj in cornerPool) if (obj != null) Destroy(obj);
        cornerObjects.Clear(); cornerPool.Clear(); innerObjects.Clear(); innerCorners.Clear(); cornerColorCache.Clear(); sampledSprites.Clear();
        if (cornerSprite != null) { Destroy(cornerSprite); cornerSprite = null; }
        if (cornerMask != null) { Destroy(cornerMask); cornerMask = null; }
        maskRadius = 0;
    }

    private Vector2Int ChunkKey(Vector2Int p)
    {
        int size = Mathf.Clamp(shadowChunkSize, 1, 32);
        return new Vector2Int((p.x - area.xMin) / size, (p.y - area.yMin) / size);
    }

    private void BuildShadow(int radius)
    {
        if (!showContactShadow || shadowWidthPixels <= 0 || shadowIntensity <= 0f)
        {
            foreach (var pair in shadowChunks) pair.Value.obj.SetActive(false);
            return;
        }
        int size = Mathf.Clamp(shadowChunkSize, 1, 32);
        int nx = (area.width + size - 1) / size, ny = (area.height + size - 1) / size;
        for (int y = 0; y < ny; y++)
        for (int x = 0; x < nx; x++) BuildShadowChunk(new Vector2Int(x, y), radius);
    }

    private void BuildShadowChunk(Vector2Int key, int radius, HashSet<Vector2Int> changed = null)
    {
        if (!showContactShadow || shadowWidthPixels <= 0 || shadowIntensity <= 0f) return;
        using (ShadowMarker.Auto())
        {
        int width = Mathf.Clamp(shadowWidthPixels, 0, 64);
        float intensity = Mathf.Clamp01(shadowIntensity);
        int size = Mathf.Clamp(shadowChunkSize, 1, 32);
        if (!shadowChunks.TryGetValue(key, out var chunk))
        {
            changed = null;
            int x = area.xMin + key.x * size, y = area.yMin + key.y * size;
            var bounds = new RectInt(x, y, Mathf.Min(size, area.xMax - x), Mathf.Min(size, area.yMax - y));
            int tw = bounds.width * PixelsPerBlock, th = bounds.height * PixelsPerBlock;
            chunk = new ShadowChunk { bounds = bounds, pixels = new Color32[checked(tw * th)] };
            chunk.texture = new Texture2D(tw, th, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Cave contact shadow" };
            chunk.sprite = Sprite.Create(chunk.texture, new Rect(0, 0, tw, th), Vector2.zero, 64f / blockSize, 0, SpriteMeshType.FullRect);
            chunk.obj = new GameObject("Cave contact shadow");
            chunk.obj.transform.SetParent(outputParent, false);
            chunk.obj.transform.localPosition = origin + new Vector2(x * blockSize, y * blockSize);
            var sr = chunk.obj.AddComponent<SpriteRenderer>(); sr.sprite = chunk.sprite; sr.sortingOrder = 0;
            shadowChunks.Add(key, chunk);
        }
        int w = chunk.bounds.width * PixelsPerBlock;
        var pixels = chunk.pixels;
        if (changed == null) Array.Clear(pixels, 0, pixels.Length);
        var solid = new bool[9];
        var corners = new int[9];
        // Distances are local to each block; the one-block halo is enough for width <= 64.
        for (int by = chunk.bounds.yMin; by < chunk.bounds.yMax; by++)
        for (int bx = chunk.bounds.xMin; bx < chunk.bounds.xMax; bx++)
        {
            var block = new Vector2Int(bx, by);
            if (changed != null && !changed.Contains(block)) continue;
            if (changed != null)
            {
                int ox = (bx - chunk.bounds.xMin) * 64, oy = (by - chunk.bounds.yMin) * 64;
                for (int row = 0; row < 64; row++) Array.Clear(pixels, (oy + row) * w + ox, 64);
            }
            Array.Clear(corners, 0, corners.Length);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int i = (dy + 1) * 3 + dx + 1;
                Vector2Int p = block + new Vector2Int(dx, dy);
                solid[i] = isSolid(p);
                if (solid[i] && radius > 0)
                    corners[i] = (Rounded(p, -1, -1) ? 1 : 0) | (Rounded(p, 1, -1) ? 2 : 0)
                        | (Rounded(p, 1, 1) ? 4 : 0) | (Rounded(p, -1, 1) ? 8 : 0);
            }
            if (solid[4] && corners[4] == 0) continue;
            innerCorners.TryGetValue(block, out int innerFlags);
            for (int py = 0; py < 64; py++)
            for (int px = 0; px < 64; px++)
            {
                float closest = float.PositiveInfinity;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int i = (dy + 1) * 3 + dx + 1;
                    if (!solid[i]) continue;
                    float lx = px + .5f - dx * 64f, ly = py + .5f - dy * 64f;
                    int corner = lx < 32 ? (ly < 32 ? 1 : 8) : (ly < 32 ? 2 : 4);
                    float r = (corners[i] & corner) != 0 ? radius : 0f;
                    float qx = Mathf.Abs(lx - 32f) - (32f - r), qy = Mathf.Abs(ly - 32f) - (32f - r);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                              + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    closest = Mathf.Min(closest, d);
                }
                // The filled wedge changes the actual contact boundary of the empty cell.
                if (innerFlags != 0)
                for (int cy = -1; cy <= 1; cy += 2)
                for (int cx = -1; cx <= 1; cx += 2)
                {
                    int flag = cx < 0 ? (cy < 0 ? 1 : 8) : (cy < 0 ? 2 : 4);
                    if ((innerFlags & flag) == 0) continue;
                    float u = cx < 0 ? px + .5f : 63.5f - px;
                    float v = cy < 0 ? py + .5f : 63.5f - py;
                    if (u >= radius || v >= radius) continue;
                    float dx = radius - u, dy = radius - v;
                    closest = Mathf.Min(closest, radius - Mathf.Sqrt(dx * dx + dy * dy));
                }
                if (closest < 0f || closest >= width) continue;
                float t = 1f - closest / width;
                t = t * t * (3f - 2f * t);
                int ix = (bx - chunk.bounds.xMin) * 64 + px, iy = (by - chunk.bounds.yMin) * 64 + py;
                pixels[iy * w + ix] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(255f * intensity * t));
            }
        }
        chunk.texture.SetPixels32(pixels); chunk.texture.Apply();
        chunk.obj.SetActive(backgroundVisible);
        }
    }

    public void SetBackgroundVisible(bool visible)
    {
        if (backgroundVisible == visible) return;
        backgroundVisible = visible;
        foreach (var pair in shadowChunks) pair.Value.obj.SetActive(visible && showContactShadow && shadowWidthPixels > 0 && shadowIntensity > 0f);
    }

    private void Update()
    {
        if (ready && (previousShadow != showContactShadow || previousRound != roundCorners ||
            previousIntensity != shadowIntensity || previousWidth != shadowWidthPixels || previousRadius != cornerRadiusPixels || previousChunkSize != Mathf.Clamp(shadowChunkSize, 1, 32)))
            needsRefresh = true;
        if (ready && needsRefresh) Rebuild();
        else if (ready && dirtyBlocks.Count != 0) RebuildLocal();
    }

    private void RestoreSprites()
    {
        foreach (var visual in visuals.Values)
        {
            if (visual.renderer != null && visual.renderer.sprite == visual.copy) visual.renderer.sprite = visual.source;
            if (visual.copy != null) Destroy(visual.copy);
        }
        visuals.Clear();
    }

    private void ReleaseShadow()
    {
        foreach (var chunk in shadowChunks.Values)
        {
            if (chunk.obj != null) { chunk.obj.SetActive(false); Destroy(chunk.obj); }
            if (chunk.sprite != null) Destroy(chunk.sprite);
            if (chunk.texture != null) Destroy(chunk.texture);
        }
        shadowChunks.Clear();
    }

    public void Release() { ready = false; needsRefresh = false; dirtyBlocks.Clear(); dirtyCorners.Clear(); dirtyChunks.Clear(); RestoreSprites(); ReleaseInnerCorners(); ReleaseShadow(); }
    private void OnDestroy() { Release(); }
}
