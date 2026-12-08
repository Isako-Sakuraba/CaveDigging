using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Random = System.Random;

namespace Game.Cave
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CaveDigging.Cave")]
    public sealed class CellularAutomataGenerator : Generator
    {
        [SerializeField, Range(0f, 1f)] private float _rockPercentage = 0.55f;
        [SerializeField, Range(0, 60)] private int _generations = 5;
        [SerializeField, Range(1, 8)] private int _rockRadius = 2;
        [SerializeField, Min(1)] private int _rockThreshold = 13;
        [SerializeField] private bool _invert = false;

        public float RockPercentage => Mathf.Clamp01(_rockPercentage);
        public int Generations => Mathf.Clamp(_generations, 0, 60);
        public int RockRadius => Mathf.Clamp(_rockRadius, 1, 8);
        public int RockThreshold => Mathf.Clamp(_rockThreshold, 1, 4 * RockRadius * (RockRadius + 1));
        public bool Invert => _invert;

        /// <summary>Fills the grid at random and runs the cellular automaton.</summary>
        public override void Generate(CavePoint[,] points, Random random)
        {
            int width = points.GetLength(0);
            int height = points.GetLength(1);
            float rockPercentage = RockPercentage;

            // Each cell starts as rock with the configured probability
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                points[x, y] = new CavePoint
                {
                    Material = CaveMaterial.Stone,
                    Density = random.NextDouble() < rockPercentage ? 1f : 0f
                };
            }

            int generations = Generations;
            if (generations == 0)
                return;

            // Reuse the same snapshot buffer for every pass
            var oldRock = new bool[width, height];
            for (int i = 0; i < generations; i++)
                Simulate(points, oldRock);

            if (_invert)
                InvertPoints(points);
        }

        /// <summary>Swaps solid rock and empty space.</summary>
        private void InvertPoints(CavePoint[,] points)
        {
            int width = points.GetLength(0);
            int height = points.GetLength(1);

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    points[x, y].Density = 1f - points[x, y].Density;
        }

        /// <summary>Runs one cellular automaton pass.</summary>
        public void Simulate(CavePoint[,] points)
        {
            Simulate(points, new bool[points.GetLength(0), points.GetLength(1)]);
        }

        /// <summary>Updates each cell using the rock count from the previous pass.</summary>
        private void Simulate(CavePoint[,] points, bool[,] oldRock)
        {
            int width = points.GetLength(0);
            int height = points.GetLength(1);
            int radius = RockRadius;
            int threshold = RockThreshold;

            // Copy the old state so every cell reads from the same pass
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                oldRock[x, y] = points[x, y].Density >= 0.5f;

            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Subtract the center cell because the loop includes it
                int count = oldRock[x, y] ? -1 : 0;
                // Only count neighbors inside the grid
                int lastX = Mathf.Min(x + radius, width - 1);
                int lastY = Mathf.Min(y + radius, height - 1);

                for (int neighborY = Mathf.Max(0, y - radius); neighborY <= lastY; neighborY++)
                for (int neighborX = Mathf.Max(0, x - radius); neighborX <= lastX; neighborX++)
                {
                    if (oldRock[neighborX, neighborY])
                        count++;
                }

                // The cell becomes rock if enough of its neighbors were rock
                points[x, y].Density = count >= threshold ? 1f : 0f;
            }
        }
    }
}
