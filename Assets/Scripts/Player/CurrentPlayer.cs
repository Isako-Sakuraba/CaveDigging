using System;
using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    [DefaultExecutionOrder(-100)]
    public sealed class CurrentPlayer : MonoBehaviour
    {
        public PlayerAvatar Avatar { get; private set; }
        public event Action<PlayerAvatar> Changed;

        private void Awake() => ServiceLocator.Register(this);
        private void OnDestroy() => ServiceLocator.Unregister(this);

        internal void Register(PlayerAvatar avatar)
        {
            if (Avatar != null)
                throw new InvalidOperationException("A player is already registered.");

            Avatar = avatar;
            Changed?.Invoke(avatar);
        }

        internal void Unregister(PlayerAvatar avatar)
        {
            if (!ReferenceEquals(Avatar, avatar))
                return;

            Avatar = null;
            Changed?.Invoke(null);
        }
    }
}
