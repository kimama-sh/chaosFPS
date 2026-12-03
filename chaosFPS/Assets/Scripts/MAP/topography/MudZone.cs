using System.Collections.Generic;
using UnityEngine;

public sealed class MudZone : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float speedMultiplier = 0.6f;

    private readonly Dictionary<LegMovement, float> previousMultipliers = new();

    private void OnTriggerEnter(Collider other)
    {
        if (!(other is CharacterController) ||
            !other.TryGetComponent(out LegMovement movement) ||
            previousMultipliers.ContainsKey(movement))
            return;

        previousMultipliers.Add(movement, movement.TerrainSpeedMultiplier);
        movement.TerrainSpeedMultiplier *= speedMultiplier;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!(other is CharacterController) ||
            !other.TryGetComponent(out LegMovement movement) ||
            !previousMultipliers.TryGetValue(movement, out float previous))
            return;

        movement.TerrainSpeedMultiplier = previous;
        previousMultipliers.Remove(movement);
    }

    private void OnDisable()
    {
        foreach (var entry in previousMultipliers)
        {
            if (entry.Key != null)
                entry.Key.TerrainSpeedMultiplier = entry.Value;
        }

        previousMultipliers.Clear();
    }
}