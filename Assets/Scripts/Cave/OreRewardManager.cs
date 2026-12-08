using System;
using Game.Infrastructure;
using UnityEngine;

namespace Game.Cave
{
    public sealed class OreRewardManager : MonoBehaviour
    {
        [SerializeField, Min(0)] private int _goldAmount = 10;
        [SerializeField, Min(0)] private int _rubyAmount = 25;

        private CaveChunkManager _chunks;
        private CaveVisualizer _visualizer;

        public event Action<int> OreEarned;

        private void Awake() => ServiceLocator.Register(this);

        internal void Bind(CaveChunkManager chunks, CaveVisualizer visualizer)
        {
            Unbind();
            _chunks = chunks;
            _visualizer = visualizer;
            _chunks.PointChanged += OnPointChanged;
        }

        internal void Unbind()
        {
            if (_chunks != null)
                _chunks.PointChanged -= OnPointChanged;

            _chunks = null;
            _visualizer = null;
        }

        private void OnPointChanged(int x, int y, CavePoint previous, CavePoint current)
        {
            float threshold = _visualizer.AirThreshold;
            if (previous.Density < threshold || current.Density >= threshold)
                return;

            int reward = RewardFor(previous.Material);
            if (reward <= 0)
                return;

            ServiceLocator.Get<MoneyManager>().Add(reward);
            OreEarned?.Invoke(reward);
        }

        internal long CountAvailable(CaveChunkManager chunks, float threshold)
        {
            long total = 0;
            for (int y = 0; y < chunks.SourceHeight; y++)
            for (int x = 0; x < chunks.SourceWidth; x++)
            {
                CavePoint point = chunks[x, y];
                if (point.Density >= threshold)
                    total += RewardFor(point.Material);
            }

            return total;
        }

        private int RewardFor(CaveMaterial material) => material switch
        {
            CaveMaterial.Gold => _goldAmount,
            CaveMaterial.Ruby => _rubyAmount,
            _ => 0
        };

        private void OnDestroy()
        {
            Unbind();
            ServiceLocator.Unregister(this);
        }
    }
}
