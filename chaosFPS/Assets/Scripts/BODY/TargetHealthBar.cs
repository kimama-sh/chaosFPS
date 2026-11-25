using UnityEngine;
using UnityEngine.UI;

namespace ChaosFPS.Torso
{
    [RequireComponent(typeof(Slider))]
    public sealed class TargetHealthBar : MonoBehaviour
    {
        [SerializeField] private CharacterHealth health;

        private Slider slider;

        private void Awake()
        {
            slider = GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
        }

        private void OnEnable()
        {
            if (health == null)
                return;

            health.HealthChanged += Refresh;
            Refresh(health.CurrentHealth, health.MaxHealth);
        }

        private void OnDisable()
        {
            if (health != null)
                health.HealthChanged -= Refresh;
        }

        private void Refresh(int current, int max)
        {
            slider.SetValueWithoutNotify((float)current / max);
        }
    }
}