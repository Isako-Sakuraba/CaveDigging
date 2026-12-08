using System.Collections.Generic;
using UnityEngine;

namespace Game.Cave
{
    [RequireComponent(typeof(PolygonCollider2D))]
    public sealed class CaveMesh : MonoBehaviour
    {
        private const float TextureWorldSize = 16f;
        private readonly MarchingSquares _geometry = new MarchingSquares();
        private readonly List<CaveChunk> _sampledChunks = new List<CaveChunk>(4);
        private readonly List<int> _indices = new List<int>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly Mesh[] _meshes = new Mesh[MarchingSquares.Materials.Length];
        private readonly MeshRenderer[] _renderers = new MeshRenderer[MarchingSquares.Materials.Length];

        private CaveChunk _chunk;
        private CaveChunkManager _manager;
        private PolygonCollider2D _collider;
        private IReadOnlyDictionary<CaveMaterial, Material> _materials;
        private bool _dirty;

        public CaveChunk Chunk => _chunk;

        public Vector3 ChunkToWorld(Vector2 localPoint) => transform.TransformPoint(localPoint);
        public Vector2 WorldToChunk(Vector3 worldPoint) => transform.InverseTransformPoint(worldPoint);

        public Vector3 PointToWorld(Vector2Int localPoint) => ChunkToWorld(localPoint);
        public Vector2Int WorldToPoint(Vector3 worldPoint) => Vector2Int.RoundToInt(WorldToChunk(worldPoint));

        internal void Bind(CaveChunk chunk, CaveChunkManager manager, IReadOnlyDictionary<CaveMaterial, Material> materials)
        {
            _chunk = chunk;
            _manager = manager;
            _materials = materials;
            _collider = GetComponent<PolygonCollider2D>();
            _collider.pathCount = 0;
            _collider.compositeOperation = Collider2D.CompositeOperation.Merge;

            // Cells owned by this chunk can use a sample from the right, top, or diagonal chunk.
            int lastColumn = chunk.OriginX + chunk.Size < manager.SourceWidth ? chunk.Column + 1 : chunk.Column;
            int lastRow = chunk.OriginY + chunk.Size < manager.SourceHeight ? chunk.Row + 1 : chunk.Row;
            for (int row = chunk.Row; row <= lastRow; row++)
            for (int column = chunk.Column; column <= lastColumn; column++)
            {
                CaveChunk sampled = manager.GetChunk(column, row);
                sampled.Changed += MarkDirty;
                _sampledChunks.Add(sampled);
            }
            MarkDirty();
        }

        internal bool RebuildIfNeeded(float threshold)
        {
            if (!_dirty)
                return false;

            _dirty = false;
            _geometry.Build(_chunk, _manager.SourceWidth, _manager.SourceHeight, threshold);
            for (int i = 0; i < _meshes.Length; i++)
                UpdateMesh(i, _geometry.Vertices[i]);

            _collider.pathCount = _geometry.CollisionPaths.Count;
            for (int i = 0; i < _geometry.CollisionPaths.Count; i++)
                _collider.SetPath(i, _geometry.CollisionPaths[i]);

            return true;
        }

        internal void MarkDirty() => _dirty = true;

        private void UpdateMesh(int index, List<Vector3> vertices)
        {
            if (vertices.Count > 0 && _meshes[index] == null)
                CreateMesh(index);
            if (_meshes[index] == null)
                return;

            Mesh mesh = _meshes[index];
            mesh.Clear();
            _renderers[index].enabled = vertices.Count > 0;
            if (vertices.Count == 0)
                return;

            _indices.Clear();
            for (int i = 0; i < vertices.Count; i++)
                _indices.Add(i);

            mesh.SetVertices(vertices);
            SetWorldUvs(mesh, vertices, transform.localToWorldMatrix);
            mesh.SetTriangles(_indices, 0);
        }

        internal void RefreshWorldUvs()
        {
            Matrix4x4 localToWorld = transform.localToWorldMatrix;
            for (int i = 0; i < _meshes.Length; i++)
            {
                if (_meshes[i] != null && _geometry.Vertices[i].Count > 0)
                    SetWorldUvs(_meshes[i], _geometry.Vertices[i], localToWorld);
            }
        }

        private void SetWorldUvs(Mesh mesh, List<Vector3> vertices, Matrix4x4 localToWorld)
        {
            _uvs.Clear();
            foreach (Vector3 vertex in vertices)
            {
                Vector3 world = localToWorld.MultiplyPoint3x4(vertex);
                _uvs.Add(new Vector2(world.x, world.y) / TextureWorldSize);
            }
            mesh.SetUVs(0, _uvs);
        }

        private void CreateMesh(int index)
        {
            CaveMaterial material = MarchingSquares.Materials[index];
            string materialName = material.ToString();
            var child = new GameObject(materialName);
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);

            var mesh = new Mesh { name = materialName };
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _materials[material];
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            _meshes[index] = mesh;
            _renderers[index] = renderer;
        }

        private void OnDestroy()
        {
            foreach (CaveChunk sampled in _sampledChunks)
                sampled.Changed -= MarkDirty;
            foreach (Mesh mesh in _meshes)
            {
                if (mesh != null)
                    Destroy(mesh);
            }
        }
    }
}
