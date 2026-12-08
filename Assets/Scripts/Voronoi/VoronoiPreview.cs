using System;
using System.Collections.Generic;
using UnityEngine;

public class VoronoiPreview : MonoBehaviour
{
    public VoronoiSettings stone;
    public VoronoiSettings gold;
    public VoronoiSettings ruby;
    public VoronoiSettings caveBackground;
    public bool showBackground = true;
    public int seed = 12345;
    public bool showGrid;

    private readonly List<Texture2D> textures = new List<Texture2D>();
    private readonly List<Sprite> sprites = new List<Sprite>();
    private GameObject display, grid, backgrounds;
    private Material gridMaterial;
    private CaveContourEffects contourEffects;
    private readonly Dictionary<Vector2Int, SpriteRenderer> caveBlocks = new Dictionary<Vector2Int, SpriteRenderer>();

    private void Start() { contourEffects = GetComponent<CaveContourEffects>(); Regenerate(); }
    private void Update() { if (grid != null && grid.activeSelf != showGrid) grid.SetActive(showGrid); if (backgrounds != null && backgrounds.activeSelf != showBackground) backgrounds.SetActive(showBackground); if (contourEffects != null) contourEffects.SetBackgroundVisible(showBackground); }

    [ContextMenu("Regenerate with current seed")]
    public void Regenerate()
    {
        if (!Application.isPlaying) return;
        if (stone == null || gold == null || ruby == null || caveBackground == null)
        {
            Debug.LogError("Assign Stone, Gold, Ruby and Cave Background settings to Voronoi Preview.", this);
            return;
        }
        Clear();
        display = new GameObject("Generated preview"); display.transform.SetParent(transform, false);
        grid = new GameObject("Block grid"); grid.transform.SetParent(display.transform, false);
        gridMaterial = new Material(Shader.Find("Sprites/Default"));
        backgrounds = new GameObject("Background previews");
        backgrounds.transform.SetParent(display.transform, false);
        Texture2D backgroundTexture = VoronoiGenerator.GenerateTileable(caveBackground, seed);
        textures.Add(backgroundTexture);
        Sprite backgroundSprite = Sprite.Create(backgroundTexture, new Rect(0, 0, backgroundTexture.width, backgroundTexture.height),
            new Vector2(.5f, .5f), backgroundTexture.width / 8f, 0, SpriteMeshType.FullRect);
        sprites.Add(backgroundSprite);
        for (int panel = 0; panel < 2; panel++)
        for (int y = 0; y < 2; y++)
        for (int x = 0; x < 2; x++)
        {
            var tile = new GameObject("Background tile");
            tile.transform.SetParent(backgrounds.transform, false);
            tile.transform.localPosition = new Vector3((panel == 0 ? -9f : 9f) + (x == 0 ? -4f : 4f), y == 0 ? -4f : 4f, 0);
            var renderer = tile.AddComponent<SpriteRenderer>();
            renderer.sprite = backgroundSprite;
            renderer.sortingOrder = -1;
        }
        backgrounds.SetActive(showBackground);
        // Fixed layout makes empty areas and ore placement easy to compare between seeds.
        var random = new System.Random(unchecked(seed ^ 0x54f3a12));
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            float nx = (x - 7.5f) / 6f, ny = (y - 7.5f) / 4.5f;
            if (nx * nx + ny * ny < 1f) continue;
            int roll = random.Next(10);
            caveBlocks.Add(new Vector2Int(x, y), Put(roll < 2 ? gold : roll < 4 ? ruby : stone,
                new Vector2Int(x - 8, y - 8), new Vector2(x + 1.5f, y - 7.5f)));
        }
        if (contourEffects != null)
        {
            contourEffects.SetBackgroundVisible(showBackground);
            contourEffects.Initialize(new RectInt(0, 0, 16, 16),
                p => p.x < 0 || p.y < 0 || p.x >= 16 || p.y >= 16 || caveBlocks.ContainsKey(p),
                p => caveBlocks.TryGetValue(p, out var renderer) ? renderer : null,
                display.transform, new Vector2(1f, -8f));
        }
        // Separate samples retain the current foreground for comparison with the two panels.
        Put(stone, new Vector2Int(0, 0), new Vector2(-1.4f, 9.5f));
        Put(gold, new Vector2Int(1, 0), new Vector2(0f, 9.5f));
        Put(ruby, new Vector2Int(2, 0), new Vector2(1.4f, 9.5f));
        grid.SetActive(showGrid);
    }

    [ContextMenu("Regenerate with random seed")]
    public void RegenerateRandomSeed() { seed = BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0); Regenerate(); }

    private SpriteRenderer Put(VoronoiSettings settings, Vector2Int coordinates, Vector2 position)
    {
        Texture2D texture = VoronoiGenerator.Generate(settings, seed, coordinates);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), texture.width, 0, SpriteMeshType.FullRect);
        textures.Add(texture); sprites.Add(sprite);
        var block = new GameObject(settings.name + " " + coordinates);
        block.transform.SetParent(display.transform, false); block.transform.localPosition = position;
        var blockRenderer = block.AddComponent<SpriteRenderer>();
        blockRenderer.sprite = sprite; blockRenderer.sortingOrder = 1;
        var lines = new GameObject("Grid lines").AddComponent<LineRenderer>();
        lines.transform.SetParent(grid.transform, false); lines.transform.localPosition = new Vector3(position.x, position.y, -.02f);
        lines.useWorldSpace = false; lines.loop = true; lines.positionCount = 4; lines.startWidth = lines.endWidth = .05f;
        lines.sharedMaterial = gridMaterial; lines.startColor = lines.endColor = new Color(1f, 1f, 1f, .65f); lines.sortingOrder = 2;
        lines.SetPositions(new[] { new Vector3(-.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(.5f, -.5f, 0) });
        return blockRenderer;
    }

    private void Clear()
    {
        if (contourEffects != null) contourEffects.Release();
        caveBlocks.Clear();
        if (display != null) { display.SetActive(false); Destroy(display); display = null; grid = null; backgrounds = null; }
        foreach (var sprite in sprites) if (sprite != null) Destroy(sprite);
        foreach (var texture in textures) if (texture != null) Destroy(texture);
        sprites.Clear(); textures.Clear();
        if (gridMaterial != null) Destroy(gridMaterial);
    }
    private void OnDestroy() { Clear(); }
}
