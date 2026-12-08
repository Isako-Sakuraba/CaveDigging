using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Cave
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CompositeCollider2D))]
    public sealed class CaveVisualizer : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float _airThreshold = 0.5f;
        [SerializeField] private Vector3 _scale = Vector3.one;
        [SerializeField] private CaveMesh _chunkPrefab;
        [SerializeField] private MaterialPreset _materialPreset;
        [Header("Tileable Voronoi")]
        [SerializeField] private VoronoiSettings _stoneVoronoi;
        [SerializeField] private VoronoiSettings _bedrockVoronoi;
        [SerializeField] private VoronoiSettings _goldVoronoi;
        [SerializeField] private VoronoiSettings _rubyVoronoi;

        private readonly List<CaveMesh> _meshes = new List<CaveMesh>();
        private readonly Dictionary<CaveMaterial, Material> _meshMaterials = new Dictionary<CaveMaterial, Material>();
        private readonly List<Material> _generatedMaterials = new List<Material>();
        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private CaveChunkManager _manager;
        private CompositeCollider2D _collision;
        private Transform _geometryRoot;
        private Matrix4x4 _lastGeometryTransform;
        private float _lastThreshold = -1f;

        public float AirThreshold => Mathf.Clamp01(_airThreshold);
        public Vector3 Scale => _scale;
        internal event Action CollisionRebuilt;

        public Vector3 PointToWorld(Vector2Int point) => GridToWorld(point);

        /// <summary>Returns the nearest scalar-field sample to a world position.</summary>
        public Vector2Int WorldToPoint(Vector3 worldPoint) => Vector2Int.RoundToInt(WorldToGrid(worldPoint));

        /// <summary>Converts a position in cave samples to Unity world space.</summary>
        public Vector3 GridToWorld(Vector2 gridPoint)
        {
            if (_geometryRoot != null)
                return _geometryRoot.TransformPoint(gridPoint);

            return transform.TransformPoint(Vector3.Scale(gridPoint, Scale));
        }

        public Vector2 WorldToGrid(Vector3 worldPoint)
        {
            if (_geometryRoot != null)
                return _geometryRoot.InverseTransformPoint(worldPoint);

            Vector2 local = transform.InverseTransformPoint(worldPoint);
            return new Vector2(local.x / Scale.x, local.y / Scale.y);
        }

        public Vector3 ChunkToWorld(CaveChunk chunk, Vector2 localPoint = default)
        {
            return GridToWorld(new Vector2(chunk.OriginX, chunk.OriginY) + localPoint);
        }

        /// <summary>Returns the world-space origin of a chunk by column and row.</summary>
        public Vector3 ChunkToWorld(int column, int row) => PointToWorld(ChunkToPoint(new Vector2Int(column, row)));

        /// <summary>Returns the column and row containing a world position.</summary>
        public Vector2Int WorldToChunk(Vector3 worldPoint)
        {
            Vector2 chunkPosition = WorldToGrid(worldPoint) / GetChunkSize();
            // Keep exact seam positions in the right or top chunk after transform rounding.
            return Vector2Int.FloorToInt(chunkPosition + Vector2.one * 0.000001f);
        }

        public Vector2 WorldToChunk(CaveChunk chunk, Vector3 worldPoint)
        {
            return WorldToGrid(worldPoint) - new Vector2(chunk.OriginX, chunk.OriginY);
        }

        public Vector2Int ChunkToPoint(Vector2Int chunkIndex, Vector2Int localPoint = default)
        {
            return chunkIndex * GetChunkSize() + localPoint;
        }

        public Vector2Int PointToChunk(Vector2Int point)
        {
            int size = GetChunkSize();
            return new Vector2Int(FloorDivide(point.x, size), FloorDivide(point.y, size));
        }

        public Vector2Int PointToChunkLocal(Vector2Int point) => point - ChunkToPoint(PointToChunk(point));

        private int GetChunkSize()
        {
            if (_manager != null)
                return _manager.ChunkSize;
            if (TryGetComponent(out CaveGenerator generator))
                return generator.ChunkSize;

            throw new InvalidOperationException("Chunk coordinate conversions need a cave generator or chunk manager.");
        }

        private static int FloorDivide(int coordinate, int size)
        {
            int index = coordinate / size;
            if (coordinate % size < 0)
                index--;
            return index;
        }

        private void OnEnable()
        {
            if (_manager == null && TryGetComponent(out CaveGenerator generator) && generator.ChunkManager != null)
                Bind(generator.ChunkManager, generator);
        }

        internal void Bind(CaveChunkManager manager, CaveGenerator generator)
        {
            if (_chunkPrefab == null || _materialPreset == null)
            {
                Debug.LogError("Assign a cave mesh prefab and material preset to the Cave Visualizer.", this);
                return;
            }

            foreach (CaveMaterial material in MarchingSquares.Materials)
            {
                if (_materialPreset.GetMaterial(material) == null)
                {
                    Debug.LogError($"Assign a Unity material for {material} in the cave material preset.", this);
                    return;
                }
            }

            CreateMeshMaterials(generator.Seed);
            _manager = manager;
            GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            _collision = GetComponent<CompositeCollider2D>();
            _collision.geometryType = CompositeCollider2D.GeometryType.Polygons;
            _collision.generationType = CompositeCollider2D.GenerationType.Manual;

            _geometryRoot = new GameObject("Cave Geometry").transform;
            _geometryRoot.SetParent(transform, false);
            _geometryRoot.localScale = Scale;
            _lastGeometryTransform = _geometryRoot.localToWorldMatrix;
            if (TryGetComponent(out CaveBackground background) && background.isActiveAndEnabled)
                background.Initialize(_geometryRoot, generator.Width, generator.Height, generator.Seed);
            _manager.ChunkCreated += CreateChunkMesh;

            for (int row = 0; row < _manager.ChunkRows; row++)
            for (int column = 0; column < _manager.ChunkColumns; column++)
                CreateChunkMesh(_manager.GetChunk(column, row));
        }

        private void CreateMeshMaterials(int seed)
        {
            foreach (CaveMaterial caveMaterial in MarchingSquares.Materials)
            {
                Material source = _materialPreset.GetMaterial(caveMaterial);
                VoronoiSettings settings = caveMaterial switch
                {
                    CaveMaterial.Stone => _stoneVoronoi,
                    CaveMaterial.Bedrock => _bedrockVoronoi,
                    CaveMaterial.Gold => _goldVoronoi,
                    CaveMaterial.Ruby => _rubyVoronoi,
                    _ => null
                };
                if (settings == null)
                {
                    _meshMaterials.Add(caveMaterial, source);
                    continue;
                }

                Texture2D texture = VoronoiGenerator.GenerateTileable(settings, seed);
                _generatedTextures.Add(texture);
                var material = new Material(source) { mainTexture = texture, color = Color.white };
                material.mainTextureScale = Vector2.one;
                material.mainTextureOffset = Vector2.zero;
                _generatedMaterials.Add(material);
                _meshMaterials.Add(caveMaterial, material);
            }
        }

        private void CreateChunkMesh(CaveChunk chunk)
        {
            CaveMesh mesh = Instantiate(_chunkPrefab, _geometryRoot);
            mesh.name = $"Chunk {chunk.Column}, {chunk.Row}";
            mesh.gameObject.layer = gameObject.layer;
            mesh.transform.localPosition = new Vector3(chunk.OriginX, chunk.OriginY, 0f);
            mesh.Bind(chunk, _manager, _meshMaterials);
            _meshes.Add(mesh);
        }

        internal bool IsBound => _geometryRoot != null;

        private void LateUpdate() => Rebuild();

        internal void Rebuild()
        {
            if (_geometryRoot == null)
                return;

            bool scaleChanged = !_geometryRoot.localScale.Equals(Scale);
            if (scaleChanged)
                _geometryRoot.localScale = Scale;
            Matrix4x4 geometryTransform = _geometryRoot.localToWorldMatrix;
            bool projectionChanged = !geometryTransform.Equals(_lastGeometryTransform);
            _lastGeometryTransform = geometryTransform;

            float threshold = AirThreshold;
            bool thresholdChanged = threshold != _lastThreshold;
            _lastThreshold = threshold;
            bool rebuilt = false;

            foreach (CaveMesh mesh in _meshes)
            {
                if (thresholdChanged)
                    mesh.MarkDirty();
                if (mesh.RebuildIfNeeded(threshold))
                    rebuilt = true;
                else if (projectionChanged)
                    mesh.RefreshWorldUvs();
            }

            // Merge the chunk polygons once after all dirty chunks have updated.
            if (scaleChanged)
                Physics2D.SyncTransforms();
            if (rebuilt || scaleChanged)
            {
                _collision.GenerateGeometry();
                CollisionRebuilt?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if (_manager != null)
                _manager.ChunkCreated -= CreateChunkMesh;
            foreach (Material material in _generatedMaterials)
                Destroy(material);
            foreach (Texture2D texture in _generatedTextures)
                Destroy(texture);
        }
    }
}
