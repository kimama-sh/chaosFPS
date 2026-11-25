
using UnityEngine;
using UnityEngine.UI;

namespace ChaosFPS.Body
{
    [RequireComponent(typeof(Slider))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class TargetHealthBar : MonoBehaviour
    {
        [SerializeField]
        private CharacterHealth health;

        [SerializeField]
        private RoleCameraController roleCamera;

        private Slider slider;
        private CanvasGroup canvasGroup;

        private void Awake()
        {
            slider = GetComponent<Slider>();
            canvasGroup = GetComponent<CanvasGroup>();

            slider.minValue = 0f;
            slider.maxValue = 1f;
        }

        private void OnEnable()
        {
            if (health == null)
                return;

            health.HealthChanged += Refresh;

            Refresh(
                health.CurrentHealth,
                health.MaxHealth
            );
        }

        private void OnDisable()
        {
            if (health != null)
                health.HealthChanged -= Refresh;
        }

        private void LateUpdate()
        {
            if (roleCamera == null)
            {
                canvasGroup.alpha = 0f;
                return;
            }

            bool isHeadView =
                roleCamera.CurrentView ==
                RoleCameraController.ViewRole.Head;

            canvasGroup.alpha = isHeadView ? 1f : 0f;

            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        private void Refresh(int current, int max)
        {
            slider.SetValueWithoutNotify(
                max > 0 ? (float)current / max : 0f
            );
        }
    }
}
