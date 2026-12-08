using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Random = System.Random;

namespace Game.Cave
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CaveDigging.Cave")]
    public sealed class OreClusterGenerator : Generator
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up
        };

        [SerializeField] private CaveMaterial _material = CaveMaterial.Gold;
        [SerializeField, Range(1, 12)] private int _clusterCount = 3;
        [SerializeField, Range(1, 8)] private int _clusterRadius = 2;
        [SerializeField, Range(0f, 1f)] private float _airThreshold = 0.5f;
        [SerializeField] private bool _generateNests;

        public CaveMaterial Material => _material;
        public int ClusterCount => Mathf.Clamp(_clusterCount, 1, 12);
        public int ClusterRadius => Mathf.Clamp(_clusterRadius, 1, 8);
        public float AirThreshold => Mathf.Clamp01(_airThreshold);

        /// <summary>Creates a generator with the default ore settings.</summary>
        public OreClusterGenerator()
        {
        }

        /// <summary>Creates a generator for the given ore type.</summary>
        public OreClusterGenerator(CaveMaterial material)
        {
            _material = material;
        }

        /// <summary>Places ore clusters without reserving a border.</summary>
        public override void Generate(CavePoint[,] points, Random random)
        {
            Generate(points, random, 0);
        }

        /// <summary>Places ore clusters inside the border and can report nest candidates.</summary>
        internal void Generate(CavePoint[,] points, Random random, int borderThickness,
            Action<Vector2Int, CaveMaterial> addNestCandidate = null)
        {
            var interior = new RectInt(borderThickness, borderThickness,
                Mathf.Max(0, points.GetLength(0) - 2 * borderThickness),
                Mathf.Max(0, points.GetLength(1) - 2 * borderThickness));
            if (Material == CaveMaterial.Stone || interior.width == 0 || interior.height == 0)
                return;

            // Start clusters in solid stone next to open air
            var centers = new List<Vector2Int>();
            foreach (Vector2Int position in interior.allPositionsWithin)
            {
                if (IsSolidStone(points[position.x, position.y]) && TouchesAir(points, interior, position))
                    centers.Add(position);
            }

            var footprint = new List<Vector2Int>();
            int placed = 0;
            for (int i = 0; i < centers.Count && placed < ClusterCount; i++)
            {
                // Pick from the remaining centers without trying the same one twice
                int selected = random.Next(i, centers.Count);
                (centers[i], centers[selected]) = (centers[selected], centers[i]);
                Vector2Int center = centers[i];

                if (!IsSolidStone(points[center.x, center.y]))
                    continue;

                if (!TryGrowCluster(points, interior, center, footprint))
                    continue;

                if (_generateNests)
                    addNestCandidate?.Invoke(center, Material);

                foreach (Vector2Int position in footprint)
                    points[position.x, position.y].Material = Material;

                placed++;
            }
        }

        /// <summary>Checks whether a point has an air neighbor inside the cave.</summary>
        private bool TouchesAir(CavePoint[,] points, RectInt interior, Vector2Int position)
        {
            foreach (Vector2Int direction in Directions)
            {
                Vector2Int neighbor = position + direction;
                if (interior.Contains(neighbor) && points[neighbor.x, neighbor.y].Density < AirThreshold)
                    return true;
            }

            return false;
        }

        /// <summary>Grows a connected cluster and rejects it if it touches existing ore.</summary>
        private bool TryGrowCluster(CavePoint[,] points, RectInt interior, Vector2Int center,
            List<Vector2Int> footprint)
        {
            int radiusSquared = ClusterRadius * ClusterRadius;
            footprint.Clear();
            footprint.Add(center);

            // Check each new point in the order it was added
            for (int i = 0; i < footprint.Count; i++)
            {
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = footprint[i] + direction;
                    if (!interior.Contains(neighbor))
                        continue;

                    CavePoint point = points[neighbor.x, neighbor.y];
                    if (point.Material == CaveMaterial.Gold || point.Material == CaveMaterial.Ruby)
                        return false;

                    if ((neighbor - center).sqrMagnitude <= radiusSquared &&
                        IsSolidStone(point) && !footprint.Contains(neighbor))
                    {
                        footprint.Add(neighbor);
                    }
                }
            }

            return true;
        }

        /// <summary>Checks whether a point is solid stone.</summary>
        private bool IsSolidStone(CavePoint point)
        {
            return point.Material == CaveMaterial.Stone && point.Density >= AirThreshold;
        }
    }
}
