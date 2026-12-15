using UnityEngine;
using Dropecho;

[RequireComponent(typeof(FootStepDetector))]
[RequireComponent(typeof(LegMovement))]
public class FootstepEmitter : MonoBehaviour
{
    [Header("Footstep Settings")]
    [SerializeField, Min(0.1f)]
    private float stepDistance = 2f;

    private FootStepDetector detector;
    private LegMovement legMovement;

    private Vector3 lastPosition;
    private float accumulatedDistance;

    public event System.Action<FootStepEvent> FootstepCreated;

    private void Awake()
    {
        detector = GetComponent<FootStepDetector>();
        legMovement = GetComponent<LegMovement>();

        // 자동 감지 대신 수동 감지 사용
        detector.autoDetectFootSteps = false;
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
        accumulatedDistance = 0f;

        detector.OnFootStep.AddListener(OnFootstep);
    }

    private void OnDisable()
    {
        detector.OnFootStep.RemoveListener(OnFootstep);
    }

    private void LateUpdate()
    {
        Vector3 movement = transform.position - lastPosition;

        // 높이 변화는 이동 거리에 포함하지 않음
        movement.y = 0f;

        float movedDistance = movement.magnitude;

        lastPosition = transform.position;

        // 순간이동에 의한 거리 변화는 제외
        if (movedDistance > 3f)
        {
            accumulatedDistance = 0f;
            return;
        }

        // 공중에서는 발자국 생성하지 않음
        if (!legMovement.IsGrounded)
            return;

        accumulatedDistance += movedDistance;

        // 설정한 거리만큼 이동했을 때 발자국 생성
        if (accumulatedDistance >= stepDistance)
        {
            accumulatedDistance -= stepDistance;

            // unity_footstep의 수동 이벤트 호출
            detector.FootStep();
        }
    }

    private void OnFootstep(FootStepEvent step)
    {
        Debug.Log($"[Footstep] Position: {step.position}");

        Debug.DrawRay(
            step.position,
            Vector3.up * 0.5f,
            Color.yellow,
            1.5f
        );

        FootstepCreated?.Invoke(step);
    }
}