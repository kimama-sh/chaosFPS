using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LegsCollisionFlash : MonoBehaviour
{
    [SerializeField] private Camera silhouetteCamera;
    [SerializeField] private Image impactMarker;
    [SerializeField] private LayerMask impactLayers = ~0;
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.4f;

    private const float ContactGap = 0.15f;

    private Collider lastWall;
    private float lastContactTime = float.NegativeInfinity;
    private float flashTime = float.NegativeInfinity;
    private Vector3 impactPoint;
    private Color markerColor;

    private void OnEnable()
    {
        lastWall = null;
        lastContactTime = float.NegativeInfinity;
        flashTime = float.NegativeInfinity;

        if (impactMarker != null)
        {
            markerColor = impactMarker.color;
            impactMarker.raycastTarget = false;
            impactMarker.enabled = false;
        }
    }

    private void OnDisable()
    {
        if (impactMarker != null)
        {
            impactMarker.color = markerColor;
            impactMarker.enabled = false;
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        ShowImpact(hit.collider, hit.point, hit.normal);
    }

    private void OnCollisionEnter(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);

            if (ShowImpact(contact.otherCollider, contact.point, contact.normal))
                return;
        }
    }

    private bool ShowImpact(Collider other, Vector3 point, Vector3 normal)
    {
        if (!isActiveAndEnabled || silhouetteCamera == null || impactMarker == null ||
            other == null || (impactLayers.value & (1 << other.gameObject.layer)) == 0 ||
            Mathf.Abs(normal.y) > 0.55f)
            return false;

        float now = Time.time;
        bool continuingContact = other == lastWall && now - lastContactTime < ContactGap;
        lastWall = other;
        lastContactTime = now;

        if (!continuingContact)
        {
            impactPoint = point;
            flashTime = now;
        }

        return true;
    }

    private void LateUpdate()
    {
        if (silhouetteCamera == null || impactMarker == null)
            return;

        float remaining = 1f - (Time.time - flashTime) / fadeDuration;
        if (remaining <= 0f)
        {
            impactMarker.enabled = false;
            return;
        }

        Vector3 viewport = silhouetteCamera.WorldToViewportPoint(impactPoint);
        if (viewport.z <= 0f)
        {
            impactMarker.enabled = false;
            return;
        }

        Vector2 anchor = new Vector2(
            Mathf.Clamp(viewport.x, 0.06f, 0.94f),
            Mathf.Clamp(viewport.y, 0.06f, 0.94f));

        RectTransform markerRect = impactMarker.rectTransform;
        markerRect.anchorMin = anchor;
        markerRect.anchorMax = anchor;
        markerRect.anchoredPosition = Vector2.zero;

        Color color = markerColor;
        color.a *= Mathf.Clamp01(remaining);
        impactMarker.color = color;
        impactMarker.enabled = true;
    }
}
