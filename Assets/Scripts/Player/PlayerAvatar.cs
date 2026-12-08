using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(PlayerHealth), typeof(CapsuleCollider2D))]
    public sealed class PlayerAvatar : MonoBehaviour
    {
        private CurrentPlayer _current;
        public PlayerHealth Health => GetComponent<PlayerHealth>();
        public ParasiteProximity Proximity => GetComponent<ParasiteProximity>();
        public CapsuleCollider2D Capsule => GetComponent<CapsuleCollider2D>();

        private void OnEnable()
        {
            _current = ServiceLocator.Get<CurrentPlayer>();
            _current.Register(this);
        }

        private void OnDisable() => _current?.Unregister(this);
    }
}
