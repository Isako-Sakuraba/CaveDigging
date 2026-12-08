using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

// Optional Play Mode benchmark. The regular preview stays unchanged when this is off.
public sealed class VoronoiPerformancePreview : MonoBehaviour
{
    public enum MapSize { Blocks16 = 16, Blocks64 = 64, Blocks128 = 128 }
    public bool runPerformancePreview;
    public MapSize mapSize = MapSize.Blocks16;
    public Vector2Int testBlock = new Vector2Int(15, 8);
    [Min(1)] public int batchCount = 32;

    private static readonly ProfilerMarker InitMarker = new ProfilerMarker("CaveBenchmark.Initialize");
    private static readonly ProfilerMarker ViewMarker = new ProfilerMarker("CaveBenchmark.UpdateView");
    private struct BlockView { public GameObject obj; public Sprite sprite; public Texture2D texture; public SpriteRenderer renderer; }
    private readonly Dictionary<Vector2Int, BlockView> blocks = new Dictionary<Vector2Int, BlockView>();
    private readonly Dictionary<Vector2Int, CaveContourEffects> effects = new Dictionary<Vector2Int, CaveContourEffects>();
    private readonly HashSet<Vector2Int> removed = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> desired = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> scratch = new List<Vector2Int>();
    private VoronoiPreview preview;
    private VoronoiBlockStreamer streamer;
    private Camera viewCamera;
    private Texture2D backgroundTexture;
    private Sprite backgroundSprite;
    private GameObject root;
    private int size;

    private void Awake()
    {
        if (!runPerformancePreview) return;
        preview = GetComponent<VoronoiPreview>();
        if (preview != null) preview.enabled = false;
    }

    private void Start()
    {
        if (!runPerformancePreview) return;
        using (InitMarker.Auto())
        {
            if (preview == null || preview.stone == null || preview.gold == null || preview.ruby == null || preview.caveBackground == null)
            { UnityEngine.Debug.LogError("Benchmark requires the VoronoiPreview presets.", this); enabled = false; return; }
            size = (int)mapSize;
            viewCamera = Camera.main;
            if (viewCamera == null) { UnityEngine.Debug.LogError("Benchmark needs a main camera.", this); enabled = false; return; }
            viewCamera.transform.position = new Vector3(size * .5f, size * .5f, -10f);
            root = new GameObject("Cave performance preview");
            root.transform.SetParent(transform, false);
            backgroundTexture = VoronoiGenerator.GenerateTileable(preview.caveBackground, preview.seed);
            backgroundSprite = Sprite.Create(backgroundTexture, new Rect(0, 0, backgroundTexture.width, backgroundTexture.height),
                new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);
            var background = new GameObject("Background");
            background.transform.SetParent(root.transform, false);
            background.transform.localPosition = new Vector3(size * .5f, size * .5f, 0);
            var renderer = background.AddComponent<SpriteRenderer>();
            renderer.sprite = backgroundSprite; renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = new Vector2(size, size); renderer.sortingOrder = -1;
            streamer = root.AddComponent<VoronoiBlockStreamer>();
            streamer.BlockReady += BlockReady;
            streamer.Initialize(viewCamera, preview.seed, SettingsAt);
            UpdateView();
        }
    }

    private bool IsSolid(Vector2Int p)
    {
        if (p.x < 0 || p.y < 0 || p.x >= size || p.y >= size || removed.Contains(p)) return false;
        int x = p.x % 16, y = p.y % 16;
        return !(x >= 4 && x <= 11 && y >= 4 && y <= 11);
    }

    private VoronoiSettings SettingsAt(Vector2Int p)
    {
        if (!IsSolid(p)) return null;
        uint h = unchecked((uint)p.x * 0x9E3779B9u ^ (uint)p.y * 0x85EBCA6Bu ^ (uint)preview.seed);
        h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15;
        int roll = (int)(h % 10);
        return roll < 2 ? preview.gold : roll < 4 ? preview.ruby : preview.stone;
    }

    private SpriteRenderer RendererAt(Vector2Int p)
    {
        return blocks.TryGetValue(p, out var block) ? block.renderer : null;
    }

