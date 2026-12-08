using UnityEngine;

namespace Game.Cave
{
    internal static class MarchingSquaresCases
    {
        // Corners 0–3 and edges 4–7 go counterclockwise from the bottom-left corner and bottom edge.
        internal static readonly Vector2[] Corners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };

        // Use the same direction for both cells sharing an edge so their interpolated points match.
        internal static readonly (int Start, int End)[] Edges = { (0, 1), (1, 2), (3, 2), (0, 3) };

        internal static readonly int[][] Polygons =
        {
            new int[0],
            new[] { 0, 4, 7 },
            new[] { 4, 1, 5 },
            new[] { 0, 1, 5, 7 },
            new[] { 5, 2, 6 },
            new[] { 0, 4, 5, 2, 6, 7 }, // Connected saddle
            new[] { 4, 1, 2, 6 },
            new[] { 0, 1, 2, 6, 7 },
            new[] { 7, 6, 3 },
            new[] { 0, 4, 6, 3 },
            new[] { 4, 1, 5, 6, 3, 7 }, // Connected saddle
            new[] { 0, 1, 5, 6, 3 },
            new[] { 7, 5, 2, 3 },
            new[] { 0, 4, 5, 2, 3 },
            new[] { 4, 1, 2, 3, 7 },
            new[] { 0, 1, 2, 3 }
        };
    }
}
