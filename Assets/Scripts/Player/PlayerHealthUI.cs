using Game.Infrastructure;
using LitMotion;
using TMPro;
using UnityEngine;

namespace Game.Player
{
    public sealed class PlayerHealthUI : MonoBehaviour
    {
        private CurrentPlayer _current;
        private PlayerHealth _playerHealth;
        [SerializeField] private TMP_Text _healthText;
        [SerializeField] private TMP_Text _healthLabel;
        [SerializeField] private TMP_Text _popUpText;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _lowColor = Color.red;
        [SerializeField, Range(0f, 1f)] private float _lowHealthThreshold = 0.25f;
        [SerializeField, Min(0.01f)] private float _colorFadeDuration = 0.2f;
        [SerializeField] private Color _healColor = Color.green;
        [SerializeField] private Color _damageColor = Color.red;
        [SerializeField, Min(0f)] private float _popUpRiseDistance = 40f;
        [SerializeField, Min(0.01f)] private float _popUpDuration = 0.6f;

        private Vector2 _popUpStartPosition;
        private Color _targetHealthColor;
        private MotionHandle _popUpMotion;
        private MotionHandle _colorMotion;

        private void Awake()
        {
            _popUpStartPosition = _popUpText.rectTransform.anchoredPosition;
            ResetPopUp();
        }

        private void OnEnable()
        {
            if (!ServiceLocator.TryGet(out _current))
                return;

            _current.Changed += Bind;
            Bind(_current.Avatar);
        }

        private void Bind(PlayerAvatar avatar)
        {
            Unbind();
            _playerHealth = avatar ? avatar.Health : null;
            if (!_playerHealth)
                return;

            _playerHealth.HealthChanged += SetHealth;
            _playerHealth.Damaged += ShowDamage;
            _playerHealth.Healed += ShowHealing;

            int health = _playerHealth.CurrentHealth;
            _healthText.text = health.ToString();
            _targetHealthColor = GetHealthColor(health);
            _healthText.color = _targetHealthColor;
            _healthLabel.color = _targetHealthColor;
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;
            Unbind();
        }

        private void Unbind()
        {
            if (!_playerHealth)
                return;

            _playerHealth.HealthChanged -= SetHealth;
            _playerHealth.Damaged -= ShowDamage;
            _playerHealth.Healed -= ShowHealing;
            _playerHealth = null;
            _colorMotion.TryCancel();
            _popUpMotion.TryCancel();
            ResetPopUp();
        }

        private void SetHealth(int health)
        {
            _healthText.text = health.ToString();
            Color targetColor = GetHealthColor(health);
            if (targetColor == _targetHealthColor)
                return;

            _targetHealthColor = targetColor;
            _colorMotion.TryCancel();
            _colorMotion = LMotion.Create(_healthText.color, targetColor, _colorFadeDuration)
                .Bind(color => { 
                    _healthText.color = color;
                    _healthLabel.color = color;
                });
        }

        private Color GetHealthColor(int health) =>
            health < _playerHealth.MaxHealth * _lowHealthThreshold ? _lowColor : _normalColor;

        private void ShowDamage(int amount) => ShowPopUp($"-{amount}", _damageColor);

        private void ShowHealing(int amount) => ShowPopUp($"+{amount}", _healColor);

        private void ShowPopUp(string text, Color color)
        {
            _popUpMotion.TryCancel();
            RectTransform rect = _popUpText.rectTransform;
            rect.anchoredPosition = _popUpStartPosition;
            _popUpText.text = text;
            _popUpText.color = color;
            _popUpText.enabled = true;

            _popUpMotion = LMotion.Create(0f, 1f, _popUpDuration)
                .WithEase(Ease.OutQuad)
                .WithOnComplete(ResetPopUp)
                .Bind(progress =>
                {
                    rect.anchoredPosition = _popUpStartPosition + Vector2.up * (_popUpRiseDistance * progress);
                    _popUpText.alpha = color.a * (1f - progress);
                });
        }

        private void ResetPopUp()
        {
            _popUpText.enabled = false;
            _popUpText.rectTransform.anchoredPosition = _popUpStartPosition;
        }
    }
}
