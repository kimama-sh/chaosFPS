
using UnityEngine;

[DefaultExecutionOrder(100)]
public class PartRotationController : MonoBehaviour
{
    [Header("References")]
    public LegMovement legMovement;
    public Transform bodyTarget;
    public Transform headTarget;

    [Header("Head Settings")]
    public float minHeadPitch = -60f;
    public float maxHeadPitch = 60f;

    [Header("Current Angles")]
    [SerializeField] private float bodyYaw;
    [SerializeField] private float headYaw;
    [SerializeField] private float headPitch;

    public float LegYaw => legMovement.LegYaw;
    public float BodyYaw => bodyYaw;
    public float HeadYaw => headYaw;
    public float HeadPitch => headPitch;

    // Relative angles
    public float HeadRelativeToLegs =>
        Mathf.DeltaAngle(LegYaw, headYaw);

    public float BodyRelativeToLegs =>
        Mathf.DeltaAngle(LegYaw, bodyYaw);

    public float BodyRelativeToHead =>
        Mathf.DeltaAngle(headYaw, bodyYaw);

    public float LegsRelativeToHead =>
        Mathf.DeltaAngle(headYaw, LegYaw);

    private Quaternion bodyInitialOffset;
    private Quaternion headInitialOffset;

    private void Awake()
    {
        if (legMovement == null)
            legMovement = GetComponent<LegMovement>();
    }

    private void Start()
    {
        if (legMovement == null ||
            bodyTarget == null ||
            headTarget == null)
        {
            Debug.LogError(
                "PartRotationController: Missing references."
            );

            enabled = false;
            return;
        }

        float initialYaw = legMovement.LegYaw;

        bodyYaw = initialYaw;
        headYaw = initialYaw;
        headPitch = 0f;

        Quaternion initialRotation =
            Quaternion.Euler(0f, initialYaw, 0f);

        bodyInitialOffset =
            Quaternion.Inverse(initialRotation)
            * bodyTarget.rotation;

        headInitialOffset =
            Quaternion.Inverse(initialRotation)
            * headTarget.rotation;

        ApplyRotation();
    }

    private void Update()
    {
        ApplyRotation();
    }

    public void RotateBody(float amount)
    {
        bodyYaw = Mathf.Repeat(
            bodyYaw + amount, 360f
        );
    }

    public void RotateHead(
        float yawAmount,
        float pitchAmount)
    {
        headYaw = Mathf.Repeat(
            headYaw + yawAmount, 360f
        );

        headPitch = Mathf.Clamp(
            headPitch + pitchAmount,
            minHeadPitch,
            maxHeadPitch
        );
    }

    public void SetBodyYaw(float yaw)
    {
        bodyYaw = Mathf.Repeat(yaw, 360f);
    }

    public void SetHeadRotation(
        float yaw,
        float pitch)
    {
        headYaw = Mathf.Repeat(yaw, 360f);

        headPitch = Mathf.Clamp(
            pitch,
            minHeadPitch,
            maxHeadPitch
        );
    }

    public void AlignAllParts(float yaw)
    {
        bodyYaw = Mathf.Repeat(yaw, 360f);
        headYaw = bodyYaw;
        headPitch = 0f;
    }

    private void ApplyRotation()
    {
        bodyTarget.rotation =
            Quaternion.Euler(0f, bodyYaw, 0f)
            * bodyInitialOffset;

        headTarget.rotation =
            Quaternion.Euler(0f, headYaw, 0f)
            * Quaternion.Euler(headPitch, 0f, 0f)
            * headInitialOffset;
    }
}
