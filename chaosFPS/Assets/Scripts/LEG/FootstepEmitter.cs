using UnityEngine;
using Dropecho;
using Mirror;
using ChaosFPS.Networking;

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

    private int lastRoundNumber = -1;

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
        // 온라인에서는 서버의 실제 팀 캐릭터만 감지
        if (NetworkServer.active || NetworkClient.active)
        {
            MatchRoundController round =
                MatchRoundController.Instance;

            if (!NetworkServer.active ||
                round == null ||
                round.State != MatchRoundFlowState.RoundActive ||
                !TryGetComponent<TeamCharacterNetworkController>(
                    out var character) ||
                !character.isServer ||
                !legMovement.isActiveAndEnabled)
            {
                lastPosition = transform.position;
                accumulatedDistance = 0f;
                return;
            }

            // 새로운 라운드에서 이동 거리 초기화
            if (lastRoundNumber != round.RoundNumber)
            {
                lastRoundNumber = round.RoundNumber;
                lastPosition = transform.position;
                accumulatedDistance = 0f;
                return;
            }
        }

        Vector3 movement = transform.position - lastPosition;

        movement.y = 0f;

        float movedDistance = movement.magnitude;

        lastPosition = transform.position;

        // 순간이동은 발자국 생성에서 제외
        if (movedDistance > 3f)
        {
            accumulatedDistance = 0f;
            return;
        }

        // 공중에서는 발자국 생성하지 않음
        if (!legMovement.IsGrounded)
            return;

        accumulatedDistance += movedDistance;

        if (accumulatedDistance >= stepDistance)
        {
            accumulatedDistance -= stepDistance;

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