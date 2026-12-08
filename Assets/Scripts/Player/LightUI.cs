using Game.Infrastructure;
using UnityEngine;

namespace Game.Player
{
    public sealed class LightUI : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image _glowstickImage;
        [SerializeField] private UnityEngine.UI.Image _flashlightImage;
        [SerializeField] private Color _flashlightOnColor = Color.white;
        [SerializeField] private Color _flashlightOffColor = new Color(0.4f, 0.4f, 0.4f);

        private CurrentPlayer _current;
        private GlowstickThrower _glowstickThrower;
        private Flashlight _flashlight;

        private void OnEnable()
        {
            _glowstickImage.type = UnityEngine.UI.Image.Type.Filled;
            _glowstickImage.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
            _glowstickImage.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Bottom;

            _current = ServiceLocator.Get<CurrentPlayer>();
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
            _glowstickThrower = avatar ? avatar.GetComponentInChildren<GlowstickThrower>() : null;
            _flashlight = avatar ? avatar.GetComponentInChildren<Flashlight>() : null;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            _flashlightImage.color = _flashlight && _flashlight.IsOn
                ? _flashlightOnColor
                : _flashlightOffColor;
            _glowstickImage.fillAmount = _glowstickThrower ? _glowstickThrower.Progress : 0f;
        }
    }
}
