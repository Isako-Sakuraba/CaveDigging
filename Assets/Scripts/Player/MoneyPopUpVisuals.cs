using Game.Infrastructure;
using LitMotion;
using TMPro;
using UnityEngine;

namespace Game.Player
{
    public sealed class MoneyPopUpVisuals : MonoBehaviour
    {
        private CurrentPlayer _current;
        private MineGun _gun;
        [SerializeField] private TMP_Text _popupText;
        [SerializeField] private RectTransform _popupRoot;
        [SerializeField, Min(0.01f)] private float _appearDuration = 0.12f;
        [SerializeField, Min(0f)] private float _holdDuration = 0.15f;
        [SerializeField, Min(0.01f)] private float _disappearDuration = 0.35f;
        [SerializeField, Min(0f)] private float _riseDistance = 0.6f;
        [SerializeField] private Ease _appearEase = Ease.OutCubic;
        [SerializeField] private Ease _disappearEase = Ease.InCubic;
        [SerializeField] private Ease _riseEase = Ease.OutQuad;

        private MotionHandle _scaleMotion;
        private MotionHandle _riseMotion;
        private int? _moneyBeforeCharge;

        private void Awake() => Hide();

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
            _gun = avatar ? avatar.GetComponentInChildren<MineGun>() : null;
            if (!_gun)
                return;

            _gun.ChargeStarted += RecordBalance;
            _gun.ChargeInterrupted += ClearChargeSnapshot;
            _gun.Fired += ShowReward;
        }

        private void OnDisable()
        {
            if (_current != null)
                _current.Changed -= Bind;
            Unbind();
        }

        private void Unbind()
        {
            if (!_gun)
                return;

            _gun.ChargeStarted -= RecordBalance;
            _gun.ChargeInterrupted -= ClearChargeSnapshot;
            _gun.Fired -= ShowReward;
            _gun = null;
            ClearChargeSnapshot();
            CancelAnimation();
            Hide();
        }

        private void RecordBalance() => _moneyBeforeCharge = ServiceLocator.Get<MoneyManager>().Money;

        private void OnDestroy() => CancelAnimation();

        private void ClearChargeSnapshot() => _moneyBeforeCharge = null;

        private void ShowReward()
        {
            if (!_moneyBeforeCharge.HasValue)
                return;

            int earned = ServiceLocator.Get<MoneyManager>().Money - _moneyBeforeCharge.Value;
            ClearChargeSnapshot();
            if (earned <= 0)
                return;

            CancelAnimation();
            Vector3 start = _gun.LockedTarget;
            _popupRoot.position = start;
            _popupText.text = $"+{earned} $";
            SetScale(0f);
            _popupText.enabled = true;

            float lifetime = _appearDuration + _holdDuration + _disappearDuration;
            _riseMotion = LMotion.Create(start, start + Vector3.up * _riseDistance, lifetime)
                .WithEase(_riseEase)
                .Bind(position => _popupRoot.position = position);
            _scaleMotion = LMotion.Create(0f, 1f, _appearDuration)
                .WithEase(_appearEase)
                .WithOnComplete(BeginDisappearance)
                .Bind(SetScale);
        }

        private void BeginDisappearance()
        {
            _scaleMotion = LMotion.Create(1f, 0f, _disappearDuration)
                .WithDelay(_holdDuration)
                .WithEase(_disappearEase)
                .WithOnComplete(Hide)
                .Bind(SetScale);
        }

        private void CancelAnimation()
        {
            _scaleMotion.TryCancel();
            _riseMotion.TryCancel();
        }

        private void SetScale(float scale) => _popupText.rectTransform.localScale = Vector3.one * scale;

        private void Hide() 
        {
            if (_scaleMotion.IsValid())
                _popupText.enabled = false;
        }
    }
}
