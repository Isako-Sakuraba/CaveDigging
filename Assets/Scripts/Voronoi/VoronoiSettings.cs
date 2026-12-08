using UnityEngine;

[CreateAssetMenu(menuName = "Voronoi/Settings")]
public class VoronoiSettings : ScriptableObject
{
    [Min(1)] public int resolution = 512; // Used by GenerateTileable.
    [Header("Tileable large-scale structure")]
    [Range(0f, 1f)] public float largePatternStrength = 0f;
    [Min(1)] public int largePatternScale = 3;
    [Range(0f, 1f)] public float largePatternContrast = 0.35f;
    [Range(0f, 1f)] public float stoneDetailStrength = 1f;
    public Color baseColor = new Color32(125, 125, 128, 255);
    public Color secondaryColor = new Color32(100, 100, 103, 255);
    [Min(1)] public float cellDensity = 17f;
    [Range(0f, 1f)] public float colorVariation = 0.05f;
    [Range(0f, 1f)] public float borderStrength = 0.2f;
    [Min(0f)] public float borderWidth = 4f;
    [Range(0f, 1f)] public float oreAmount = 0.25f;
    [Min(0f)] public float oreInset = 3.6f;
    [Min(1)] public int oreEdgePadding = 4;
    public Color oreColor = new Color32(220, 179, 68, 255);
}
