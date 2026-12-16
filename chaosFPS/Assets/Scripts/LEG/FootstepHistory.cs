using System.Collections.Generic;
using UnityEngine;
using Dropecho;
using Mirror;
using ChaosFPS.Networking;

[RequireComponent(typeof(FootstepEmitter))]
public class FootstepHistory : MonoBehaviour
{
    [SerializeField, Min(0.1f)]
    private float lifetime = 6f;

    public struct Footprint
    {
        public Vector3 position;
        public float expireTime;
    }

    private readonly List<Footprint> footprints =
        new List<Footprint>();

    public IReadOnlyList<Footprint> Footprints =>
        footprints;

    private FootstepEmitter emitter;

    private int lastRoundNumber = -1;

    private void Awake()
    {
        emitter = GetComponent<FootstepEmitter>();
    }

    private void OnEnable()
    {
        emitter.FootstepCreated += AddFootprint;
    }

    private void OnDisable()
    {
        emitter.FootstepCreated -= AddFootprint;
        footprints.Clear();
    }

    private void AddFootprint(FootStepEvent step)
    {
        RecordFootprint(step.position);
    }

    public void RecordFootprint(Vector3 position)
    {
        if (!PrepareHistory())
            return;

        footprints.Add(new Footprint
        {
            position = position,
            expireTime = Time.time + lifetime
        });
    }

    private bool PrepareHistory()
    {
        // 오프라인에서는 기존 기능 유지
        if (!NetworkServer.active && !NetworkClient.active)
            return true;

        MatchRoundController round =
            MatchRoundController.Instance;

        if (round == null ||
            round.State != MatchRoundFlowState.RoundActive)
        {
            footprints.Clear();
            lastRoundNumber = -1;
            return false;
        }

        // 라운드가 변경되면 이전 발자국 제거
        if (lastRoundNumber != round.RoundNumber)
        {
            lastRoundNumber = round.RoundNumber;
            footprints.Clear();
        }

        return true;
    }

    private void Update()
    {
        if (!PrepareHistory())
            return;

        footprints.RemoveAll(
            footprint => Time.time >= footprint.expireTime
        );
    }

    public void ConsumeAt(int index)
    {
        footprints.RemoveAt(index);
    }
}