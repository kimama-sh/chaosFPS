using System;
using System.Collections.Generic;
using ChaosFPS.Body;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public enum MatchRoundFlowState : byte
    {
        WaitingForMatch,
        RoundActive,
        Intermission,
        MatchResult
    }

    [DisallowMultipleComponent]
    public sealed partial class MatchRoundController : NetworkBehaviour
    {
        public const int WinsToWinMatch = 2;
        private const float IntermissionSeconds = 10f;

        public static MatchRoundController Instance { get; private set; }

        public static bool LocalRoundActive =>
            !NetworkClient.active ||
            Instance == null ||
            Instance.flowState == MatchRoundFlowState.RoundActive;

        public static bool ServerRoundActive =>
            !NetworkServer.active ||
            Instance == null ||
            Instance.flowState == MatchRoundFlowState.RoundActive;

        [SyncVar]
        private MatchRoundFlowState flowState =
            MatchRoundFlowState.WaitingForMatch;

        [SyncVar] private int roundNumber;
        [SyncVar] private int teamAWins;
        [SyncVar] private int teamBWins;
        [SyncVar] private ChaosTeam lastRoundWinner = ChaosTeam.Unassigned;
        [SyncVar] private ChaosTeam matchWinner = ChaosTeam.Unassigned;

        [Header("Round Terrain")]
        [SerializeField] private RoundTerrainLayout roundTerrain;

        [SyncVar(hook = nameof(OnTerrainSeedChanged))]
        private int terrainSeed;

        private int appliedTerrainSeed;

        [SyncVar] private double transitionAt;

        private TeamCharacterNetworkController teamACharacter;
        private TeamCharacterNetworkController teamBCharacter;

        private Vector3 teamASpawnPosition;
        private Quaternion teamASpawnRotation;
        private Vector3 teamBSpawnPosition;
        private Quaternion teamBSpawnRotation;

        private bool teamASpawnCached;
        private bool teamBSpawnCached;

        private readonly Dictionary<CharacterHealth, Action> deathHandlers =
            new Dictionary<CharacterHealth, Action>();

        public MatchRoundFlowState State => flowState;
        public int RoundNumber => roundNumber;
        public int TeamAWins => teamAWins;
        public int TeamBWins => teamBWins;
        public ChaosTeam LastRoundWinner => lastRoundWinner;
        public ChaosTeam MatchWinner => matchWinner;
        public int IntermissionSecondsRemaining =>
            Mathf.Max(0, Mathf.CeilToInt((float)(transitionAt - NetworkTime.time)));

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public override void OnStartServer()
        {
            RestoreRoomLayout();
            flowState = MatchRoundFlowState.WaitingForMatch;
            roundNumber = 0;
            teamAWins = 0;
            teamBWins = 0;
            lastRoundWinner = ChaosTeam.Unassigned;
            matchWinner = ChaosTeam.Unassigned;
            transitionAt = 0f;

            ResolveTeamCharacters();
        }

        public override void OnStopServer()
        {
            UnbindDeathHandlers();
        }

        private void Update()
        {
            if (!isServer)
                return;

            ResolveTeamCharacters();

            switch (flowState)
            {
                case MatchRoundFlowState.WaitingForMatch:
                    if (AreAllPlayersReadyToStart())
                        TryBeginRound();
                    break;

                case MatchRoundFlowState.Intermission:
                    if (NetworkTime.time >= transitionAt)
                        TryBeginRound();
                    break;
            }
        }

        private bool AreAllPlayersReadyToStart()
        {
#if UNITY_EDITOR
            if (NetworkServer.connections.Count == 1 &&
                NetworkServer.localConnection?.identity != null &&
                NetworkServer.localConnection.identity.TryGetComponent(out NetworkPlayerRoleState local) &&
                local.IsSoloDebugMatch && local.IsMatchStarted)
                return true;
#endif

            int playerCount = 0;
            bool hasTeamA = false;
            bool hasTeamB = false;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                NetworkPlayerRoleState player =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (player == null)
                    continue;

                playerCount++;

                if (!player.IsMatchStarted)
                    return false;

                if (player.Team == ChaosTeam.TeamA)
                    hasTeamA = true;
                else if (player.Team == ChaosTeam.TeamB)
                    hasTeamB = true;
                else
                    return false;
            }

            return playerCount >= 2 && hasTeamA && hasTeamB;
        }

        private void ResolveTeamCharacters()
        {
            TeamCharacterNetworkController[] characters =
                FindObjectsOfType<TeamCharacterNetworkController>(true);

            foreach (TeamCharacterNetworkController character in characters)
            {
                if (character == null)
                    continue;

                if (character.Team == ChaosTeam.TeamA)
                {
                    teamACharacter = character;

                    if (!teamASpawnCached)
                    {
                        teamASpawnPosition = character.transform.position;
                        teamASpawnRotation = character.transform.rotation;
                        teamASpawnCached = true;
                    }

                    BindDeathHandler(character, ChaosTeam.TeamA);
                }
                else if (character.Team == ChaosTeam.TeamB)
                {
                    teamBCharacter = character;

                    if (!teamBSpawnCached)
                    {
                        teamBSpawnPosition = character.transform.position;
                        teamBSpawnRotation = character.transform.rotation;
                        teamBSpawnCached = true;
                    }

                    BindDeathHandler(character, ChaosTeam.TeamB);
                }
            }
        }

        private void BindDeathHandler(
            TeamCharacterNetworkController character,
            ChaosTeam team)
        {
            CharacterHealth health = character.Health;

            if (health == null || deathHandlers.ContainsKey(health))
                return;

            Action handler = () => OnTeamCharacterDied(team);
            health.Died += handler;
            deathHandlers.Add(health, handler);
        }

        private void UnbindDeathHandlers()
        {
            foreach (KeyValuePair<CharacterHealth, Action> entry in deathHandlers)
            {
                if (entry.Key != null)
                    entry.Key.Died -= entry.Value;
            }

            deathHandlers.Clear();
        }

        private void OnTeamCharacterDied(ChaosTeam defeatedTeam)
        {
            if (!NetworkServer.active ||
                flowState != MatchRoundFlowState.RoundActive)
                return;

            if (defeatedTeam == ChaosTeam.TeamA)
            {
                lastRoundWinner = ChaosTeam.TeamB;
                teamBWins++;
            }
            else if (defeatedTeam == ChaosTeam.TeamB)
            {
                lastRoundWinner = ChaosTeam.TeamA;
                teamAWins++;
            }
            else
            {
                return;
            }

            ClearRoundInputs();

            if (teamAWins >= WinsToWinMatch ||
                teamBWins >= WinsToWinMatch)
            {
                matchWinner = lastRoundWinner;
                flowState = MatchRoundFlowState.MatchResult;

                PublishResultAndLoadScene();

                Debug.Log(
                    $"[Match] {matchWinner} won the match " +
                    $"({teamAWins}-{teamBWins}).",
                    this
                );
            }
            else
            {
                flowState = MatchRoundFlowState.Intermission;
                transitionAt =
                    NetworkTime.time + IntermissionSeconds;

                Debug.Log(
                    $"[Round {roundNumber}] {lastRoundWinner} won. " +
                    "Next round starts in 10 seconds.",
                    this
                );
            }
        }

        private void PublishResultAndLoadScene()
        {
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                NetworkPlayerRoleState player =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (player != null)
                {
                    player.ServerSetMatchResult(
                        matchWinner,
                        teamAWins,
                        teamBWins
                    );
                }
            }

            NetworkManager manager = NetworkManager.singleton;

            if (manager == null)
            {
                Debug.LogError(
                    "[Match] NetworkManager.singleton�� ã�� ���߽��ϴ�. " +
                    "��� ������ �̵��� �� �����ϴ�.",
                    this
                );
                return;
            }

            manager.ServerChangeScene(MatchSceneNames.Result);
        }

        private bool TryBeginRound()
        {
            ResolveTeamCharacters();

            if (teamACharacter == null ||
                teamBCharacter == null ||
                teamACharacter.Health == null ||
                teamBCharacter.Health == null ||
                !teamASpawnCached ||
                !teamBSpawnCached)
                return false;

            Pose spawnA = new Pose(teamASpawnPosition, teamASpawnRotation);
            Pose spawnB = new Pose(teamBSpawnPosition, teamBSpawnRotation);

            if (UsesRoomPresets &&
                !TryPrepareRooms(out spawnA, out spawnB))
            {
                return false;
            }
            RandomizeNetworkTerrain();

            ResetCharacterForRound(
                teamACharacter,
                spawnA.position,
                spawnA.rotation
            );

            ResetCharacterForRound(
                teamBCharacter,
                spawnB.position,
                spawnB.rotation
            );

            ClearRoundInputs();

            roundNumber++;
            lastRoundWinner = ChaosTeam.Unassigned;
            matchWinner = ChaosTeam.Unassigned;
            flowState = MatchRoundFlowState.RoundActive;

            Debug.Log($"[Match] Round {roundNumber} started.", this);
            return true;
        }

        private static void ResetCharacterForRound(
            TeamCharacterNetworkController character,
            Vector3 spawnPosition,
            Quaternion spawnRotation)
        {
            if (character == null)
                return;

            CharacterController characterController =
                character.GetComponent<CharacterController>();

            if (characterController != null)
                characterController.enabled = false;

            if (character.LegMovement != null)
            {
                character.LegMovement.SetNetworkInputDriven(false);
                character.LegMovement.enabled = false;
            }

            character.transform.SetPositionAndRotation(
                spawnPosition,
                spawnRotation
            );

            if (character.LegMovement != null)
            {
                character.LegMovement.Teleport(
                    spawnPosition,
                    spawnRotation.eulerAngles.y
                );
            }

            character.ServerResetRoundState();

            if (characterController != null)
                characterController.enabled = true;

            if (character.TryGetComponent<NetworkTransformBase>(
                out var networkTransform))
            {
                networkTransform.ServerTeleport(
                    spawnPosition,
                    spawnRotation
                );
            }
        }

        private void ClearRoundInputs()
        {
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                NetworkPlayerRoleState player =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (player != null)
                    player.ServerClearRoundInputs();
            }
        }
        [Server]
        private void RandomizeNetworkTerrain()
        {
            int newSeed;

            do
            {
                newSeed = UnityEngine.Random.Range(1, int.MaxValue);
            }
            while (newSeed == terrainSeed);

            terrainSeed = newSeed;

            ApplyNetworkTerrainSeed(terrainSeed);
        }

        private void OnTerrainSeedChanged(int previous, int current)
        {
            if (!isServer)
                ApplyNetworkTerrainSeed(current);
        }

        private void ApplyNetworkTerrainSeed(int seed)
        {
            if (seed == 0 || seed == appliedTerrainSeed)
                return;

            if (roundTerrain == null)
            {
                Debug.LogWarning("[Terrain] RoundTerrainLayout is missing.");
                return;
            }

            roundTerrain.ApplySeed(seed);
            appliedTerrainSeed = seed;

            Debug.Log($"[Terrain] Applied Seed: {seed}");

            foreach (MapZoneId zone in MapZoneDefinition.AllZones)
            {
                Debug.Log($"[Terrain] {zone}: {roundTerrain.GetTerrain(zone)}");
            }
        }
    }

}
