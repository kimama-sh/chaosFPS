using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class NetworkPlayerRoleState : NetworkBehaviour
    {
        private const int PlayersPerTeam = 3;

        // 서버에서 현재 접속 중인 플레이어 역할 상태를 추적
        private static readonly List<NetworkPlayerRoleState> ServerPlayers =
            new List<NetworkPlayerRoleState>();

        [SyncVar]
        private ChaosTeam team = ChaosTeam.Unassigned;

        [SyncVar]
        private PlayerRole role = PlayerRole.Unassigned;

        public ChaosTeam Team => team;
        public PlayerRole Role => role;

        public override void OnStartServer()
        {
            ServerPlayers.RemoveAll(player => player == null);

            int teamACount = CountTeam(ChaosTeam.TeamA);
            int teamBCount = CountTeam(ChaosTeam.TeamB);

            // 먼저 들어온 세 명은 TeamA, 다음 세 명은 TeamB
            if (teamACount < PlayersPerTeam)
            {
                team = ChaosTeam.TeamA;
            }
            else if (teamBCount < PlayersPerTeam)
            {
                team = ChaosTeam.TeamB;
            }
            else
            {
                Debug.LogWarning("[Lobby] 모든 팀 슬롯이 찼습니다.");
                connectionToClient?.Disconnect();
                return;
            }

            role = PlayerRole.Unassigned;
            ServerPlayers.Add(this);

            Debug.Log($"[Lobby] Player {netId} assigned to {team}");
        }

        public override void OnStopServer()
        {
            ServerPlayers.Remove(this);
        }

        /// <summary>
        /// 로컬 플레이어가 역할 선택을 요청할 때 호출합니다.
        /// 최종 승인 여부는 서버가 결정합니다.
        /// </summary>
        public void RequestRole(PlayerRole requestedRole)
        {
            if (!isLocalPlayer)
                return;

            CmdSelectRole(requestedRole);
        }

        [Command]
        private void CmdSelectRole(PlayerRole requestedRole)
        {
            if (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB)
                return;

            if (!IsSelectableRole(requestedRole) &&
                requestedRole != PlayerRole.Unassigned)
                return;

            // 같은 팀에서 이미 다른 플레이어가 선택한 역할이면 거부
            if (requestedRole != PlayerRole.Unassigned)
            {
                foreach (NetworkPlayerRoleState player in ServerPlayers)
                {
                    if (player == null || player == this)
                        continue;

                    if (player.team == team && player.role == requestedRole)
                    {
                        Debug.Log(
                            $"[Lobby] {requestedRole} is already taken in {team}");
                        return;
                    }
                }
            }

            role = requestedRole;
            Debug.Log($"[Lobby] Player {netId} selected {role}");
        }

        private static int CountTeam(ChaosTeam targetTeam)
        {
            int count = 0;

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                if (player != null && player.team == targetTeam)
                    count++;
            }

            return count;
        }

        private static bool IsSelectableRole(PlayerRole candidate)
        {
            return candidate == PlayerRole.Head
                || candidate == PlayerRole.Body
                || candidate == PlayerRole.Legs;
        }
    }
}
