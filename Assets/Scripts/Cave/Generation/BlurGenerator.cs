using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Random = System.Random;

namespace Game.Cave
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CaveDigging.Cave")]
    public sealed class BlurGenerator : Generator
    {
        private const float DefaultEdgeWeight = 0.1f;

        [SerializeField, Range(1, 10)] private int _blurRadius = 2;
        [SerializeField, Range(0f, 1f)] private float _blurStrength = 0.5f;
        [SerializeField] private AnimationCurve _blurShape = AnimationCurve.Linear(0f, 1f, 1f, DefaultEdgeWeight);

        public int BlurRadius => Mathf.Clamp(_blurRadius, 1, 10);
        public float BlurStrength => Mathf.Clamp01(_blurStrength);
        public AnimationCurve BlurShape => _blurShape;

        /// <summary>Smooths cave density with a weighted average of nearby points.</summary>
        public override void Generate(CavePoint[,] points, Random random)
        {
            float strength = BlurStrength;
            if (strength == 0f)
                return;

            int width = points.GetLength(0);
            int height = points.GetLength(1);
            int radius = BlurRadius;
            float[,] weights = BuildWeights(radius);
            var oldDensity = new float[width, height];
            // Read from a copy so freshly blurred points do not affect their neighbors

            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                oldDensity[x, y] = points[x, y].Density;

            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float weightedDensity = 0f;
                float totalWeight = 0f;
                int lastX = Mathf.Min(x + radius, width - 1);
                int lastY = Mathf.Min(y + radius, height - 1);

                for (int neighborY = Mathf.Max(0, y - radius); neighborY <= lastY; neighborY++)
                for (int neighborX = Mathf.Max(0, x - radius); neighborX <= lastX; neighborX++)
                {
                    float weight = weights[neighborX - x + radius, neighborY - y + radius];
                    weightedDensity += oldDensity[neighborX, neighborY] * weight;
                    totalWeight += weight;
                }

                if (totalWeight > 0f)
                    points[x, y].Density = Mathf.Lerp(oldDensity[x, y], weightedDensity / totalWeight, strength);
            }
        }

        /// <summary>Builds a circular set of weights from the blur curve.</summary>
        private float[,] BuildWeights(int radius)
        {
            int diameter = 2 * radius + 1;
            var weights = new float[diameter, diameter];

            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                float distance = Mathf.Sqrt(x * x + y * y) / radius;
                if (distance <= 1f)
                {
                    float weight = BlurShape?.Evaluate(distance) ?? Mathf.Lerp(1f, DefaultEdgeWeight, distance);
                    weights[x + radius, y + radius] = Mathf.Max(0f, weight);
                }
            }

            return weights;
        }
    }
}
