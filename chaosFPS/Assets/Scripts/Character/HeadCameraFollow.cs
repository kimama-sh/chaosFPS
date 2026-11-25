
using UnityEngine;

public class HeadCameraFollow : MonoBehaviour
{
    [SerializeField]
    private PartRotationController partRotation;

    private void LateUpdate()
    {
        if (partRotation == null)
            return;

        transform.rotation = Quaternion.Euler(
            0f,
            partRotation.HeadYaw,
            0f
        );
    }
}
