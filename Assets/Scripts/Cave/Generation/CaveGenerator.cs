using System;
using System.Collections.Generic;
using Game.Infrastructure;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;
using Random = System.Random;

namespace Game.Cave
{
    [MovedFrom(false, sourceNamespace: "CaveDigging.Cave")]
    public sealed class CaveGenerator : MonoBehaviour
    {
        private enum ChunkSizeOption { Size8 = 8, Size16 = 16, Size32 = 32 }

        [SerializeField, Min(1)] private int _width = 96;
        [SerializeField, Min(1)] private int _height = 64;
        [SerializeField] private int _seed = 1;
        [SerializeField] private ChunkSizeOption _chunkSize = ChunkSizeOption.Size16;
        [SerializeReference, SubclassSelector] private List<Generator> _generators = new List<Generator>
        {
            new CellularAutomataGenerator(),
            new OreClusterGenerator(CaveMaterial.Gold),
            new OreClusterGenerator(CaveMaterial.Ruby),
            new BlurGenerator(),
            new BorderGenerator()
        };

        public int Width => Mathf.Max(1, _width);
        public int Height => Mathf.Max(1, _height);
        public int Seed => _seed;
        public int ChunkSize => (int)_chunkSize;
        public IReadOnlyList<Generator> Generators => _generators;
        public CaveChunkManager ChunkManager { get; private set; }
        private CaveVisualizer _visualizer;
        private OreRewardManager _oreRewards;
        private ParasiteNestSpawner _nestSpawner;

        public event Action Finished;

        /// <summary>Generates the cave for a seed and sets up its chunks and services.</summary>
        internal void Build(int seed)
        {
            _seed = seed;
            Action<Vector2Int, CaveMaterial> addNestCandidate = null;
            if (ServiceLocator.TryGet(out _nestSpawner))
            {
                _nestSpawner.Bind(this);
                addNestCandidate = _nestSpawner.AddNestCandidate;
            }

            CavePoint[,] points = Generate(addNestCandidate);
            ChunkManager = new CaveChunkManager(ChunkSize);
            if (TryGetComponent(out CaveVisualizer visualizer) && visualizer.isActiveAndEnabled)
            {
                _visualizer = visualizer;
                visualizer.Bind(ChunkManager, this);
            }

            ChunkManager.Initialize(points);
            if (_visualizer && TryGetComponent(out BlockParticleEffects effects))
                effects.Bind(ChunkManager, _visualizer);

            ServiceLocator.Register(ChunkManager);
            if (_visualizer && _visualizer.IsBound)
            {
                _visualizer.Rebuild();
                Physics2D.SyncTransforms();
                ServiceLocator.Register(_visualizer);
                if (ServiceLocator.TryGet(out _oreRewards))
                    _oreRewards.Bind(ChunkManager, _visualizer);
            }

            Finished?.Invoke();
        }

        /// <summary>Unbinds the cave services when the generator is destroyed.</summary>
        private void OnDestroy()
        {
            if (_nestSpawner)
                _nestSpawner.Unbind(this);

            if (_oreRewards)
                _oreRewards.Unbind();

            ServiceLocator.Unregister(ChunkManager);
            ServiceLocator.Unregister(_visualizer);
        }

        /// <summary>Returns a cave grid for the current seed.</summary>
        public CavePoint[,] Generate() => Generate(null);

        /// <summary>Runs the generation steps in order and reports nest candidates.</summary>
        private CavePoint[,] Generate(Action<Vector2Int, CaveMaterial> addNestCandidate)
        {
            var points = new CavePoint[Width, Height];
            var random = new Random(Seed);
            int borderThickness = 0;

            // Find the widest border so ore only touches air that will remain
            foreach (Generator generator in _generators)
            {
                if (generator is BorderGenerator border)
                    borderThickness = Mathf.Max(borderThickness, border.Thickness);
            }

            foreach (Generator generator in _generators)
            {
                if (generator is OreClusterGenerator ore)
                    ore.Generate(points, random, borderThickness, addNestCandidate);
                else
                    generator?.Generate(points, random);
            }

            return points;
        }
    }
}
