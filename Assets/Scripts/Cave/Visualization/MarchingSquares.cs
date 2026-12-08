using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Cave
{
    internal sealed class MarchingSquares
    {
        internal static readonly CaveMaterial[] Materials = (CaveMaterial[])Enum.GetValues(typeof(CaveMaterial));

        private readonly CavePoint[] _samples = new CavePoint[4];
        private readonly Vector2[] _positions = new Vector2[8];
        private readonly List<Vector2> _contour = new List<Vector2>(6);

        public List<Vector3>[] Vertices { get; } = Array.ConvertAll(Materials, _ => new List<Vector3>());
        public List<Vector2[]> CollisionPaths { get; } = new List<Vector2[]>();

        public void Build(CaveChunk chunk, int width, int height, float threshold)
        {
            foreach (List<Vector3> vertices in Vertices)
                vertices.Clear();
            CollisionPaths.Clear();

            int columns = Mathf.Min(chunk.Size, width - chunk.OriginX - 1);
            int rows = Mathf.Min(chunk.Size, height - chunk.OriginY - 1);
            for (int y = 0; y < rows; y++)
            {
                int fullRunStart = -1;
                for (int x = 0; x < columns; x++)
                {
                    int mask = ReadCell(chunk, x, y, threshold);
                    if (mask == 15)
                    {
                        if (fullRunStart < 0)
                            fullRunStart = x;
                    }
                    else if (fullRunStart >= 0)
                    {
                        AddSolidRun(fullRunStart, x, y);
                        fullRunStart = -1;
                    }

                    if (mask != 0)
                        BuildCell(x, y, mask, threshold);
                }

                if (fullRunStart >= 0)
                    AddSolidRun(fullRunStart, columns, y);
            }
        }

        private int ReadCell(CaveChunk chunk, int x, int y, float threshold)
        {
            _samples[0] = chunk[x, y];
            _samples[1] = chunk[x + 1, y];
            _samples[2] = chunk[x + 1, y + 1];
            _samples[3] = chunk[x, y + 1];

            int mask = 0;
            for (int corner = 0; corner < _samples.Length; corner++)
            {
                if (_samples[corner].Density >= threshold)
                    mask |= 1 << corner;
            }
            return mask;
        }

        private void BuildCell(int x, int y, int mask, float threshold)
        {
            var origin = new Vector2(x, y);
            for (int corner = 0; corner < _samples.Length; corner++)
                _positions[corner] = origin + MarchingSquaresCases.Corners[corner];

            for (int edge = 0; edge < MarchingSquaresCases.Edges.Length; edge++)
            {
                (int start, int end) = MarchingSquaresCases.Edges[edge];
                float first = _samples[start].Density;
                float second = _samples[end].Density;
                if ((first >= threshold) != (second >= threshold))
                    _positions[edge + 4] = Vector2.Lerp(_positions[start], _positions[end], (threshold - first) / (second - first));
            }

            float centerDensity = (_samples[0].Density + _samples[1].Density + _samples[2].Density + _samples[3].Density) * 0.25f;
            if ((mask == 5 || mask == 10) && centerDensity < threshold)
            {
                int firstCorner = mask == 5 ? 1 : 2;
                AddPolygon(MarchingSquaresCases.Polygons[firstCorner], true);
                AddPolygon(MarchingSquaresCases.Polygons[mask - firstCorner], true);
                return;
            }

            AddPolygon(MarchingSquaresCases.Polygons[mask], mask != 15);
        }

        private void AddPolygon(int[] polygon, bool addCollision)
        {
            int firstCorner = Array.Find(polygon, static index => index < 4);
            CaveMaterial material = _samples[firstCorner].Material;
            bool mixed = false;
            Vector2 center = Vector2.zero;
            _contour.Clear();
            foreach (int index in polygon)
            {
                Vector2 position = _positions[index];
                if (_contour.Count == 0 || !_contour[_contour.Count - 1].Equals(position))
                    _contour.Add(position);

                if (index < 4 && _samples[index].Material != material)
                    mixed = true;
            }

            if (_contour.Count > 1 && _contour[0].Equals(_contour[_contour.Count - 1]))
                _contour.RemoveAt(_contour.Count - 1);
            if (_contour.Count < 3 || !HasArea(_contour))
                return;

            if (addCollision)
                CollisionPaths.Add(_contour.ToArray());

            if (!mixed)
            {
                for (int i = 1; i < _contour.Count - 1; i++)
                    AddTriangle(_contour[0], _contour[i], _contour[i + 1], material);
                return;
            }

            foreach (Vector2 position in _contour)
                center += position;
            center /= _contour.Count;

            // Split the boundary edges so each solid corner can contribute to a mixed cell.
            for (int i = 0; i < _contour.Count; i++)
            {
                Vector2 start = _contour[i];
                Vector2 end = _contour[(i + 1) % _contour.Count];
                Vector2 middle = (start + end) * 0.5f;
                AddTriangle(center, start, middle, NearestMaterial(polygon, (center + start + middle) / 3f));
                AddTriangle(center, middle, end, NearestMaterial(polygon, (center + middle + end) / 3f));
            }
        }

        private CaveMaterial NearestMaterial(int[] polygon, Vector2 position)
        {
            float nearest = float.PositiveInfinity;
            CaveMaterial material = CaveMaterial.Stone;
            foreach (int index in polygon)
            {
                if (index >= 4)
                    continue;

                float distance = (_positions[index] - position).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    material = _samples[index].Material;
                }
            }
            return material;
        }

        private void AddTriangle(Vector2 first, Vector2 second, Vector2 third, CaveMaterial material)
        {
            if (Cross(second - first, third - first) <= 0f)
                return;

            List<Vector3> vertices = Vertices[(int)material];
            vertices.Add(first);
            vertices.Add(third);
            vertices.Add(second);
        }

        private void AddSolidRun(int start, int end, int y)
        {
            CollisionPaths.Add(new[]
            {
                new Vector2(start, y), new Vector2(end, y),
                new Vector2(end, y + 1), new Vector2(start, y + 1)
            });
        }

        private static bool HasArea(List<Vector2> polygon)
        {
            for (int i = 1; i < polygon.Count - 1; i++)
            {
                if (Cross(polygon[i] - polygon[0], polygon[i + 1] - polygon[0]) > 0f)
                    return true;
            }
            return false;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
