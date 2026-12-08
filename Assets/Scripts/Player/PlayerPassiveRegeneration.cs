using System;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth))]
    public sealed class PlayerPassiveRegeneration : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _delayAfterDamage = 5f;
        [SerializeField, Min(0.01f)] private float _healInterval = 2f;
        [SerializeField, Min(1)] private int _healAmount = 1;

        private PlayerHealth _health;
        private float _nextHealTime = float.PositiveInfinity;

        public event Action<int> Healed;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
        }

        private void OnDamaged(int amount)
        {
            _nextHealTime = Time.time + _delayAfterDamage;
        }

        private void Update()
        {
            if (_health.CurrentHealth <= 0 || _health.CurrentHealth >= _health.MaxHealth)
            {
                _nextHealTime = float.PositiveInfinity;
                return;
            }

            if (Time.time < _nextHealTime)
                return;

            int previousHealth = _health.CurrentHealth;
            _health.Heal(_healAmount);
            int healedAmount = _health.CurrentHealth - previousHealth;
            if (healedAmount > 0)
                Healed?.Invoke(healedAmount);

            _nextHealTime = Time.time + _healInterval;
        }
    }
}
