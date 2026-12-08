using System;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerHealth), typeof(CapsuleCollider2D))]
    public sealed class PlayerParasiteDamage : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _damage = 5;
        [SerializeField, Min(0.01f)] private float _damageInterval = 2f;

        private readonly Collider2D[] _overlaps = new Collider2D[1];
        private PlayerHealth _health;
        private CapsuleCollider2D _capsule;
        private ContactFilter2D _parasiteFilter;
        private float _nextDamageTime;

        public event Action<int> Damaged;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _capsule = GetComponent<CapsuleCollider2D>();
            _parasiteFilter.SetLayerMask(LayerMask.GetMask("Parasite"));
            _parasiteFilter.useTriggers = true;
        }

        private void FixedUpdate()
        {
            if (_health.CurrentHealth <= 0 || Time.fixedTime < _nextDamageTime)
                return;

            if (_capsule.Overlap(_parasiteFilter, _overlaps) == 0)
                return;

            _nextDamageTime = Time.fixedTime + _damageInterval;
            _health.Damage(_damage);
            Damaged?.Invoke(_damage);
        }
    }
}
