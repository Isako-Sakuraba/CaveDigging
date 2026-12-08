using System;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int _maxHealth = 100;

        public int MaxHealth => _maxHealth;
        public int CurrentHealth { get; private set; }

        public event Action<int> HealthChanged;
        public event Action<int> Damaged;
        public event Action<int> Healed;
        public event Action Died;

        private void Awake()
        {
            CurrentHealth = MaxHealth;
            HealthChanged?.Invoke(CurrentHealth);
        }

        public void Damage(int amount)
        {
            if (amount <= 0 || CurrentHealth <= 0)
                return;

            int damage = Mathf.Min(amount, CurrentHealth);
            CurrentHealth -= damage;
            bool died = CurrentHealth == 0;
            HealthChanged?.Invoke(CurrentHealth);
            Damaged?.Invoke(damage);

            if (died)
                Died?.Invoke();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || CurrentHealth <= 0 || CurrentHealth == MaxHealth)
                return;

            int healing = Mathf.Min(amount, MaxHealth - CurrentHealth);
            CurrentHealth += healing;
            HealthChanged?.Invoke(CurrentHealth);
            Healed?.Invoke(healing);
        }
    }
}
