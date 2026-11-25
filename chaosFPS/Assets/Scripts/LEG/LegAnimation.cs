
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
    }

    private void Update()
    {
        if (legMovement == null || animator == null)
            return;

        float speed = legMovement.CurrentSpeed;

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
