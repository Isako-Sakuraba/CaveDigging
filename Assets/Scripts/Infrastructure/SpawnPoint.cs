using System;
using Game.Player;
using UnityEngine;

namespace Game.Infrastructure
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class SpawnPoint : MonoBehaviour
    {
        private CurrentPlayer _current;
        private CapsuleCollider2D _player;
        private bool _left;

        public event Action PlayerReturned;

        private void OnEnable()
        {
            _current = ServiceLocator.Get<CurrentPlayer>();
            _current.Changed += Bind;
            Bind(_current.Avatar);
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;
        }

        private void Bind(PlayerAvatar player)
        {
            _player = player ? player.Capsule : null;
            _left = false;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == _player)
                _left = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == _player && _left)
                PlayerReturned?.Invoke();
        }
    }
}
