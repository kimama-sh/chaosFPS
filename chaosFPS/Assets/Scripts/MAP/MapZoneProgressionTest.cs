using System;
using System.Collections.Generic;
using ChaosFPS.Body;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class MapZoneProgressionTest : MonoBehaviour
{
    private const int DamagePerSecond = 1;
    private const int InitialPreviewZoneCount = 2;

    [Header("Map References")]
    [SerializeField] private MapZoneMapData mapData;

    [Header("Network Test Characters (optional)")]
    [SerializeField] private TeamCharacterNetworkController teamACharacter;
    [SerializeField] private TeamCharacterNetworkController teamBCharacter;

    [Header("Offline Debug Character (optional)")]
    [SerializeField] private Transform debugPlayerRoot;
    [SerializeField] private CharacterHealth debugPlayerHealth;

    [Header("Zone Timing")]
    [SerializeField, Min(1f)] private float previewDuration = 30f;

    private readonly HashSet<MapZoneId> activeZones =
        new HashSet<MapZoneId>();

    private readonly List<MapZoneId> previewZones =
        new List<MapZoneId>();

    private readonly Dictionary<CharacterHealth, float> damageTimers =
        new Dictionary<CharacterHealth, float>();

    private readonly System.Random random = new System.Random();

    private bool testRunning;
    private bool testComplete;
    private bool useOfflineDebugCharacter;
    private float previewRemaining;
    private string statusMessage = "";

    public event Action ZoneStatesChanged;

    public bool IsZoneActive(MapZoneId zone)
    {
        return activeZones.Contains(zone);
    }

    public bool IsZonePreview(MapZoneId zone)
    {
        return previewZones.Contains(zone);
    }

    private void Awake()
    {
        ResolveMapData();
        ResolveTestCharacters();
        ResolveDebugCharacter();
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying || !testRunning)
            return;

        previewRemaining -= Time.deltaTime;

        if (previewRemaining <= 0f)
            ActivatePreviewZones();

        if (activeZones.Count == 0)
            return;

        if (useOfflineDebugCharacter)
        {
            ApplyDamage(
                debugPlayerRoot,
                debugPlayerHealth,
                Time.deltaTime);
        }
        else
        {
            ApplyDamage(
                teamACharacter != null ? teamACharacter.transform : null,
                teamACharacter != null ? teamACharacter.Health : null,
                Time.deltaTime);

            ApplyDamage(
                teamBCharacter != null ? teamBCharacter.transform : null,
                teamBCharacter != null ? teamBCharacter.Health : null,
                Time.deltaTime);
        }
#endif
    }

    private void OnGUI()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
            return;

        const float panelWidth = 390f;
        const float panelHeight = 230f;

        GUI.Box(
            new Rect(14f, 14f, panelWidth, panelHeight),
            GUIContent.none);

        GUILayout.BeginArea(
            new Rect(26f, 22f, panelWidth - 24f, panelHeight - 16f));

        GUILayout.Label("금지 구역 로컬 테스트");

        if (!testRunning && !testComplete)
        {
            GUILayout.Label("네트워크 호스팅 없이 진행합니다.");

            if (!string.IsNullOrEmpty(statusMessage))
                GUILayout.Label(statusMessage);

            if (GUILayout.Button(
                    "금지 구역 테스트 시작",
                    GUILayout.Height(36f)))
            {
                StartTest();
            }
        }
        else if (testRunning)
        {
            GUILayout.Label(
                useOfflineDebugCharacter
                    ? "대상: 오프라인 디버그 PlayerRoot"
                    : "대상: Team A / Team B 캐릭터");

            GUILayout.Label(
                $"다음 활성화까지: " +
                $"{Mathf.CeilToInt(Mathf.Max(0f, previewRemaining))}초");

            GUILayout.Label(
                $"활성 구역: {activeZones.Count} / " +
                $"{GetBanEligibleZoneCount()}");

            GUILayout.Label(
                $"예고 구역: {JoinZoneNames(previewZones)}");

            if (!string.IsNullOrEmpty(statusMessage))
                GUILayout.Label(statusMessage);

            if (GUILayout.Button(
                    "테스트 초기화",
                    GUILayout.Height(30f)))
            {
                ResetTest();
            }
        }
        else
        {
            GUILayout.Label(
                $"진행 완료: {activeZones.Count}개 구역이 활성화됐습니다.");

            GUILayout.Label("중앙 전투 구역은 안전 구역으로 유지됩니다.");

            if (GUILayout.Button(
                    "테스트 초기화",
                    GUILayout.Height(30f)))
            {
                ResetTest();
            }
        }

        GUILayout.EndArea();
