using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Cave
{
    public sealed class BlockParticleEffects : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _particlePrefab;

        private readonly List<ParticleSystem> _playing = new List<ParticleSystem>();
        private CaveChunkManager _chunks;
        private CaveVisualizer _visualizer;
        private ObjectPool<ParticleSystem> _pool;

        internal void Bind(CaveChunkManager chunks, CaveVisualizer visualizer)
        {
            if (!_particlePrefab)
                return;

            _chunks = chunks;
            _visualizer = visualizer;
            _pool = new ObjectPool<ParticleSystem>(
                () => Instantiate(_particlePrefab, transform),
                actionOnRelease: effect => effect.gameObject.SetActive(false),
                actionOnDestroy: effect =>
                {
                    if (effect)
                        Destroy(effect.gameObject);
                });
            _chunks.PointChanged += OnPointChanged;
        }

        private void OnPointChanged(int x, int y, CavePoint previous, CavePoint current)
        {
            float threshold = _visualizer.AirThreshold;
            if (!isActiveAndEnabled || previous.Density < threshold || current.Density >= threshold)
                return;

            ParticleSystem effect = _pool.Get();
            effect.transform.position = _visualizer.GridToWorld(new Vector2(x, y));
            effect.gameObject.SetActive(true);
            effect.Play();
            _playing.Add(effect);
        }

        private void LateUpdate()
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                ParticleSystem effect = _playing[i];
                if (effect.IsAlive())
                    continue;

                int last = _playing.Count - 1;
                _playing[i] = _playing[last];
                _playing.RemoveAt(last);
                _pool.Release(effect);
            }
        }

        private void OnDestroy()
        {
            if (_chunks != null)
                _chunks.PointChanged -= OnPointChanged;

            foreach (ParticleSystem effect in _playing)
                if (effect)
                    Destroy(effect.gameObject);

            _pool?.Dispose();
        }
    }
}
