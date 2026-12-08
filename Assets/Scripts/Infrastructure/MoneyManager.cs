using System;
using UnityEngine;

namespace Game.Infrastructure
{
    public sealed class MoneyManager : MonoBehaviour, IBootstrapable
    {
        public int Money { get; private set; }

        public event Action<int> MoneyChanged;

        public void Bootstrap() => ServiceLocator.Register(this);

        internal void ResetForRun()
        {
            Money = 0;
            MoneyChanged?.Invoke(0);
        }

        public void Add(int amount)
        {
            if (amount <= 0 || Money == int.MaxValue)
                return;

            Money += Math.Min(amount, int.MaxValue - Money);
            MoneyChanged?.Invoke(Money);
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Money)
                return false;

            if (amount > 0)
            {
                Money -= amount;
                MoneyChanged?.Invoke(Money);
            }

            return true;
        }

        private void OnDestroy() => ServiceLocator.Unregister(this);
    }
}
