using UnityEngine;
using Mirror;
using Dropecho;
using ChaosFPS.Networking;

[DisallowMultipleComponent]
[RequireComponent(typeof(FootstepEmitter))]
[RequireComponent(typeof(FootstepHistory))]
[RequireComponent(typeof(TeamCharacterNetworkController))]
public sealed class NetworkFootstepRelay : NetworkBehaviour
{
    private FootstepEmitter emitter;
    private FootstepHistory history;
    private TeamCharacterNetworkController character;

    private void Awake()
    {
        emitter = GetComponent<FootstepEmitter>();
        history = GetComponent<FootstepHistory>();
        character = GetComponent<TeamCharacterNetworkController>();
    }

    public override void OnStartServer()
    {
        emitter.FootstepCreated += SendFootstep;
    }

    public override void OnStopServer()
    {
        emitter.FootstepCreated -= SendFootstep;
    }

    [Server]
    private void SendFootstep(FootStepEvent step)
    {
        MatchRoundController round =
            MatchRoundController.Instance;

        if (round == null ||
            round.State != MatchRoundFlowState.RoundActive)
            return;

        ChaosTeam enemyTeam;

        if (character.Team == ChaosTeam.TeamA)
            enemyTeam = ChaosTeam.TeamB;
        else if (character.Team == ChaosTeam.TeamB)
            enemyTeam = ChaosTeam.TeamA;
        else
            return;

        foreach (NetworkConnectionToClient connection
                 in NetworkServer.connections.Values)
        {
            if (connection == null ||
                !connection.isReady ||
                connection.identity == null)
                continue;

            if (!connection.identity.TryGetComponent(
                out NetworkPlayerRoleState player))
                continue;

            // 상대 팀 다리 담당자에게만 발자국 전달
            if (player.IsMatchStarted &&
                player.Role == PlayerRole.Legs &&
                player.Team == enemyTeam)
            {
                TargetReceiveFootprint(
                    connection,
                    step.position,
                    round.RoundNumber
                );
            }
        }
    }

    [TargetRpc]
    private void TargetReceiveFootprint(
        NetworkConnectionToClient target,
        Vector3 position,
        int roundNumber)
    {
        // Host는 이미 서버에서 발자국을 저장했으므로 중복 저장 방지
        if (isServer)
            return;

        MatchRoundController round =
            MatchRoundController.Instance;

        if (round == null ||
            round.RoundNumber != roundNumber)
            return;

        history.RecordFootprint(position);
    }
}