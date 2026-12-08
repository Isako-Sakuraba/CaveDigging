using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    public sealed class ParasiteProximityUI : MonoBehaviour
    {
        private CurrentPlayer _current;
        private ParasiteProximity _proximity;
        [SerializeField] private UnityEngine.UI.Image _image;
        [SerializeField] private Vector2 _alphaRange = new Vector2(0f, 1f);
        [SerializeField] private float _lerpSpeed = 8f;

        private void OnEnable()
        {
            if (!ServiceLocator.TryGet(out _current))
                return;

            _current.Changed += Bind;
            Bind(_current.Avatar);
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;
        }

        private void Bind(PlayerAvatar avatar)
        {
            if (_image == null)
                return;

            _proximity = avatar ? avatar.Proximity : null;
            var color = _image.color;
            color.a = 0f;
            _image.color = color;
        }

        private void LateUpdate()
        {
            if (_proximity == null || _image == null)
                return;

            Color color = _image.color;
            float alpha = Mathf.Clamp01(Mathf.Lerp(_alphaRange.x, _alphaRange.y, _proximity.Proximity));
            if (color.a == alpha)
                return;

            color.a = Mathf.Lerp(color.a, alpha, _lerpSpeed * Time.deltaTime);
            _image.color = color;
        }
    }
}
