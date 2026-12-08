using System;
using System.Collections;
using System.Collections.Generic;
using Game.Infrastructure;
using UnityEngine;
using Random = System.Random;

namespace Game.Cave
{
    public readonly struct ParasitePoint
    {
        public Vector2 Position { get; }
        public bool IsNest { get; }

        /// <summary>Creates a growth point.</summary>
        public ParasitePoint(Vector2 position) : this(position, false) { }

        /// <summary>Creates a point and marks whether it is a nest.</summary>
        internal ParasitePoint(Vector2 position, bool isNest)
        {
            Position = position;
            IsNest = isNest;
        }
    }

    public readonly struct ParasiteEdge
    {
        public int ParentIndex { get; }
        public int ChildIndex { get; }

        /// <summary>Connects a parent point to a child point.</summary>
        public ParasiteEdge(int parentIndex, int childIndex)
        {
            ParentIndex = parentIndex;
            ChildIndex = childIndex;
        }
    }

    public sealed class ParasiteManager : MonoBehaviour
    {
        [SerializeField] private LayerMask _caveMask = 1 << 6;
        [SerializeField] private Vector2 _walkerSpawnRadius = new Vector2(1f, 3f);
        [SerializeField] private Vector2 _connectionDistance = new Vector2(0.15f, 0.35f);
        [SerializeField, Min(0.001f)] private float _stepDistance = 0.15f;
        [SerializeField, Range(0f, 1f)] private float _nestBias = 0.1f;
        [SerializeField, Min(1)] private int _stepsPerFrame = 24;
        [SerializeField, Min(1)] private int _maxStepsPerWalker = 512;
        [SerializeField, Min(0f)] private float _growthDelay = 0.5f;

        private readonly List<ParasitePoint> _points = new();
        private readonly List<ParasiteEdge> _edges = new();
        private readonly List<int> _nests = new();
        private readonly Dictionary<Vector2Int, List<int>> _chunks = new();
        private readonly Dictionary<Vector2Int, List<int>> _edgeChunks = new();
        private readonly List<int> _neighbors = new();

        private Random _random = new Random(1);
        private Coroutine _growth;
        private float _chunkSize;

        public IReadOnlyList<ParasitePoint> Points => _points;
        public IReadOnlyList<ParasiteEdge> Edges => _edges;

        public event Action<ParasitePoint> PointAdded;
        public event Action<ParasitePoint> NestAdded;
        public event Action<ParasiteEdge> EdgeAdded;

        /// <summary>Seeds parasite growth from the run seed.</summary>
        internal void ConfigureSeed(int seed) => _random = new Random(seed ^ 0x3F42A1);

        /// <summary>Adds a nest in open space and starts growth.</summary>
        public bool TryAddNest(Vector2 position)
        {
            if (Physics2D.OverlapPoint(position, _caveMask) != null)
                return false;

            int index = AddPoint(new ParasitePoint(position, true));
            _nests.Add(index);
            PointAdded?.Invoke(_points[index]);
            NestAdded?.Invoke(_points[index]);
            StartGrowth();
            return true;
        }

        /// <summary>Finds the distance to the closest parasite point or edge within range.</summary>
        public bool TryGetNearestDistance(Vector2 position, float maxDistance, out float distance)
        {
            distance = 0f;
            if (_points.Count == 0 || maxDistance < 0f)
                return false;

            // Only search chunks that overlap the search area
            Vector2 extent = Vector2.one * maxDistance;
            Vector2Int min = GetChunk(position - extent);
            Vector2Int max = GetChunk(position + extent);
            float nearestSquared = float.PositiveInfinity;

            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var chunk = new Vector2Int(x, y);
                    if (_chunks.TryGetValue(chunk, out List<int> points))
                    {
                        foreach (int index in points)
                            nearestSquared = Mathf.Min(nearestSquared, (position - _points[index].Position).sqrMagnitude);
                    }

                    if (_edgeChunks.TryGetValue(chunk, out List<int> edges))
                    {
                        foreach (int index in edges)
                            nearestSquared = Mathf.Min(nearestSquared, GetEdgeDistanceSquared(position, _edges[index]));
                    }
                }
            }