    private void BlockReady(Vector2Int p, Texture2D texture)
    {
        if (!IsSolid(p) || blocks.ContainsKey(p))
        { streamer.ReleaseTexture(texture); return; }
        var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);
        var obj = new GameObject("Block " + p);
        obj.transform.SetParent(root.transform, false);
        obj.transform.localPosition = new Vector3(p.x + .5f, p.y + .5f, 0);
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite; renderer.sortingOrder = 1;
        blocks[p] = new BlockView { obj = obj, sprite = sprite, texture = texture, renderer = renderer };
        // A newly rendered interior block cannot change a contour or its corner color.
        bool nearEmpty = false;
        for (int dy = -1; dy <= 1 && !nearEmpty; dy++)
        for (int dx = -1; dx <= 1; dx++)
            if (!IsSolid(p + new Vector2Int(dx, dy))) { nearEmpty = true; break; }
        if (nearEmpty) MarkEffects(p);
    }

    private void MarkEffects(Vector2Int p)
    {
        foreach (var e in effects.Values) e.RefreshBlock(p);
    }

    private void Update()
    {
        if (root != null) UpdateView();
    }

    private void UpdateView()
    {
        using (ViewMarker.Auto())
        {
            Vector3 center = viewCamera.transform.position;
            float halfY = viewCamera.orthographicSize, halfX = halfY * viewCamera.aspect;
            int left = Mathf.Max(0, Mathf.FloorToInt(center.x - halfX) - 2);
            int right = Mathf.Min(size - 1, Mathf.FloorToInt(center.x + halfX) + 2);
            int bottom = Mathf.Max(0, Mathf.FloorToInt(center.y - halfY) - 2);
            int top = Mathf.Min(size - 1, Mathf.FloorToInt(center.y + halfY) + 2);
            desired.Clear();
            if (left <= right && bottom <= top)
            for (int cy = bottom / 16; cy <= top / 16; cy++)
            for (int cx = left / 16; cx <= right / 16; cx++)
            {
                var key = new Vector2Int(cx, cy); desired.Add(key);
                if (effects.ContainsKey(key)) continue;
                var obj = new GameObject("Contour chunk " + key);
                obj.transform.SetParent(root.transform, false);
                var e = obj.AddComponent<CaveContourEffects>();
                var source = GetComponent<CaveContourEffects>();
                if (source != null)
                {
                    e.showContactShadow = source.showContactShadow; e.shadowIntensity = source.shadowIntensity;
                    e.shadowWidthPixels = source.shadowWidthPixels; e.roundCorners = source.roundCorners;
                    e.cornerRadiusPixels = source.cornerRadiusPixels; e.shadowChunkSize = source.shadowChunkSize;
                }
                int x = cx * 16, y = cy * 16;
                e.Initialize(new RectInt(x, y, Mathf.Min(16, size - x), Mathf.Min(16, size - y)),
                    IsSolid, RendererAt, root.transform, Vector2.zero);
                effects.Add(key, e);
            }
            scratch.Clear();
            foreach (var pair in effects) if (!desired.Contains(pair.Key)) scratch.Add(pair.Key);
            foreach (var key in scratch) { var e = effects[key]; e.Release(); Destroy(e.gameObject); effects.Remove(key); }
            scratch.Clear();
            int retain = 6;
            foreach (var pair in blocks)
                if (pair.Key.x < left - retain || pair.Key.x > right + retain ||
                    pair.Key.y < bottom - retain || pair.Key.y > top + retain) scratch.Add(pair.Key);
            foreach (var p in scratch) RemoveView(p);
        }
    }

    private void RemoveView(Vector2Int p)
    {
        if (!blocks.TryGetValue(p, out var b)) return;
        b.obj.SetActive(false); b.renderer.sprite = null;
        Destroy(b.sprite); streamer.ReleaseTexture(b.texture); Destroy(b.obj);
        blocks.Remove(p);
        MarkEffects(p);
    }

    // Test controls are deliberately separate from game logic.
    [ContextMenu("Test: remove selected block")]
    public void RemoveSelectedBlock() { RemoveBlock(testBlock); }

    [ContextMenu("Test: remove block batch")]
    public void RemoveBatch()
    {
        for (int i = 0; i < Mathf.Max(1, batchCount); i++) RemoveBlock(testBlock + new Vector2Int(i, 0));
    }

    private void RemoveBlock(Vector2Int p)
    {
        if (root == null || !IsSolid(p)) return;
        removed.Add(p); RemoveView(p);
        streamer.Invalidate(p); MarkEffects(p);
    }

    [ContextMenu("Test: move camera 16 blocks right")]
    public void MoveCameraRight()
    {
        if (viewCamera != null) viewCamera.transform.position += new Vector3(16f, 0f, 0f);
    }

    [ContextMenu("Test: move camera 16 blocks left")]
    public void MoveCameraLeft()
    {
        if (viewCamera != null) viewCamera.transform.position -= new Vector3(16f, 0f, 0f);
    }

    private void OnDestroy()
    {
        if (streamer == null) return;
        streamer.BlockReady -= BlockReady;
        scratch.Clear(); foreach (var pair in blocks) scratch.Add(pair.Key);
        foreach (var p in scratch) RemoveView(p);
        foreach (var effect in effects.Values) if (effect != null) effect.Release();
        effects.Clear();
        if (root != null) { root.SetActive(false); Destroy(root); }
        if (backgroundSprite != null) Destroy(backgroundSprite);
        if (backgroundTexture != null) Destroy(backgroundTexture);
    }
}
