using System.Collections.Generic;
using ChaosFPS.Networking;
using UnityEngine;

// Shared mud-area effect: authored map zones and thrown mud use this component.
// Never overwrite/restore TerrainSpeedMultiplier: map terrain updates it every frame.
public sealed class MudZone : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float speedMultiplier = 0.6f;
    private static readonly HashSet<MudZone> activeZones = new HashSet<MudZone>();
    private Collider volume;
    private bool runtimeDisc;
    private float discRadius;
    private Vector3 discNormal = Vector3.up;

    private void OnEnable()
    {
        volume = GetComponent<Collider>();
        activeZones.Add(this);
    }
    private void OnDisable() => activeZones.Remove(this);
    private void OnDestroy() => activeZones.Remove(this);

    public void ConfigureThrownArea(float multiplier, float radius, Vector3 normal)
    {
        speedMultiplier = Mathf.Clamp01(multiplier);
        discRadius = Mathf.Max(0.1f, radius);
        discNormal = normal.normalized;
        runtimeDisc = true;
    }

    public static float CombineSpeedMultipliers(float terrainMultiplier, float areaMultiplier)
    {
        return Mathf.Min(Mathf.Max(0f, terrainMultiplier), Mathf.Max(0f, areaMultiplier));
    }

    public static float GetEffectiveMultiplier(LegMovement movement, float terrainMultiplier)
    {
        if (movement == null) return Mathf.Max(0f, terrainMultiplier);
        var controller = movement.GetComponent<CharacterController>();
        Vector3 feet = controller != null
            ? new Vector3(controller.bounds.center.x, controller.bounds.min.y + 0.1f, controller.bounds.center.z)
            : movement.transform.position + Vector3.up * 0.1f;
        float effective = Mathf.Max(0f, terrainMultiplier);
        foreach (var zone in activeZones)
        {
            if (zone != null && zone.isActiveAndEnabled && zone.Contains(feet, movement.transform))
                effective = CombineSpeedMultipliers(effective, zone.speedMultiplier);
        }
        return effective;
    }

    private bool Contains(Vector3 feet, Transform actor)
    {
        if (!runtimeDisc)
        {
            return volume != null && volume.enabled &&
                (volume.ClosestPoint(feet) - feet).sqrMagnitude < 0.0001f;
        }
        Vector3 delta = feet - transform.position;
        if (Mathf.Abs(Vector3.Dot(delta, discNormal)) > 0.75f ||
            Vector3.ProjectOnPlane(delta, discNormal).sqrMagnitude > discRadius * discRadius)
            return false;
        // A circular thrown area does not slow actors through a wall or another floor.
        Vector3 start = transform.position + discNormal * 0.2f;
        Vector3 end = feet + Vector3.up * 0.1f;
        Vector3 ray = end - start;
        if (ray.sqrMagnitude < 0.0001f) return true;
        foreach (var hit in Physics.RaycastAll(start, ray.normalized, ray.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(actor) ||
                hit.collider.GetComponentInParent<TeamCharacterNetworkController>() != null ||
                hit.collider.GetComponentInParent<ChaosFPS.Body.MudBallProjectile>() != null ||
                hit.collider.GetComponentInParent<ChaosFPS.Body.GrenadeProjectile>() != null)
                continue;
            return false;
        }
        return true;
    }
}
