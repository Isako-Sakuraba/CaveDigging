using System;
using UnityEngine;
using Unity.Profiling;

public static class VoronoiGenerator
{
    private static readonly ProfilerMarker BlockMarker = new ProfilerMarker("Voronoi.GenerateBlock");
    private static readonly ProfilerMarker BackgroundMarker = new ProfilerMarker("Voronoi.GenerateTileable");
    [ThreadStatic] private static Color32[] blockPixels;
    [ThreadStatic] private static int[] blockOwners;
    [ThreadStatic] private static float[] blockGaps;
    private struct Cell
    {
        public double x, y;
        public Color color;
        public float oreRoll;
        public bool touchesPadding;
    }

    /// <summary>Hashes the grid coordinates, seed, and channel.</summary>
    private static uint Hash(long x, long y, int seed, uint channel)
    {
        unchecked
        {
            ulong h = (ulong)x * 0x9E3779B185EBCA87UL ^ (ulong)y * 0xC2B2AE3D27D4EB4FUL ^ (uint)seed ^ channel * 0x165667B1UL;
            h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL; h ^= h >> 31;
            return (uint)(h >> 32);
        }
    }
    /// <summary>Turns a hash into a random value from zero up to one.</summary>
    private static float Unit(long x, long y, int seed, uint channel) { return (Hash(x, y, seed, channel) >> 8) * (1f / 16777216f); }


