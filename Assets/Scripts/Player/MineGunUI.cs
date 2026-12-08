using Game.Infrastructure;
using TMPro;
using UnityEngine;

namespace Game.Player
{
    public sealed class MineGunUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text _gunText;
        [SerializeField] private Color _readyColor = new Color(0.35f, 1f, 0.65f);
        [SerializeField] private Color _coolingColor = new Color(1f, 0.45f, 0.25f);
        [SerializeField] private Color _restartingColor = new Color(1f, 0.45f, 0.25f);

        private CurrentPlayer _current;
        private MineGun _gun;
        private string _readyText;
        private string _coolingText;
        private string _restartingText;

        private void OnEnable()
        {
            _gunText.richText = true;
            _readyText = $"GUN: <color=#{ColorUtility.ToHtmlStringRGBA(_readyColor)}>READY</color>";
            _coolingText = $"GUN: <color=#{ColorUtility.ToHtmlStringRGBA(_coolingColor)}>COOLING</color>";
            _restartingText = $"GUN: <color=#{ColorUtility.ToHtmlStringRGBA(_restartingColor)}>RESTARTING</color>";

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
            _gun = avatar ? avatar.GetComponentInChildren<MineGun>() : null;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            string text = string.Empty;
            if (_gun && _gun.isActiveAndEnabled)
                text = _gun.IsCharging ? "GUN: CHARGING"
                    : _gun.IsInBrokenCooldown ? _restartingText :
                        _gun.IsInCooldown ? _coolingText : _readyText;

            if (_gunText.text != text)
                _gunText.text = text;
        }
    }
}
