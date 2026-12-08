using System.Collections.Generic;
using Game.Infrastructure;
using UnityEngine;
using Random = System.Random;

namespace Game.Cave
{
    public sealed class ParasiteNestSpawner : MonoBehaviour
    {
        [SerializeField, Min(0)] private int _goldAmount = 1;
        [SerializeField, Min(0)] private int _rubyAmount = 1;

        private readonly List<Vector2Int> _goldCandidates = new();
        private readonly List<Vector2Int> _rubyCandidates = new();
        private readonly HashSet<Vector2Int> _selectedCenters = new();
        private readonly Queue<Vector2Int> _pending = new();
        private CaveGenerator _generator;
        private CaveChunkManager _chunks;
        private CaveVisualizer _visualizer;

        private void Awake() => ServiceLocator.Register(this);

        public void AddNestCandidate(Vector2Int center, CaveMaterial material)
        {
            if (material == CaveMaterial.Gold)
                _goldCandidates.Add(center);
            else if (material == CaveMaterial.Ruby)
                _rubyCandidates.Add(center);
        }

        internal void Bind(CaveGenerator generator)
        {
            Unbind(_generator);
            _generator = generator;
            _generator.Finished += OnGenerationFinished;
        }

        internal void Unbind(CaveGenerator generator)
        {
            if (!ReferenceEquals(_generator, generator))
                return;

            if (_generator != null)
                _generator.Finished -= OnGenerationFinished;
            if (_chunks != null)
                _chunks.PointChanged -= OnPointChanged;
            if (_visualizer != null)
                _visualizer.CollisionRebuilt -= SpawnPending;

            _generator = null;
            _chunks = null;
            _visualizer = null;
            _goldCandidates.Clear();
            _rubyCandidates.Clear();
            _selectedCenters.Clear();
            _pending.Clear();
        }

        private void OnGenerationFinished()
        {
            var random = new Random(_generator.Seed);
            SelectCenters(_goldCandidates, _goldAmount, random);
            SelectCenters(_rubyCandidates, _rubyAmount, random);

            if (!ServiceLocator.TryGet(out _chunks) || !ServiceLocator.TryGet(out _visualizer))
                return;

            _chunks.PointChanged += OnPointChanged;
            _visualizer.CollisionRebuilt += SpawnPending;
        }

        private void SelectCenters(List<Vector2Int> candidates, int amount, Random random)
        {
            int count = Mathf.Min(amount, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int selected = random.Next(i, candidates.Count);
                (candidates[i], candidates[selected]) = (candidates[selected], candidates[i]);
                _selectedCenters.Add(candidates[i]);
            }

            candidates.Clear();
        }

        private void OnPointChanged(int x, int y, CavePoint previous, CavePoint current)
        {
            var center = new Vector2Int(x, y);
            if (current.Density < previous.Density && _selectedCenters.Remove(center))
                _pending.Enqueue(center);
        }

        private void SpawnPending()
        {
            while (_pending.Count > 0)
            {
                Vector2Int center = _pending.Dequeue();
                if (ServiceLocator.TryGet<ParasiteManager>(out var parasite))
                    parasite.TryAddNest(_visualizer.PointToWorld(center));
            }
        }

        private void OnDestroy()
        {
            Unbind(_generator);
            ServiceLocator.Unregister(this);
        }
    }
}
