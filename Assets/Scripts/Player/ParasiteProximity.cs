using Game.Cave;
using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class ParasiteProximity : MonoBehaviour
    {
        [SerializeField] private Transform _origin;
        [SerializeField] private Vector2 _distance = new Vector2(1f, 3f);
        [SerializeField, Min(0f)] private float _updateInterval = 0.1f;

        private float _nextUpdateTime;

        public float Proximity { get; private set; }

        private void OnEnable() => _nextUpdateTime = Time.time;

        private void OnDisable() => Proximity = 0f;

        private void Update()
        {
            if (Time.time < _nextUpdateTime)
                return;

            _nextUpdateTime = Time.time + _updateInterval;
            float min = Mathf.Max(0f, _distance.x);
            float max = Mathf.Max(min, _distance.y);
            Vector2 position = (_origin != null ? _origin : transform).position;

            if (!ServiceLocator.TryGet<ParasiteManager>(out var parasite) ||
                !parasite.TryGetNearestDistance(position, max, out float distance))
            {
                Proximity = 0f;
                return;
            }

            Proximity = distance <= min ? 1f : 1f - Mathf.InverseLerp(min, max, distance);
        }
    }
}