            if (nearestSquared > maxDistance * maxDistance)
                return false;

            distance = Mathf.Sqrt(nearestSquared);
            return true;
        }

        /// <summary>Registers the manager and resumes growth if it has nests.</summary>
        private void OnEnable()
        {
            ServiceLocator.Register(this);
            StartGrowth();
        }

        /// <summary>Unregisters the manager and stops the growth coroutine.</summary>
        private void OnDisable()
        {
            ServiceLocator.Unregister(this);

            if (_growth != null)
                StopCoroutine(_growth);

            _growth = null;
        }

        /// <summary>Starts the growth coroutine when there is a nest to grow from.</summary>
        private void StartGrowth()
        {
            if (isActiveAndEnabled && _growth == null && _nests.Count > 0)
                _growth = StartCoroutine(Grow());
        }

        /// <summary>Moves a walker until it attaches or runs out of steps.</summary>
        private IEnumerator Grow()
        {
            Vector2 walker = SpawnWalker();
            int stepsTaken = 0;

            while (true)
            {
                yield return null;
                if (Time.timeScale == 0)
                    continue;

                // Limit the number of steps each frame
                for (int step = 0; step < _stepsPerFrame; step++)
                {
                    walker += GetWalkDirection(walker) * _stepDistance;

                    if (TryAttach(walker))
                    {
                        if (_growthDelay > 0f)
                            yield return new WaitForSeconds(_growthDelay);

                        walker = SpawnWalker();
                        stepsTaken = 0;
                        break;
                    }

                    // Replace walkers that take too long to attach
                    if (++stepsTaken >= _maxStepsPerWalker)
                    {
                        walker = SpawnWalker();
                        stepsTaken = 0;
                    }
                }
            }
        }

        /// <summary>Spawns a walker at a random distance from a random nest.</summary>
        private Vector2 SpawnWalker()
        {
            int nest = _nests[_random.Next(_nests.Count)];
            float min = Mathf.Max(0f, _walkerSpawnRadius.x);
            float radius = Mathf.Lerp(min, Mathf.Max(min, _walkerSpawnRadius.y), (float)_random.NextDouble());
            return _points[nest].Position + RandomDirection() * radius;
        }

        /// <summary>Picks a random direction with a chance of walking toward the closest nest.</summary>
        private Vector2 GetWalkDirection(Vector2 position)
        {
            if ((float)_random.NextDouble() < _nestBias)
            {
                Vector2 nearest = _points[_nests[0]].Position - position;
                for (int i = 1; i < _nests.Count; i++)
                {
                    Vector2 offset = _points[_nests[i]].Position - position;
                    if (offset.sqrMagnitude < nearest.sqrMagnitude)
                        nearest = offset;
                }

                if (nearest.sqrMagnitude > 0f)
                    return nearest.normalized;
            }

            return RandomDirection();
        }

        /// <summary>Returns a random unit direction.</summary>
        private Vector2 RandomDirection()
        {
            float angle = (float)_random.NextDouble() * 2f * Mathf.PI;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        /// <summary>Tries to connect a walker to the nearest valid growth point.</summary>
        private bool TryAttach(Vector2 walker)
        {
            float min = Mathf.Clamp(_connectionDistance.x, 0.001f, _chunkSize);
            float minSquared = min * min;
            int bestParent = -1;
            float bestDistanceSquared = _chunkSize * _chunkSize;
            Vector2 bestPosition = default;

            CollectNeighbors(walker);

            foreach (int index in _neighbors)
            {
                Vector2 parent = _points[index].Position;
                Vector2 offset = walker - parent;
                float distanceSquared = offset.sqrMagnitude;
                if (distanceSquared > bestDistanceSquared)
                    continue;

                Vector2 position = walker;
                // Move the new point out to the minimum spacing
                if (distanceSquared < minSquared)
                {
                    Vector2 direction = distanceSquared == 0f
                        ? RandomDirection()
                        : offset / Mathf.Sqrt(distanceSquared);
                    position = parent + direction * min;
                }

                // Both points and the line between them must be clear of rock
                if (Physics2D.OverlapPoint(position, _caveMask) != null ||
                    Physics2D.OverlapPoint(parent, _caveMask) != null ||
                    Physics2D.Linecast(parent, position, _caveMask).collider != null)
                    continue;

                bestParent = index;
                bestDistanceSquared = distanceSquared;
                bestPosition = position;
            }

            if (bestParent < 0)
                return false;

            CollectNeighbors(bestPosition);
            foreach (int index in _neighbors)
            {
                // Skip the parent because its distance was already handled
                if (index != bestParent &&
                    (bestPosition - _points[index].Position).sqrMagnitude < minSquared)
                    return false;
            }

            int child = AddPoint(new ParasitePoint(bestPosition));
            var edge = new ParasiteEdge(bestParent, child);
            AddEdge(edge);
            PointAdded?.Invoke(_points[child]);
            EdgeAdded?.Invoke(edge);
            return true;
        }

        /// <summary>Stores an edge in the chunks covered by its bounds.</summary>
        private void AddEdge(ParasiteEdge edge)
        {
            int index = _edges.Count;
            _edges.Add(edge);

            Vector2 start = _points[edge.ParentIndex].Position;
            Vector2 end = _points[edge.ChildIndex].Position;
            Vector2Int min = GetChunk(Vector2.Min(start, end));
            Vector2Int max = GetChunk(Vector2.Max(start, end));

            for (int y = min.y; y <= max.y; y++)
            {
                for (int x = min.x; x <= max.x; x++)
                {
                    var chunk = new Vector2Int(x, y);
                    if (!_edgeChunks.TryGetValue(chunk, out List<int> indices))
                    {
                        indices = new List<int>();
                        _edgeChunks.Add(chunk, indices);
                    }

                    indices.Add(index);
                }
            }
        }

        /// <summary>Returns the squared distance to the closest point on an edge.</summary>
        private float GetEdgeDistanceSquared(Vector2 position, ParasiteEdge edge)
        {
            Vector2 start = _points[edge.ParentIndex].Position;
            Vector2 segment = _points[edge.ChildIndex].Position - start;
            Vector2 offset = position - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared == 0f)
                return offset.sqrMagnitude;

            // Project onto the edge and clamp to its endpoints
            float fraction = Mathf.Clamp01(Vector2.Dot(offset, segment) / lengthSquared);
            return (offset - segment * fraction).sqrMagnitude;
        }

        /// <summary>Stores a point and indexes it in its chunk.</summary>
        private int AddPoint(ParasitePoint point)
        {
            if (_points.Count == 0)
                _chunkSize = Mathf.Max(0.001f, Mathf.Max(_connectionDistance.x, _connectionDistance.y));

            int index = _points.Count;
            _points.Add(point);

            Vector2Int chunk = GetChunk(point.Position);
            if (!_chunks.TryGetValue(chunk, out List<int> indices))
            {
                indices = new List<int>();
                _chunks.Add(chunk, indices);
            }

            indices.Add(index);
            return index;
        }

        /// <summary>Collects point indices from the current chunk and its eight neighbors.</summary>
        private void CollectNeighbors(Vector2 position)
        {
            _neighbors.Clear();
            Vector2Int center = GetChunk(position);

            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    if (_chunks.TryGetValue(center + new Vector2Int(x, y), out List<int> indices))
                        _neighbors.AddRange(indices);
                }
            }
        }

        /// <summary>Converts a world position to a chunk coordinate.</summary>
        private Vector2Int GetChunk(Vector2 position) => new Vector2Int(
            Mathf.FloorToInt(position.x / _chunkSize),
            Mathf.FloorToInt(position.y / _chunkSize));
    }
}
