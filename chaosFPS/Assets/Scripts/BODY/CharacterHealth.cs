using System;
using UnityEngine;

namespace ChaosFPS.Torso
{
    public sealed class CharacterHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Transform healthBarAnchor;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public Transform HealthBarAnchor => healthBarAnchor;

        public event Action<int, int> HealthChanged;

        private void Awake()
        {
            CurrentHealth = MaxHealth;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0 || CurrentHealth == 0)
                return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
    }
}
