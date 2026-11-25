using UnityEngine;

namespace ChaosFPS.Torso
{
    [DefaultExecutionOrder(200)]
    public sealed class EnemyHitHealthBar : MonoBehaviour
    {
        [SerializeField] private RectTransform bar;
        [SerializeField] private RectTransform damageFill;
        [SerializeField] private RectTransform healthFill;
        [SerializeField, Min(0f)] private float damageHold = 0.25f;
        [SerializeField, Min(0.01f)] private float damageShrinkDuration = 0.35f;
        [SerializeField, Min(0f)] private float showDuration = 1.4f;

        private RectTransform canvasRect;
        private Camera viewCamera;
        private Transform anchor;
        private float healthRatio;
        private float trailStartRatio;
        private float hitTime;

        private float VisibleDuration => Mathf.Max(showDuration, damageHold + damageShrinkDuration);

        private void Awake()
        {
            canvasRect = (RectTransform)transform;
            Hide();
        }

        public void ShowHit(Camera camera, Transform targetAnchor, int previousHp, int currentHp, int maxHp)
        {
            if (camera == null || targetAnchor == null || maxHp <= 0 || currentHp >= previousHp)
                return;

            float now = Time.unscaledTime;
            float previousRatio = Mathf.Clamp01((float)previousHp / maxHp);
            float elapsed = now - hitTime;
            if (anchor == targetAnchor && elapsed < VisibleDuration)
                previousRatio = Mathf.Max(previousRatio, GetTrailRatio(elapsed));

            viewCamera = camera;
            anchor = targetAnchor;
            healthRatio = Mathf.Clamp01((float)currentHp / maxHp);
            trailStartRatio = previousRatio;
            hitTime = now;
        }

        public void Hide()
        {
            anchor = null;
            viewCamera = null;
            if (bar != null)
                bar.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            float elapsed = Time.unscaledTime - hitTime;
            if (anchor == null || viewCamera == null || !viewCamera.isActiveAndEnabled ||
                elapsed >= VisibleDuration)
            {
                if (viewCamera != null || bar.gameObject.activeSelf)
                    Hide();
                return;
            }

            Vector3 screen = viewCamera.WorldToScreenPoint(anchor.position);
            if (screen.z <= 0f || !viewCamera.pixelRect.Contains((Vector2)screen) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, screen, null, out Vector2 position))
            {
                bar.gameObject.SetActive(false);
                return;
            }

            bar.localPosition = new Vector3(position.x, position.y, 0f);
            SetWidth(damageFill, GetTrailRatio(elapsed));
            SetWidth(healthFill, healthRatio);
            bar.gameObject.SetActive(true);
        }

        private float GetTrailRatio(float elapsed)
        {
            float progress = Mathf.Clamp01((elapsed - damageHold) / damageShrinkDuration);
            return Mathf.Lerp(trailStartRatio, healthRatio, progress);
        }

        private static void SetWidth(RectTransform fill, float ratio)
        {
            Vector2 anchorMax = fill.anchorMax;
            anchorMax.x = ratio;
            fill.anchorMax = anchorMax;
        }
    }
}
