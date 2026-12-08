using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(UnityEngine.UI.Image))]
    public sealed class RiftIndicatorUI : MonoBehaviour
    {
        private UnityEngine.UI.Image _image;
        private CurrentPlayer _current;
        private GameManager _game;

        private void Awake() => _image = GetComponent<UnityEngine.UI.Image>();

        private void Start()
        {
            ServiceLocator.TryGet(out _current);
            ServiceLocator.TryGet(out _game);
        }

        private void LateUpdate()
        {
            var player = _current ? _current.Avatar : null;
            var rift = _game ? _game.Rift : null;
            Vector2 direction = player && rift ? rift.transform.position - player.transform.position : Vector3.zero;
            _image.enabled = direction.sqrMagnitude > 0.000001f;
            if (!_image.enabled)
                return;

            // The sprite points up at zero rotation.
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            _image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
