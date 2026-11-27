using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class NetworkPlayerRoleState : NetworkBehaviour
    {
        private const int PlayersPerTeam = 3;
        private const int MaxPlayers = 6;
        private const float InputChangeThreshold = 0.001f;
        private const float LegInputTimeout = 0.75f;

        private static readonly List<NetworkPlayerRoleState> ServerPlayers =
            new List<NetworkPlayerRoleState>();

        private TeamCharacterNetworkController localHeadViewCharacter;
        private RoleCameraController localBodyView;

        private ChaosTeam lastLocalViewTeam = ChaosTeam.Unassigned;
        private PlayerRole lastLocalViewRole = PlayerRole.Unassigned;
        private bool lastLocalViewMatchStarted;
        private bool hasLocalViewState;

        [SyncVar]
        private ChaosTeam team = ChaosTeam.Unassigned;

        [SyncVar]
        private PlayerRole role = PlayerRole.Unassigned;

        [SyncVar]
        private bool matchStarted;

        private float serverHeadYawInput;
        private float serverBodyYawInput;

        private float lastSentHeadYawInput;
        private float lastSentBodyYawInput;
        private bool hasSentHeadYawInput;

        private LegInputData serverLegInput;
        private bool serverPendingJump;
        private float serverLegInputUpdatedAt;

        public ChaosTeam Team => team;
        public PlayerRole Role => role;
        public bool IsMatchStarted => matchStarted;

        // 오프라인 테스트는 계속 허용하고, 네트워크 게임에서는
        // 로컬 플레이어의 SyncVar 상태를 기준으로 입력을 허용한다.
        public static bool LocalMatchStarted
        {
            get
            {
                if (!NetworkClient.active)
                    return true;

                NetworkIdentity localPlayer = NetworkClient.localPlayer;
                return localPlayer != null &&
                       localPlayer.TryGetComponent<NetworkPlayerRoleState>(
                           out var state) &&
                       state.IsMatchStarted;
            }
        }

        public override void OnStartServer()
        {
            ServerPlayers.RemoveAll(player => player == null);

            // 진행 중인 매치에 새 플레이어가 들어오지 않게 한다.
            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                if (player != null && player.matchStarted)
                {
                    connectionToClient?.Disconnect();
                    return;
                }
            }

            if (ServerPlayers.Count >= MaxPlayers)
            {
                connectionToClient?.Disconnect();
                return;
            }

            team = ChaosTeam.Unassigned;
            role = PlayerRole.Unassigned;
            matchStarted = false;

            ServerClearInputs();
            ServerPlayers.Add(this);
        }

        public override void OnStopServer()
        {
            ServerPlayers.Remove(this);

            if (ServerPlayers.Count == 0)
                ResetTeamLegMovement();
        }

        private void Update()
        {
            if (isServer && matchStarted)
            {
                ServerTickHeadInput();
                ServerTickBodyInput();
                ServerTickLegInput();
            }

            if (!isLocalPlayer || !NetworkClient.active)
                return;

            UpdateLocalRoleView();
            UpdateLocalHeadInput();
            UpdateLocalBodyInput();
            UpdateLocalLegInput();
        }

        private void UpdateLocalRoleView()
        {
            bool stateChanged =
                !hasLocalViewState ||
                team != lastLocalViewTeam ||
                role != lastLocalViewRole ||
                matchStarted != lastLocalViewMatchStarted;

            if (stateChanged)
            {
                ClearLocalBodyView();
                ClearLocalHeadView();

                lastLocalViewTeam = team;
                lastLocalViewRole = role;
                lastLocalViewMatchStarted = matchStarted;
                hasLocalViewState = true;
            }

            // 팀과 역할은 로비에서 선택하지만, 시점은 매치 시작 뒤에만 켠다.
            if (!matchStarted)
                return;

            if (role == PlayerRole.Body)
            {
                if (localBodyView != null)
                    return;

                TeamCharacterNetworkController character =
                    TeamCharacterNetworkController.FindClientTeam(team);

                if (character == null ||
                    character.BodyAim == null ||
                    character.BodyAim.ViewCamera == null)
                    return;

                foreach (RoleCameraController controller
                         in FindObjectsOfType<RoleCameraController>())
                {
                    if (!controller.isActiveAndEnabled ||
                        controller.gameObject.scene != character.gameObject.scene)
                        continue;

                    localBodyView = controller;
                    localBodyView.SetTeamBodyView(character.BodyAim);
                    break;
                }

                return;
            }

            if (role != PlayerRole.Head ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
                return;

            if (localHeadViewCharacter != null)
                return;

            localHeadViewCharacter =
                TeamCharacterNetworkController.FindClientTeam(team);

            if (localHeadViewCharacter != null)
                localHeadViewCharacter.SetLocalHeadView(true);
        }

        private void ClearLocalBodyView()
        {
            if (localBodyView == null)
                return;

            localBodyView.SetTeamBodyView(null);
            localBodyView = null;
        }

        private void ClearLocalHeadView()
        {
            if (localHeadViewCharacter == null)
                return;

            localHeadViewCharacter.SetLocalHeadView(false);
            localHeadViewCharacter = null;
        }

        public override void OnStopClient()
        {
            ClearLocalBodyView();
            ClearLocalHeadView();
        }

        private void UpdateLocalHeadInput()
        {
            float yawInput = 0f;

            if (matchStarted && role == PlayerRole.Head)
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

            if (!matchStarted || role != PlayerRole.Head ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
            {
                serverHeadYawInput = 0f;
                return;
            }

            serverHeadYawInput = Mathf.Clamp(input, -1f, 1f);
        }

        [Server]
        private void ServerTickHeadInput()
        {
            if (!matchStarted ||
                role != PlayerRole.Head ||
                Mathf.Abs(serverHeadYawInput) <= InputChangeThreshold)
                return;

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindServerTeam(team);

            if (character != null)
            {
                character.ServerApplyHeadYawInput(
                    serverHeadYawInput,
                    Time.deltaTime
                );
            }
        }

        private void UpdateLocalBodyInput()
        {
            float input = 0f;

            if (matchStarted &&
                role == PlayerRole.Body &&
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

            if (!matchStarted ||
                role != PlayerRole.Body ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
            {
                serverBodyYawInput = 0f;
                return;
            }

            serverBodyYawInput = Mathf.Clamp(input, -1f, 1f);
        }

        [Server]
        private void ServerTickBodyInput()
        {
            if (!matchStarted ||
                role != PlayerRole.Body ||
                serverBodyYawInput == 0f)
                return;

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindServerTeam(team);

            if (character != null)
            {
                character.ServerApplyBodyYawInput(
                    serverBodyYawInput,
                    Time.deltaTime
                );
            }
        }

        private void UpdateLocalLegInput()
        {
            if (!matchStarted || role != PlayerRole.Legs)
                return;

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindClientTeam(team);

            LegInputSource source =
                character != null && character.LegMovement != null
                    ? character.LegMovement.inputSource
                    : null;

            if (source == null || !source.isActiveAndEnabled)
                return;

            LegInputData input = source.ReadInput();

            // 입력은 로컬에서 읽고, 이동 시뮬레이션은 서버에서만 한다.
            CmdSetLegInput(
                input.move,
                input.turn,
                input.jump,
                input.sprint
            );
        }

        [Command]
        private void CmdSetLegInput(
            Vector2 move,
            float turn,
            bool jump,
            bool sprint)
        {
            if (!matchStarted ||
                role != PlayerRole.Legs ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB) ||
                float.IsNaN(move.x) || float.IsInfinity(move.x) ||
                float.IsNaN(move.y) || float.IsInfinity(move.y) ||
                float.IsNaN(turn) || float.IsInfinity(turn))
            {
                serverLegInput = default;
                serverPendingJump = false;
                return;
            }

            serverLegInput.move = Vector2.ClampMagnitude(move, 1f);
            serverLegInput.turn = Mathf.Clamp(turn, -1f, 1f);
            serverLegInput.sprint = sprint;
            serverLegInput.jump = false;

            // 점프는 짧은 입력 패킷이 서버 프레임 사이에 겹쳐도 놓치지 않게 보관한다.
            if (jump)
                serverPendingJump = true;

            serverLegInputUpdatedAt = Time.time;
        }

        [Server]
        private void ServerTickLegInput()
        {
            if (!matchStarted ||
                role != PlayerRole.Legs ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
                return;

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindServerTeam(team);

            if (character == null || character.LegMovement == null ||
                !character.LegMovement.enabled)
                return;

            if (Time.time - serverLegInputUpdatedAt > LegInputTimeout)
            {
                serverLegInput = default;
                serverPendingJump = false;
            }

            LegInputData input = serverLegInput;
            input.jump = serverPendingJump;
            serverPendingJump = false;

            character.LegMovement.Simulate(input, Time.deltaTime);
        }

        public void RequestTeam(ChaosTeam requestedTeam)
        {
            if (isLocalPlayer)
                CmdRequestTeam(requestedTeam);
        }

        [Command]
        private void CmdRequestTeam(ChaosTeam requestedTeam)
        {
            ServerSetTeam(requestedTeam);
        }

        public void RequestHostAssignTeam(uint targetNetId, ChaosTeam requestedTeam)
        {
            if (isLocalPlayer)
                CmdHostAssignTeam(targetNetId, requestedTeam);
        }

        [Command]
        private void CmdHostAssignTeam(
            uint targetNetId,
            ChaosTeam requestedTeam)
        {
            if (connectionToClient != NetworkServer.localConnection ||
                matchStarted)
                return;

            if (!NetworkServer.spawned.TryGetValue(
                    targetNetId, out NetworkIdentity identity))
                return;

            NetworkPlayerRoleState target =
                identity.GetComponent<NetworkPlayerRoleState>();

            if (target != null)
                target.ServerSetTeam(requestedTeam);
        }

        [Server]
        private void ServerSetTeam(ChaosTeam requestedTeam)
        {
            if (matchStarted ||
                (requestedTeam != ChaosTeam.Unassigned &&
                 requestedTeam != ChaosTeam.TeamA &&
                 requestedTeam != ChaosTeam.TeamB))
                return;

            if (requestedTeam != ChaosTeam.Unassigned &&
                CountTeam(requestedTeam, this) >= PlayersPerTeam)
                return;

            if (team == requestedTeam)
                return;

            team = requestedTeam;
            role = PlayerRole.Unassigned;
            ServerClearInputs();
        }

        public void RequestRole(PlayerRole requestedRole)
        {
            if (isLocalPlayer)
                CmdSelectRole(requestedRole);
        }

        [Command]
        private void CmdSelectRole(PlayerRole requestedRole)
        {
            if (matchStarted ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
                return;

            if (!IsSelectableRole(requestedRole) &&
                requestedRole != PlayerRole.Unassigned)
                return;

            if (requestedRole != PlayerRole.Unassigned)
            {
                foreach (NetworkPlayerRoleState player in ServerPlayers)
                {
                    if (player == null || player == this)
                        continue;

                    if (player.team == team &&
                        player.role == requestedRole)
                        return;
                }
            }

            role = requestedRole;
            ServerClearInputs();
        }

        public void RequestStartMatch()
        {
            if (isLocalPlayer)
                CmdRequestStartMatch();
        }

        [Command]
        private void CmdRequestStartMatch()
        {
            if (connectionToClient != NetworkServer.localConnection ||
                matchStarted)
                return;

            ServerPlayers.RemoveAll(player => player == null);

            if (ServerPlayers.Count < 2)
                return;

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                if (player.team != ChaosTeam.TeamA &&
                    player.team != ChaosTeam.TeamB)
                    return;
            }

            if (CountTeam(ChaosTeam.TeamA) == 0 ||
                CountTeam(ChaosTeam.TeamB) == 0)
                return;

            if (!ServerEnableTeamLegMovement())
                return;

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                player.ServerClearInputs();
                player.matchStarted = true;
            }

            Debug.Log("[Lobby] Match started.");
        }

        [Server]
        private static bool ServerEnableTeamLegMovement()
        {
            TeamCharacterNetworkController teamA =
                TeamCharacterNetworkController.FindServerTeam(ChaosTeam.TeamA);
            TeamCharacterNetworkController teamB =
                TeamCharacterNetworkController.FindServerTeam(ChaosTeam.TeamB);

            if (teamA == null || teamB == null ||
                teamA.LegMovement == null || teamB.LegMovement == null)
            {
                Debug.LogError(
                    "[Lobby] TeamA/TeamB 캐릭터 또는 LegMovement 참조가 없습니다."
                );
                return false;
            }

            ActivateLegMovement(teamA);
            ActivateLegMovement(teamB);
            return true;
        }

        [Server]
        private static void ActivateLegMovement(
            TeamCharacterNetworkController character)
        {
            character.LegMovement.SetNetworkInputDriven(true);
            character.LegMovement.enabled = true;
        }

        private static void ResetTeamLegMovement()
        {
            TeamCharacterNetworkController[] characters =
                Object.FindObjectsOfType<TeamCharacterNetworkController>();

            foreach (TeamCharacterNetworkController character in characters)
            {
                if (character == null || character.LegMovement == null)
                    continue;

                character.LegMovement.SetNetworkInputDriven(false);
                character.LegMovement.enabled = false;
            }
        }

        [Server]
        private void ServerClearInputs()
        {
            serverHeadYawInput = 0f;
            serverBodyYawInput = 0f;
            serverLegInput = default;
            serverPendingJump = false;
            serverLegInputUpdatedAt = Time.time;
        }

        public bool IsRoleTakenByTeammate(PlayerRole requestedRole)
        {
            if (team == ChaosTeam.Unassigned ||
                !IsSelectableRole(requestedRole))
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

        private static int CountTeam(
            ChaosTeam targetTeam,
            NetworkPlayerRoleState except = null)
        {
            int count = 0;

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                if (player != null &&
                    player != except &&
                    player.team == targetTeam)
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
