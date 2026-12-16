using UnityEngine;

public class LegAnimation : MonoBehaviour
{
    [Header("References")]
    public LegMovement legMovement;
    public Animator animator;

    [Header("Animation Settings")]
    public float smoothTime = 0.1f;

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private NetworkLegSpeed networkLegSpeed;
    private bool useExternalSpeed;
    private float externalSpeed;

    private void Awake()
    {
        if (legMovement == null)
        {
            legMovement = GetComponent<LegMovement>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
        }

        networkLegSpeed = GetComponent<NetworkLegSpeed>();
    }

    public void SetExternalSpeed(float speed)
    {
        useExternalSpeed = true;
        externalSpeed = Mathf.Max(0f, speed);
    }

    public void ClearExternalSpeed()
    {
        useExternalSpeed = false;
        externalSpeed = 0f;
    }

    private void Update()
    {
        if (legMovement == null || animator == null)
            return;

        float speed = legMovement.CurrentSpeed;

        if (useExternalSpeed)
        {
            speed = externalSpeed;
        }
        else if (networkLegSpeed != null &&
                 networkLegSpeed.isClient &&
                 !networkLegSpeed.isServer)
        {
            speed = networkLegSpeed.CurrentSpeed;
        }

        if (speed < 0.05f)
        {
            animator.SetFloat(SpeedHash, 0f);
        }
        else
        {
            animator.SetFloat(
                SpeedHash,
                speed,
                smoothTime,
                Time.deltaTime
            );
        }
    }
}