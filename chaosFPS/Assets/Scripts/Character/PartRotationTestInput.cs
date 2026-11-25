
using UnityEngine;

[DefaultExecutionOrder(50)]
public class PartRotationTestInput : MonoBehaviour
{
    public PartRotationController rotationController;

    public float bodyRotationSpeed = 120f;
    public float headRotationSpeed = 120f;
    public float headPitchSpeed = 90f;

    private void Awake()
    {
        if (rotationController == null)
        {
            rotationController =
                GetComponent<PartRotationController>();
        }
    }

    private void Update()
    {
        if (rotationController == null)
            return;

        float bodyInput = 0f;
        float headInput = 0f;
        float pitchInput = 0f;

        // Body rotation
        if (Input.GetKey(KeyCode.J))
            bodyInput -= 1f;

        if (Input.GetKey(KeyCode.L))
            bodyInput += 1f;

        // Head yaw
        if (Input.GetKey(KeyCode.LeftArrow))
            headInput -= 1f;

        if (Input.GetKey(KeyCode.RightArrow))
            headInput += 1f;

        // Head pitch
        if (Input.GetKey(KeyCode.UpArrow))
            pitchInput -= 1f;

        if (Input.GetKey(KeyCode.DownArrow))
            pitchInput += 1f;

        rotationController.RotateBody(
            bodyInput
            * bodyRotationSpeed
            * Time.deltaTime
        );

        rotationController.RotateHead(
            headInput
            * headRotationSpeed
            * Time.deltaTime,

            pitchInput
            * headPitchSpeed
            * Time.deltaTime
        );

        // Reset body and head to leg direction
        if (Input.GetKeyDown(KeyCode.R))
        {
            rotationController.AlignAllParts(
                rotationController.LegYaw
            );
        }
    }
}
