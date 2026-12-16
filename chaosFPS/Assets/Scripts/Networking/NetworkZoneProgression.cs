using System.Collections.Generic;
using ChaosFPS.Body;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class NetworkZoneProgression : NetworkBehaviour
{
    public static NetworkZoneProgression Instance
    {
        get;
        private set;
    }

    [Header("Map References")]
    [SerializeField] private MapZoneMapData mapData;

    [Header("Zone Settings")]
    [SerializeField] private float previewDuration = 30f;
    [SerializeField] private int damagePerSecond = 1;
    [SerializeField] private int zonesPerStep = 2;

    [SyncVar]
    private int activeZoneMask;

    [SyncVar]
    private int previewZoneMask;

    [SyncVar]
    private double nextActivationTime;

    [SyncVar]
    private int zoneRoundNumber = -1;

    private readonly Dictionary<CharacterHealth, float>
        damageTimers = new();

    public int ActiveZoneMask => activeZoneMask;
    public int PreviewZoneMask => previewZoneMask;

    public float PreviewRemaining =>
        Mathf.Max(
            0f,
            (float)(nextActivationTime - NetworkTime.time)
        );

    private void Awake()
    {
        Instance = this;

        if (mapData == null)
            mapData = FindObjectOfType<MapZoneMapData>(true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool IsZoneActive(MapZoneId zone)
    {
        return (activeZoneMask & GetZoneBit(zone)) != 0;
    }

    public bool IsZonePreview(MapZoneId zone)
    {
        return (previewZoneMask & GetZoneBit(zone)) != 0;
    }

    private static int GetZoneBit(MapZoneId zone)
    {
        int index = 0;

        foreach (MapZoneId item in MapZoneDefinition.AllZones)
        {
            if (item == zone)
                return 1 << index;

            index++;
        }

        return 0;
    }

    [ServerCallback]
    private void Update()
    {
        MatchRoundController round =
            MatchRoundController.Instance;

        if (round == null ||
            round.State != MatchRoundFlowState.RoundActive)
        {
            ClearZones();
            return;
        }

        if (mapData == null)
            return;

        if (zoneRoundNumber != round.RoundNumber)
        {
            BeginRound(round.RoundNumber);
        }

        if (previewZoneMask != 0 &&
            NetworkTime.time >= nextActivationTime)
        {
            ActivatePreviewZones();
        }

        ApplyZoneDamage();
    }

    [Server]
    private void BeginRound(int roundNumber)
    {
        ClearZones();

        zoneRoundNumber = roundNumber;

        foreach (NetworkIdentity identity
                 in NetworkServer.spawned.Values)
        {
            if (identity == null)
                continue;

            TeamCharacterNetworkController character =
                identity.GetComponent<
                    TeamCharacterNetworkController>();

            if (character == null)
                continue;

            if (mapData.TryGetZoneAtWorldPosition(
                character.transform.position,
                out MapZoneId zone))
            {
                if (MapZoneDefinition.IsBanEligible(zone))
                    previewZoneMask |= GetZoneBit(zone);
            }
        }

        FillPreviewZones();

        nextActivationTime =
            NetworkTime.time + previewDuration;

        Debug.Log(
            $"[NetworkZone] Round {roundNumber} started."
        );
    }

    [Server]
    private void ClearZones()
    {
        activeZoneMask = 0;
        previewZoneMask = 0;
        nextActivationTime = 0;
        zoneRoundNumber = -1;

        damageTimers.Clear();
    }

    [Server]
    private void FillPreviewZones()
    {
        List<MapZoneId> candidates = new();

        int previewCount = 0;

        foreach (MapZoneId zone
                 in MapZoneDefinition.AllZones)
        {
            if (!MapZoneDefinition.IsBanEligible(zone))
                continue;

            if (IsZonePreview(zone))
            {
                previewCount++;
                continue;
            }

            if (!IsZoneActive(zone))
                candidates.Add(zone);
        }

        while (previewCount < zonesPerStep &&
               candidates.Count > 0)
        {
            int index =
                Random.Range(0, candidates.Count);

            MapZoneId selected = candidates[index];

            previewZoneMask |= GetZoneBit(selected);

            candidates.RemoveAt(index);
            previewCount++;
        }
    }

    [Server]
    private void ActivatePreviewZones()
    {
        activeZoneMask |= previewZoneMask;
        previewZoneMask = 0;

        FillPreviewZones();

        nextActivationTime =
            previewZoneMask != 0
                ? NetworkTime.time + previewDuration
                : 0;

        Debug.Log(
            "[NetworkZone] Forbidden zones expanded."
        );
    }

    [Server]
    private void ApplyZoneDamage()
    {
        if (activeZoneMask == 0)
            return;

        foreach (NetworkIdentity identity
                 in NetworkServer.spawned.Values)
        {
            if (identity == null)
                continue;

            TeamCharacterNetworkController character =
                identity.GetComponent<
                    TeamCharacterNetworkController>();

            if (character == null)
                continue;

            CharacterHealth health = character.Health;

            if (health == null || health.IsDead)
                continue;

            bool inBannedZone =
                mapData.TryGetZoneAtWorldPosition(
                    character.transform.position,
                    out MapZoneId zone
                )
                && IsZoneActive(zone);

            if (!inBannedZone)
            {
                damageTimers[health] = 0f;
                continue;
            }

            damageTimers.TryGetValue(
                health,
                out float timer
            );

            timer += Time.deltaTime;

            while (timer >= 1f && !health.IsDead)
            {
                health.TakeDamage(damagePerSecond);
                timer -= 1f;

                if (MatchRoundController.Instance == null ||
                    MatchRoundController.Instance.State !=
                    MatchRoundFlowState.RoundActive)
                {
                    return;
                }
            }

            damageTimers[health] = timer;
        }
    }
}