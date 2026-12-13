using UnityEngine;

public sealed class IceZone : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other is CharacterController &&
            other.TryGetComponent(out LegMovement movement))
            movement.IsOnIce = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other is CharacterController &&
            other.TryGetComponent(out LegMovement movement))
            movement.IsOnIce = false;
    }
}