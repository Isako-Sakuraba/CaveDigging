using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Random = System.Random;

namespace Game.Cave
{
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CaveDigging.Cave")]
    public sealed class BorderGenerator : Generator
    {
        [SerializeField] private CaveMaterial _material = CaveMaterial.Bedrock;
        [SerializeField, Range(1, 8)] private int _thickness = 1;

        public CaveMaterial Material => _material;
        public int Thickness => Mathf.Clamp(_thickness, 1, 8);

        /// <summary>Fills the edges of the grid with a solid border.</summary>
        public override void Generate(CavePoint[,] points, Random random)
        {
            int width = points.GetLength(0);
            int height = points.GetLength(1);
            int thickness = Thickness;
            var border = new CavePoint { Material = Material, Density = 1f };

            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x < thickness || x >= width - thickness || y < thickness || y >= height - thickness)
                    points[x, y] = border;
            }
        }
    }
}
