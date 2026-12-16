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

        [SyncVar]
        private bool hasMatchResult;

        [SyncVar]
        private ChaosTeam matchWinner = ChaosTeam.Unassigned;

        [SyncVar]
        private int resultTeamAWins;

        [SyncVar]
        private int resultTeamBWins;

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

        public bool HasMatchResult => hasMatchResult;
        public ChaosTeam MatchWinner => matchWinner;
        public int ResultTeamAWins => resultTeamAWins;
        public int ResultTeamBWins => resultTeamBWins;

        // �������� �׽�Ʈ�� ����ϰ�, �¶��� �Է��� SyncVar ��ġ ���¸� �������� �����Ѵ�.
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
            Debug.Log($"[TEST] OnStartServer: {gameObject.name}, Team={team}, Role={role}, Started={matchStarted}");

            ServerPlayers.RemoveAll(player => player == null);


            // ���� ���� ��ġ�� �� �÷��̾ �������� �ʵ��� �Ѵ�.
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
            ServerClearMatchResult();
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
            if (isServer &&
                matchStarted &&
                MatchRoundController.ServerRoundActive)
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

            // ���������� �κ񿡼� ����������, ���� ������ ��ġ ���� �Ŀ��� �Ҵ�.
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

            if (matchStarted &&
                role == PlayerRole.Head &&
                MatchRoundController.LocalRoundActive)
            {
                if (Input.GetKey(KeyCode.Q))
                    yawInput -= 1f;

                if (Input.GetKey(KeyCode.E))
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

            if (!matchStarted ||
                !MatchRoundController.ServerRoundActive ||
                role != PlayerRole.Head ||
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
                !MatchRoundController.ServerRoundActive ||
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
                MatchRoundController.LocalRoundActive &&
                localBodyView != null &&
                !NetworkLobbyPanel.IsTyping)
            {
                if (Input.GetKey(KeyCode.Q))
                    input -= 1f;

                if (Input.GetKey(KeyCode.E))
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
                !MatchRoundController.ServerRoundActive ||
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
                !MatchRoundController.ServerRoundActive ||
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
            if (!matchStarted ||
                role != PlayerRole.Legs ||
                !MatchRoundController.LocalRoundActive)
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

            // �Է��� ���ÿ��� �а�, �̵� �ùķ��̼��� �������� �����Ѵ�.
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
                !MatchRoundController.ServerRoundActive ||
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

            // ª�� ���� �Է��� ���� ������ ���̿� ������� �ʰ� �����Ѵ�.
            if (jump)
                serverPendingJump = true;

            serverLegInputUpdatedAt = Time.time;
        }

        [Server]
        private void ServerTickLegInput()
        {
            if (!matchStarted ||
                !MatchRoundController.ServerRoundActive ||
                role != PlayerRole.Legs ||
                (team != ChaosTeam.TeamA && team != ChaosTeam.TeamB))
                return;

            TeamCharacterNetworkController character =
                TeamCharacterNetworkController.FindServerTeam(team);

            if (character == null ||
                character.LegMovement == null ||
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
            if (character.AreLegControlsReversed)
            {
                input.move.y = -input.move.y;
                input.turn = -input.turn;
            }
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

        public void RequestHostAssignTeam(
            uint targetNetId,
            ChaosTeam requestedTeam)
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
                    targetNetId,
                    out NetworkIdentity identity))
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

#if UNITY_EDITOR
        public bool IsSoloDebugMatch { get; private set; }

        public bool ServerStartSoloDebugMatch(PlayerRole initialRole)
        {
            NetworkManager manager = NetworkManager.singleton;
            if (!isServer || !isLocalPlayer || matchStarted ||
                manager == null || manager.maxConnections != 1 ||
                NetworkServer.connections.Count != 1 ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != MatchSceneNames.Lobby ||
                !IsSelectableRole(initialRole))
                return false;

            IsSoloDebugMatch = true;
            team = ChaosTeam.TeamA;
            role = initialRole;
            ServerClearInputs();
            ServerClearMatchResult();
            matchStarted = true;
            manager.ServerChangeScene(MatchSceneNames.Game);
            return true;
        }

        public void ServerSetSoloDebugRole(ChaosTeam debugTeam, PlayerRole debugRole)
        {
            if (!isServer || !isLocalPlayer || !IsSoloDebugMatch || !matchStarted ||
                (debugTeam != ChaosTeam.TeamA && debugTeam != ChaosTeam.TeamB) ||
                !IsSelectableRole(debugRole))
                return;

            ServerClearInputs();
            team = debugTeam;
            role = debugRole;
        }
#endif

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

            if (ServerPlayers.Count != MaxPlayers ||
                CountTeam(ChaosTeam.TeamA) != PlayersPerTeam ||
                CountTeam(ChaosTeam.TeamB) != PlayersPerTeam ||
                !ServerHasCompleteRoleSet(ChaosTeam.TeamA) ||
                !ServerHasCompleteRoleSet(ChaosTeam.TeamB))
                return;

            NetworkManager manager = NetworkManager.singleton;

            if (manager == null)
            {
                Debug.LogError(
                    "[Lobby] NetworkManager.singleton을 찾지 못했습니다."
                );

                return;
            }

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                player.ServerClearInputs();
                player.ServerClearMatchResult();
                player.matchStarted = true;
            }

            Debug.Log("[Lobby] Loading match scene.");

            manager.ServerChangeScene(MatchSceneNames.Game);
        }

        private static bool ServerHasCompleteRoleSet(ChaosTeam targetTeam)
        {
            bool hasHead = false;
            bool hasBody = false;
            bool hasLegs = false;
            int playerCount = 0;

            foreach (NetworkPlayerRoleState player in ServerPlayers)
            {
                if (player == null || player.team != targetTeam)
                    continue;

                playerCount++;

                switch (player.role)
                {
                    case PlayerRole.Head:
                        if (hasHead)
                            return false;
                        hasHead = true;
                        break;

                    case PlayerRole.Body:
                        if (hasBody)
                            return false;
                        hasBody = true;
                        break;

                    case PlayerRole.Legs:
                        if (hasLegs)
                            return false;
                        hasLegs = true;
                        break;

                    default:
                        return false;
                }
            }

            return playerCount == PlayersPerTeam &&
                   hasHead &&
                   hasBody &&
                   hasLegs;
        }

        [Server]
        public void ServerClearRoundInputs()
        {
            ServerClearInputs();
        }

        [Server]
        public void ServerSetMatchResult(
            ChaosTeam winner,
            int teamAWins,
            int teamBWins)
        {
            hasMatchResult = true;
            matchWinner = winner;
            resultTeamAWins = teamAWins;
            resultTeamBWins = teamBWins;
        }

        [Command]
        public void CmdReadyToReturnToLobby()
        {
            if (!hasMatchResult)
                return;

            FindObjectOfType<MatchResultSceneController>()?.ServerMarkReady(connectionToClient);
        }

        [Server]
        public void ServerResetForLobby()
        {
#if UNITY_EDITOR
            IsSoloDebugMatch = false;
#endif
            Debug.Log($"[TEST] ServerResetForLobby: {gameObject.name}, Team={team}, Role={role}, Started={matchStarted}");

            // ���� �����Ѵ�. ���Ұ� ��ġ ���¸� �ٽ� ������ �� �ֵ��� �ʱ�ȭ�Ѵ�.
            matchStarted = false;
            role = PlayerRole.Unassigned;
            ServerClearInputs();
            ServerClearMatchResult();
        }

        [Server]
        private void ServerClearMatchResult()
        {
            hasMatchResult = false;
            matchWinner = ChaosTeam.Unassigned;
            resultTeamAWins = 0;
            resultTeamBWins = 0;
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
