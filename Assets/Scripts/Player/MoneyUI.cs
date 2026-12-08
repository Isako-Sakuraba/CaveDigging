using System;
using Game.Infrastructure;
using LitMotion;
using TMPro;
using UnityEngine;

namespace Game.Player
{
    public sealed class MoneyUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text _moneyText;
        [SerializeField, Min(0.01f)] private float _animationDuration = 0.35f;

        private MoneyManager _moneyManager;
        private GameManager _game;
        private MotionHandle _moneyMotion;
        private int _displayedMoney;

        private void OnEnable()
        {
            _moneyManager = ServiceLocator.Get<MoneyManager>();
            _game = ServiceLocator.Get<GameManager>();
            _moneyManager.MoneyChanged += AnimateMoney;
            _game.Changed += Render;
            SetMoney(_moneyManager.Money);
        }

        private void OnDisable()
        {
            if (_moneyManager != null)
                _moneyManager.MoneyChanged -= AnimateMoney;

            if (_game != null)
                _game.Changed -= Render;

            _moneyMotion.TryCancel();
        }

        private void AnimateMoney(int money)
        {
            _moneyMotion.TryCancel();
            if (money == _displayedMoney)
                return;

            _moneyMotion = LMotion.Create((double)_displayedMoney, (double)money, _animationDuration)
                .WithEase(Ease.OutCubic)
                .Bind(value => SetMoney((int)Math.Round(value)));
        }

        private void SetMoney(int money)
        {
            _displayedMoney = money;
            Render();
        }

        private void Render()
        {
            string progress = $"{_displayedMoney}$ / {_game.Quota}$";
            _moneyText.text = _game.State switch
            {
                RunState.Collecting => progress,
                RunState.Returning => $"{progress}\nESCAPE.",
                RunState.Won => "GOOD JOB.",
                RunState.Dead => "OUT OF LUCK.",
                _ => "NOT YET."
            };
        }
    }
}
