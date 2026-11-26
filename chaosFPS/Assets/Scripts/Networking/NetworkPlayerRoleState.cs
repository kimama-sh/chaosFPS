using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class NetworkPlayerRoleState : NetworkBehaviour
    {
        private TeamCharacterNetworkController localHeadViewCharacter;
        private RoleCameraController localBodyView;
        private ChaosTeam lastLocalViewTeam = ChaosTeam.Unassigned;
        private PlayerRole lastLocalViewRole = PlayerRole.Unassigned;
        private bool hasLocalViewState;

        private const int PlayersPerTeam = 3;
        private const float InputChangeThreshold = 0.001f;

        private static readonly List<NetworkPlayerRoleState> ServerPlayers =
            new List<NetworkPlayerRoleState>();

        [SyncVar]
        private ChaosTeam team = ChaosTeam.Unassigned;

        [SyncVar]
        private PlayerRole role = PlayerRole.Unassigned;

        // 서버에서 유지하는 현재 Head 입력값
        private float serverHeadYawInput;
        private float serverBodyYawInput;
        private float lastSentBodyYawInput;

        // 로컬 입력을 바꿀 때만 서버에 전송하기 위한 값
        private float lastSentHeadYawInput;
        private bool hasSentHeadYawInput;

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
            serverHeadYawInput = 0f;
            serverBodyYawInput = 0f;

            ServerPlayers.Add(this);

            Debug.Log(
                $"[Lobby] Player {netId} assigned to {team}"
            );
        }

        public override void OnStopServer()
        {
            ServerPlayers.Remove(this);
        }

        private void Update()
        {
            if (isServer)
            {
                ServerTickHeadInput();
                ServerTickBodyInput();
            }

            if (!isLocalPlayer || !NetworkClient.active)
                return;

            UpdateLocalRoleView();
            UpdateLocalHeadInput();
            UpdateLocalBodyInput();
        }

        private void ClearLocalBodyView()
        {
            if (localBodyView == null)
                return;

            localBodyView.SetTeamBodyView(null);
            localBodyView = null;
        }

        private void UpdateLocalRoleView()
        {
            bool roleStateChanged =
                !hasLocalViewState ||
                team != lastLocalViewTeam ||
                role != lastLocalViewRole;

            if (roleStateChanged)
            {
                ClearLocalBodyView();

                if (localHeadViewCharacter != null)
                {
                    localHeadViewCharacter.SetLocalHeadView(false);
                    localHeadViewCharacter = null;
                }

                lastLocalViewTeam = team;
                lastLocalViewRole = role;
                hasLocalViewState = true;
            }

            if (role == PlayerRole.Body)
            {
                if (localBodyView != null)
                    return;

                var character = TeamCharacterNetworkController.FindClientTeam(team);
                if (character == null || character.BodyAim == null ||
                    character.BodyAim.ViewCamera == null)
                    return;

                foreach (var controller in FindObjectsOfType<RoleCameraController>())
                {
                    if (!controller.isActiveAndEnabled ||
                        controller.gameObject.scene != character.gameObject.scene)
                        continue;

                    localBodyView = controller;
                    localBodyView.SetTeamBodyView(character.BodyAim.ViewCamera);
                    break;
                }

                return;
            }

            if (role != PlayerRole.Head ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
            {
                return;
            }

            // 캐릭터 씬 오브젝트가 플레이어 상태보다 늦게 준비될 수 있으므로,
            // 찾을 때까지 다음 프레임에 다시 검색함.
            if (localHeadViewCharacter != null)
                return;

            localHeadViewCharacter =
                TeamCharacterNetworkController.FindClientTeam(team);

            if (localHeadViewCharacter != null)
                localHeadViewCharacter.SetLocalHeadView(true);
        }

        public override void OnStopClient()
        {
            ClearLocalBodyView();

            if (localHeadViewCharacter != null)
            {
                localHeadViewCharacter.SetLocalHeadView(false);
                localHeadViewCharacter = null;
            }
        }

        private void UpdateLocalHeadInput()
        {
            float yawInput = 0f;

            if (role == PlayerRole.Head)
            {
                if (Input.GetKey(KeyCode.LeftArrow))
                    yawInput -= 1f;

                if (Input.GetKey(KeyCode.RightArrow))
                    yawInput += 1f;
            }

            if (!hasSentHeadYawInput ||
                Mathf.Abs(yawInput - lastSentHeadYawInput) >
                InputChangeThreshold)
            {
                CmdSetHeadYawInput(yawInput);

                lastSentHeadYawInput = yawInput;
                hasSentHeadYawInput = true;
            }
        }

        [Command]
        private void CmdSetHeadYawInput(float input)
        {
            if (float.IsNaN(input) || float.IsInfinity(input))
                return;

            // 0 입력은 역할 변경·키 해제 때 허용해 서버 입력을 정지함.
            if (Mathf.Abs(input) > InputChangeThreshold &&
                role != PlayerRole.Head)
            {
                return;
            }

            if (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB)
            {
                serverHeadYawInput = 0f;
                return;
            }

            serverHeadYawInput =
                role == PlayerRole.Head
                    ? Mathf.Clamp(input, -1f, 1f)
                    : 0f;
        }

        [Server]
        private void ServerTickHeadInput()
        {
            if (role != PlayerRole.Head ||
                (team != ChaosTeam.TeamA &&
                 team != ChaosTeam.TeamB) ||
                Mathf.Abs(serverHeadYawInput) <= InputChangeThreshold)
            {
                return;
            }

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindServerTeam(team);

            if (character == null)
                return;

            character.ServerApplyHeadYawInput(
                serverHeadYawInput,
                Time.deltaTime
            );
        }

        private void UpdateLocalBodyInput()
        {
            float input = 0f;

            if (role == PlayerRole.Body &&
                localBodyView != null &&
                !NetworkLobbyPanel.IsTyping)
            {
                if (Input.GetKey(KeyCode.J))
                    input -= 1f;

                if (Input.GetKey(KeyCode.L))
                    input += 1f;
            }

            if (input == lastSentBodyYawInput)
                return;

            lastSentBodyYawInput = input;
            CmdSetBodyYawInput(input);
        }

        [Command]
        private void CmdSetBodyYawInput(float input)
        {
            if (float.IsNaN(input) || float.IsInfinity(input))
                return;

            bool hasTeam = team == ChaosTeam.TeamA || team == ChaosTeam.TeamB;
            serverBodyYawInput = role == PlayerRole.Body && hasTeam
                ? Mathf.Clamp(input, -1f, 1f)
                : 0f;
        }

        [Server]
        private void ServerTickBodyInput()
        {
            if (role != PlayerRole.Body ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB) ||
                serverBodyYawInput == 0f)
                return;

            var character = TeamCharacterNetworkController.FindServerTeam(team);
            if (character != null)
                character.ServerApplyBodyYawInput(serverBodyYawInput, Time.deltaTime);
        }

        public void RequestRole(PlayerRole requestedRole)
        {
            if (!isLocalPlayer)
                return;

            CmdSelectRole(requestedRole);
        }

        [Command]
        private void CmdSelectRole(PlayerRole requestedRole)
        {
            if (team != ChaosTeam.TeamA &&
                team != ChaosTeam.TeamB)
            {
                return;
            }

            if (!IsSelectableRole(requestedRole) &&
                requestedRole != PlayerRole.Unassigned)
            {
                return;
            }

            if (requestedRole != PlayerRole.Unassigned)
            {
                foreach (NetworkPlayerRoleState player in ServerPlayers)
                {
                    if (player == null || player == this)
                        continue;

                    if (player.team == team && player.role == requestedRole)
                    {
                        Debug.Log(
                            $"[Lobby] {requestedRole} is already taken in {team}"
                        );
                        return;
                    }
                }
            }

            // 역할을 바꾸거나 취소할 때 이전 입력이 계속 적용되지 않게 함.
            if (role != requestedRole)
            {
                serverHeadYawInput = 0f;
                serverBodyYawInput = 0f;
            }

            role = requestedRole;

            Debug.Log(
                $"[Lobby] Player {netId} selected {role}"
            );
        }

        public bool IsRoleTakenByTeammate(PlayerRole requestedRole)
        {
            if (team == ChaosTeam.Unassigned || !IsSelectableRole(requestedRole))
                return false;

            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                NetworkPlayerRoleState other =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (other == null || other == this)
                    continue;

                if (other.Team == Team && other.Role == requestedRole)
                    return true;
            }

            return false;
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
            return candidate == PlayerRole.Head ||
                   candidate == PlayerRole.Body ||
                   candidate == PlayerRole.Legs;
        }
    }
}