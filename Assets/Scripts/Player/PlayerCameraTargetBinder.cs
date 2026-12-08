using Game.Infrastructure;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(CinemachineCamera))]
    public sealed class PlayerCameraTargetBinder : MonoBehaviour
    {
        private CurrentPlayer _current;
        private CinemachineCamera _camera;

        private void OnEnable()
        {
            _camera = GetComponent<CinemachineCamera>();
            _current = ServiceLocator.Get<CurrentPlayer>();
            _current.Changed += Bind;
            Bind(_current.Avatar);
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;
            Bind(null);
        }

        private void Bind(PlayerAvatar player)
        {
            var target = _camera.Target;
            target.TrackingTarget = player ? player.transform : null;
            _camera.Target = target;
            _camera.PreviousStateIsValid = false;
        }
    }
}
