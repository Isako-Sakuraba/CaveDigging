using Game.Infrastructure;
using ProceduralMusic;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AdaptiveMusicController))]
    public sealed class ParasiteProximityMusic : MonoBehaviour
    {
        private AdaptiveMusicController _music;
        private CurrentPlayer _current;
        private ParasiteProximity _proximity;

        private void Awake() => _music = GetComponent<AdaptiveMusicController>();

        private void OnEnable()
        {
            if (ServiceLocator.TryGet(out _current))
            {
                _current.Changed += Bind;
                Bind(_current.Avatar);
            }

            LateUpdate();
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;

            _current = null;
            _proximity = null;
            _music.SetProximity(0f);
        }

        private void Bind(PlayerAvatar avatar) => _proximity = avatar ? avatar.Proximity : null;

        private void LateUpdate()
        {
            _music.SetProximity(_proximity != null && _proximity.isActiveAndEnabled ? _proximity.Proximity : 0f);
        }
    }
}