    /// <summary>Generates a Voronoi texture for one cave block.</summary>
    public static Texture2D Generate(VoronoiSettings settings, int seed, Vector2Int blockPosition)
    {
        using var sample = BlockMarker.Auto();
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        const int size = 64;
        double spacing = size / Math.Sqrt(Math.Max(1f, settings.cellDensity));
        double startX = (double)blockPosition.x * size, startY = (double)blockPosition.y * size;
        long minX = (long)Math.Floor((startX + 0.5) / spacing) - 2, minY = (long)Math.Floor((startY + 0.5) / spacing) - 2;
        long maxX = (long)Math.Floor((startX + size - 0.5) / spacing) + 2;
        long maxY = (long)Math.Floor((startY + size - 0.5) / spacing) + 2;
        int width = checked((int)(maxX - minX + 1)), height = checked((int)(maxY - minY + 1));
        // Use world grid coordinates so neighboring blocks share the same cell layout
        var cells = new Cell[width * height];
        for (int gy = 0; gy < height; gy++)
        for (int gx = 0; gx < width; gx++)
        {
            long cx = minX + gx, cy = minY + gy;
            float blend = Unit(cx, cy, seed, 2), variation = (Unit(cx, cy, seed, 3) * 2f - 1f) * Mathf.Clamp01(settings.colorVariation);
            Color color = Color.Lerp(settings.baseColor, settings.secondaryColor, blend);
            color = new Color(Mathf.Clamp01(color.r + variation), Mathf.Clamp01(color.g + variation), Mathf.Clamp01(color.b + variation), 1f);
            cells[gy * width + gx] = new Cell { x = (cx + (double)Unit(cx, cy, seed, 0)) * spacing, y = (cy + (double)Unit(cx, cy, seed, 1)) * spacing, color = color, oreRoll = Unit(cx, cy, seed, 4) };
        }

        int padding = Mathf.Max(1, settings.oreEdgePadding);
        var pixels = blockPixels ?? (blockPixels = new Color32[size * size]);
        var owners = blockOwners ?? (blockOwners = new int[size * size]);
        var gaps = blockGaps ?? (blockGaps = new float[size * size]);
        int fallbackPixel = -1; float fallbackGap = -1f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            double px = startX + x + 0.5, py = startY + y + 0.5;
            int gridX = (int)((long)Math.Floor(px / spacing) - minX), gridY = (int)((long)Math.Floor(py / spacing) - minY);
            double first = double.MaxValue, second = double.MaxValue; int nearest = 0;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int index = (gridY + dy) * width + gridX + dx;
                double sx = px - cells[index].x, sy = py - cells[index].y, distance = sx * sx + sy * sy;
                if (distance < first) { second = first; first = distance; nearest = index; }
                else if (distance < second) second = distance;
            }
            int p = y * size + x;
            // The two closest distances are nearly equal at a cell border
            float gap = (float)(Math.Sqrt(second) - Math.Sqrt(first));
            owners[p] = nearest; gaps[p] = gap;
            bool safe = x >= padding && y >= padding && x < size - padding && y < size - padding;
            if (!safe) cells[nearest].touchesPadding = true;
            else if (gap > fallbackGap) { fallbackGap = gap; fallbackPixel = p; }
            float border = settings.borderWidth > 0f ? 1f - Mathf.Clamp01(gap / settings.borderWidth) : 0f;
            Color color = cells[nearest].color * (1f - border * Mathf.Clamp01(settings.borderStrength)); color.a = 1f;
            pixels[p] = color;
        }

        // Keep ore away from the edges of the block
        if (settings.oreAmount > 0f && fallbackPixel >= 0)
        {
            int bestCell = -1; float bestGap = -1f; bool selected = false;
            float inset = Mathf.Max(0f, settings.oreInset);
            for (int p = 0; p < pixels.Length; p++)
            {
                int c = owners[p];
                if (cells[c].touchesPadding || gaps[p] <= inset) continue;
                if (gaps[p] > bestGap) { bestGap = gaps[p]; bestCell = c; }
                if (cells[c].oreRoll < Mathf.Clamp01(settings.oreAmount)) selected = true;
            }
            Color32 ore = settings.oreColor;
            ore.a = 255;
            if (bestCell >= 0)
            {
                for (int p = 0; p < pixels.Length; p++)
                {
                    int c = owners[p];
                    if (!cells[c].touchesPadding && gaps[p] > inset && (selected ? cells[c].oreRoll < Mathf.Clamp01(settings.oreAmount) : c == bestCell)) pixels[p] = ore;
                }
            }
            else if (fallbackGap > inset)
            {
                int fx = fallbackPixel % size, fy = fallbackPixel / size, owner = owners[fallbackPixel];
                int radius = Mathf.Max(0, Mathf.Min(2, Mathf.Min(Mathf.Min(fx - padding, size - padding - 1 - fx), Mathf.Min(fy - padding, size - padding - 1 - fy))));
                for (int y = fy - radius; y <= fy + radius; y++)
                for (int x = fx - radius; x <= fx + radius; x++)
                {
                    int p = y * size + x;
                    if ((x - fx) * (x - fx) + (y - fy) * (y - fy) <= radius * radius && owners[p] == owner && gaps[p] > inset) pixels[p] = ore;
                }
            }
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Voronoi " + blockPosition, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels); texture.Apply();
        return texture;
    }

    /// <summary>Samples smooth noise that wraps at the texture boundaries.</summary>
    private static float LargePattern(float x, float y, int scale, int seed)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float tx = x - ix, ty = y - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int x0 = ix % scale, y0 = iy % scale;
        int x1 = (x0 + 1) % scale, y1 = (y0 + 1) % scale;
        float a = Mathf.Lerp(Unit(x0, y0, seed, 10), Unit(x1, y0, seed, 10), tx);
        float b = Mathf.Lerp(Unit(x0, y1, seed, 10), Unit(x1, y1, seed, 10), tx);
        return Mathf.Lerp(a, b, ty);
    }

    /// <summary>Generates a Voronoi texture that repeats without seams.</summary>
    public static Texture2D GenerateTileable(VoronoiSettings settings, int seed)
    {
        using var sample = BackgroundMarker.Auto();
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        int size = Mathf.Max(1, settings.resolution);
        // Cell density is the approximate number of cells in the whole texture
        int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(1f, settings.cellDensity))));
        double spacing = (double)size / count;
        var cells = new Cell[count * count];
        for (int y = 0; y < count; y++)
        for (int x = 0; x < count; x++)
        {
            float blend = Unit(x, y, seed, 2);
            float variation = (Unit(x, y, seed, 3) * 2f - 1f) * Mathf.Clamp01(settings.colorVariation);
            Color c = Color.Lerp(settings.baseColor, settings.secondaryColor, blend);
            cells[y * count + x] = new Cell {
                x = (x + (double)Unit(x, y, seed, 0)) * spacing,
                y = (y + (double)Unit(x, y, seed, 1)) * spacing,
                color = new Color(Mathf.Clamp01(c.r + variation), Mathf.Clamp01(c.g + variation), Mathf.Clamp01(c.b + variation), 1f),
                oreRoll = Unit(x, y, seed, 4)
            };
        }
        var pixels = new Color32[size * size];
        int largeScale = Mathf.Max(1, settings.largePatternScale);
        float patternAmount = Mathf.Clamp01(settings.largePatternStrength) * Mathf.Clamp01(settings.largePatternContrast);
        float detailAmount = Mathf.Clamp01(settings.stoneDetailStrength);
        Color middle = Color.Lerp(settings.baseColor, settings.secondaryColor, .5f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            double px = x + .5, py = y + .5;
            int gx = (int)(px / spacing), gy = (int)(py / spacing);
            double first = double.MaxValue, second = double.MaxValue;
            int nearest = 0;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int ux = gx + dx, uy = gy + dy;
                // Wrap cell indices to sample the same pattern past either edge
                int cx = ((ux % count) + count) % count, cy = ((uy % count) + count) % count;
                Cell cell = cells[cy * count + cx];
                double sx = px - (cell.x + (ux - cx) * spacing);
                double sy = py - (cell.y + (uy - cy) * spacing);
                double distance = sx * sx + sy * sy;
                if (distance < first) { second = first; first = distance; nearest = cy * count + cx; }
                else if (distance < second) second = distance;
            }
            float gap = (float)(Math.Sqrt(second) - Math.Sqrt(first));
            float border = settings.borderWidth > 0f ? 1f - Mathf.Clamp01(gap / settings.borderWidth) : 0f;
            Color detail = cells[nearest].color * (1f - border * Mathf.Clamp01(settings.borderStrength));
            Color color = Color.Lerp(middle, detail, detailAmount);
            if (patternAmount > 0f)
            {
                float large = LargePattern((float)(px / size * largeScale), (float)(py / size * largeScale), largeScale, seed);
                color *= 1f + (large - .5f) * 2f * patternAmount;
            }
            if (settings.oreAmount > 0f && cells[nearest].oreRoll < Mathf.Clamp01(settings.oreAmount) && gap > Mathf.Max(0f, settings.oreInset))
                color = settings.oreColor;
            color.a = 1f;
            pixels[y * size + x] = color;
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            name = "Tileable Voronoi", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
        };
        texture.SetPixels32(pixels); texture.Apply();
        return texture;
    }
}
