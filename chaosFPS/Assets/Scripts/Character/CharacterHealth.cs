
using System;
using UnityEngine;

namespace ChaosFPS.Body
{
    public sealed class CharacterHealth : MonoBehaviour
    {
        [SerializeField, Min(1)]
        private int maxHealth = 100;

        [SerializeField]
        private Transform healthBarAnchor;

        [Header("Death Settings")]
        [SerializeField]
        private bool deactivateOnDeath = true;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public Transform HealthBarAnchor => healthBarAnchor;

        public bool IsDead => CurrentHealth <= 0;

        public event Action<int, int> HealthChanged;
        public event Action Died;

        private void Awake()
        {
            CurrentHealth = MaxHealth;

            HealthChanged?.Invoke(
                CurrentHealth, MaxHealth
            );
        }

        public void TakeDamage(int damage)
        {
            if (damage <= 0 || IsDead)
                return;

            SetHealth(Mathf.Max(0, CurrentHealth - damage));
        }

        internal void ApplyNetworkHealth(int value)
        {
            SetHealth(Mathf.Clamp(value, 0, MaxHealth));
        }

        private void SetHealth(int value)
        {
            if (CurrentHealth == value)
                return;

            CurrentHealth = value;

            HealthChanged?.Invoke(
                CurrentHealth, MaxHealth
            );

            if (IsDead)
            {
                Die();
            }
        }

        private void Die()
        {
            Debug.Log(
                $"[Death] {gameObject.name} is dead.",
                this
            );

            Died?.Invoke();

            if (deactivateOnDeath)
            {
                gameObject.SetActive(false);
            }
        }

        public void ResetHealth()
        {
            CurrentHealth = MaxHealth;

            HealthChanged?.Invoke(
                CurrentHealth, MaxHealth
            );
        }
    }
}