#endif
    }

    private void StartTest()
    {
#if UNITY_EDITOR
        if (NetworkServer.active || NetworkClient.active)
        {
            statusMessage =
                "오프라인 테스트 전용입니다. 호스트/클라이언트를 먼저 종료하세요.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return;
        }

        ResolveMapData();
        ResolveTestCharacters();
        ResolveDebugCharacter();

        if (mapData == null)
        {
            statusMessage =
                "GeneratedMap의 MapZoneMapData를 찾지 못했습니다. " +
                "FPS Tools > Generate FPS Map으로 맵을 다시 생성하세요.";

            Debug.LogError($"[{name}] {statusMessage}", this);
            return;
        }

        bool hasTeamCharacters =
            teamACharacter != null &&
            teamBCharacter != null;

        useOfflineDebugCharacter = !hasTeamCharacters;

        if (useOfflineDebugCharacter && debugPlayerRoot == null)
        {
            statusMessage =
                "Team A/B 캐릭터가 없고 오프라인 PlayerRoot도 찾지 못했습니다. " +
                "같은 씬의 PlayerRoot에 RoleCameraController가 있는지 확인하세요.";

            Debug.LogError($"[{name}] {statusMessage}", this);
            return;
        }

        activeZones.Clear();
        previewZones.Clear();
        damageTimers.Clear();

        if (hasTeamCharacters)
        {
            if (!ValidateTeamCharacterStartPositions(
                    out MapZoneId teamAZone,
                    out MapZoneId teamBZone))
            {
                return;
            }

            previewZones.Add(teamAZone);
            previewZones.Add(teamBZone);
        }
        else
        {
            SelectInitialDebugPreviewZones();
        }

        previewRemaining = Mathf.Max(1f, previewDuration);
        testRunning = true;
        testComplete = false;

        if (useOfflineDebugCharacter &&
            debugPlayerHealth == null)
        {
            statusMessage =
                "구역 표시 테스트는 가능합니다. 피해 테스트를 하려면 " +
                "PlayerRoot에 CharacterHealth를 추가하세요.";
        }
        else
        {
            statusMessage = "테스트 진행 중";
        }

        ZoneStatesChanged?.Invoke();

        Debug.Log(
            $"[{name}] 금지 구역 오프라인 테스트 시작. " +
            $"첫 예고: {JoinZoneNames(previewZones)}",
            this);
#endif
    }

    private bool ValidateTeamCharacterStartPositions(
        out MapZoneId teamAZone,
        out MapZoneId teamBZone)
    {
        teamAZone = default;
        teamBZone = default;

        if (!mapData.TryGetZoneAtWorldPosition(
                teamACharacter.transform.position,
                out teamAZone))
        {
            statusMessage =
                "Team A 캐릭터의 위치가 생성된 맵 구역 데이터에 없습니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return false;
        }

        if (!mapData.TryGetZoneAtWorldPosition(
                teamBCharacter.transform.position,
                out teamBZone))
        {
            statusMessage =
                "Team B 캐릭터의 위치가 생성된 맵 구역 데이터에 없습니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return false;
        }

        if (!MapZoneDefinition.IsSpawnZone(teamAZone) ||
            !MapZoneDefinition.IsSpawnZone(teamBZone))
        {
            statusMessage =
                "Team A/B 테스트 캐릭터는 시작 시 서로 스폰 방에 있어야 합니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return false;
        }

        if (teamAZone == teamBZone)
        {
            statusMessage =
                "Team A와 Team B 캐릭터를 서로 다른 스폰 방에 배치하세요.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return false;
        }

        return true;
    }

    private void SelectInitialDebugPreviewZones()
    {
        previewZones.Clear();

        if (debugPlayerRoot != null &&
            mapData.TryGetZoneAtWorldPosition(
                debugPlayerRoot.position,
                out MapZoneId playerZone) &&
            MapZoneDefinition.IsBanEligible(playerZone))
        {
            previewZones.Add(playerZone);
        }

        List<MapZoneId> candidates = new List<MapZoneId>();

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
        {
            if (MapZoneDefinition.IsBanEligible(zone) &&
                !previewZones.Contains(zone))
            {
                candidates.Add(zone);
            }
        }

        while (previewZones.Count < InitialPreviewZoneCount &&
               candidates.Count > 0)
        {
            int index = random.Next(candidates.Count);
            previewZones.Add(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    private void ActivatePreviewZones()
    {
        foreach (MapZoneId zone in previewZones)
        {
            if (MapZoneDefinition.IsBanEligible(zone))
                activeZones.Add(zone);
        }

        previewZones.Clear();
        ZoneStatesChanged?.Invoke();

        if (activeZones.Count >= GetBanEligibleZoneCount())
        {
            testRunning = false;
            testComplete = true;
            statusMessage =
                "중앙 전투 구역을 제외한 금지 대상 구역이 모두 활성화됐습니다.";

            Debug.Log($"[{name}] 금지 구역 테스트 완료.", this);
            return;
        }

        SelectNextPreviewZones();
        previewRemaining = Mathf.Max(1f, previewDuration);

        Debug.Log(
            $"[{name}] 활성 구역 " +
            $"{activeZones.Count}/{GetBanEligibleZoneCount()}. " +
            $"다음 예고: {JoinZoneNames(previewZones)}",
            this);
    }

    private void SelectNextPreviewZones()
    {
        previewZones.Clear();

        List<MapZoneId> remaining = new List<MapZoneId>();

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
        {
            if (MapZoneDefinition.IsBanEligible(zone) &&
                !activeZones.Contains(zone))
            {
                remaining.Add(zone);
            }
        }

        int count = Mathf.Min(InitialPreviewZoneCount, remaining.Count);

        for (int i = 0; i < count; i++)
        {
            int index = random.Next(remaining.Count);
            previewZones.Add(remaining[index]);
            remaining.RemoveAt(index);
        }

        ZoneStatesChanged?.Invoke();
    }

    private void ApplyDamage(
        Transform targetRoot,
        CharacterHealth health,
        float deltaTime)
    {
        if (targetRoot == null ||
            !targetRoot.gameObject.activeInHierarchy ||
            health == null)
        {
            if (health != null)
                damageTimers.Remove(health);

            return;
        }

        if (health.IsDead)
        {
            damageTimers.Remove(health);
            return;
        }

        if (mapData == null ||
            !mapData.TryGetZoneAtWorldPosition(
                targetRoot.position,
                out MapZoneId zone) ||
            !MapZoneDefinition.IsBanEligible(zone) ||
            !activeZones.Contains(zone))
        {
            damageTimers[health] = 0f;
            return;
        }

        if (!damageTimers.TryGetValue(
                health,
                out float damageTimer))
        {
            damageTimer = 0f;
        }

        damageTimer += deltaTime;

        while (damageTimer >= 1f && !health.IsDead)
        {
            health.TakeDamage(DamagePerSecond);
            damageTimer -= 1f;
        }

        damageTimers[health] =
            health.IsDead ? 0f : damageTimer;
    }

    private void ResolveMapData()
    {
        if (mapData != null)
            return;

        MapZoneMapData[] allData =
            FindObjectsOfType<MapZoneMapData>(true);

        foreach (MapZoneMapData item in allData)
        {
            if (item != null &&
                item.gameObject.name == "GeneratedMap")
            {
                mapData = item;
                return;
            }
        }

        if (allData.Length > 0)
            mapData = allData[0];
    }

    private void ResolveTestCharacters()
    {
        TeamCharacterNetworkController[] characters =
            FindObjectsOfType<TeamCharacterNetworkController>(true);

        foreach (TeamCharacterNetworkController character in characters)
        {
            if (character == null)
                continue;

            if (teamACharacter == null &&
                character.gameObject.name.Contains("TeamACharacter"))
            {
                teamACharacter = character;
            }

            if (teamBCharacter == null &&
                character.gameObject.name.Contains("TeamBCharacter"))
            {
                teamBCharacter = character;
            }
        }
    }

    private void ResolveDebugCharacter()
    {
        if (debugPlayerRoot == null)
        {
            RoleCameraController[] controllers =
                FindObjectsOfType<RoleCameraController>(true);

            foreach (RoleCameraController controller in controllers)
            {
                if (controller == null ||
                    !controller.isActiveAndEnabled ||
                    controller.gameObject.scene != gameObject.scene)
                {
                    continue;
                }

                debugPlayerRoot = controller.transform;
                break;
            }
        }

        if (debugPlayerHealth == null && debugPlayerRoot != null)
        {
            debugPlayerHealth =
                debugPlayerRoot.GetComponent<CharacterHealth>();

            if (debugPlayerHealth == null)
            {
                debugPlayerHealth =
                    debugPlayerRoot.GetComponentInChildren<CharacterHealth>(true);
            }
        }
    }

    private int GetBanEligibleZoneCount()
    {
        int count = 0;

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
        {
            if (MapZoneDefinition.IsBanEligible(zone))
                count++;
        }

        return count;
    }

    private void ResetTest()
    {
#if UNITY_EDITOR
        testRunning = false;
        testComplete = false;
        useOfflineDebugCharacter = false;
        previewRemaining = 0f;

        activeZones.Clear();
        previewZones.Clear();
        damageTimers.Clear();

        ResolveTestCharacters();
        ResolveDebugCharacter();

        ResetCharacterHealth(teamACharacter);
        ResetCharacterHealth(teamBCharacter);

        if (debugPlayerRoot != null &&
            !debugPlayerRoot.gameObject.activeSelf)
        {
            debugPlayerRoot.gameObject.SetActive(true);
        }

        if (debugPlayerHealth != null)
            debugPlayerHealth.ResetHealth();

        statusMessage = "";
        ZoneStatesChanged?.Invoke();

        Debug.Log(
            $"[{name}] 금지 구역 테스트를 초기화했습니다.",
            this);
#endif
    }

    private static void ResetCharacterHealth(
        TeamCharacterNetworkController character)
    {
        if (character == null)
            return;

        if (!character.gameObject.activeSelf)
            character.gameObject.SetActive(true);

        if (character.Health != null)
            character.Health.ResetHealth();
    }

    private static string JoinZoneNames(List<MapZoneId> zones)
    {
        if (zones.Count == 0)
            return "-";

        List<string> names = new List<string>(zones.Count);

        foreach (MapZoneId zone in zones)
            names.Add(MapZoneDefinition.GetDisplayName(zone));

        return string.Join(", ", names);
    }

    private void OnDestroy()
    {
        ZoneStatesChanged = null;
    }
}