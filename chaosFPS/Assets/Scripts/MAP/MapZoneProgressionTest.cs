using System;
using System.Collections.Generic;
using ChaosFPS.Body;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class MapZoneProgressionTest : MonoBehaviour
{
    private const int DamagePerSecond = 1;

    [Header("Map References")]
    [SerializeField] private MapZoneMapData mapData;
    [SerializeField, Min(0.01f)] private float overlayHeight = 0.08f;

    [Header("Test Characters")]
    [SerializeField] private TeamCharacterNetworkController teamACharacter;
    [SerializeField] private TeamCharacterNetworkController teamBCharacter;

    [Header("Zone Timing")]
    [SerializeField, Min(1f)] private float previewDuration = 30f;

    private readonly HashSet<MapZoneId> activeZones =
        new HashSet<MapZoneId>();

    private readonly List<MapZoneId> previewZones =
        new List<MapZoneId>();

    private readonly Dictionary<Vector2Int, MeshRenderer> tileOverlays =
        new Dictionary<Vector2Int, MeshRenderer>();

    private readonly Dictionary<TeamCharacterNetworkController, float> damageTimers =
        new Dictionary<TeamCharacterNetworkController, float>();

    private readonly System.Random random = new System.Random();

    private Transform overlayRoot;
    private Material activeMaterial;
    private Material previewMaterial;

    private bool testRunning;
    private bool testComplete;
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
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying || !testRunning)
            return;

        previewRemaining -= Time.deltaTime;

        if (previewRemaining <= 0f)
            ActivatePreviewZones();

        if (activeZones.Count > 0)
        {
            ApplyDamage(teamACharacter, Time.deltaTime);
            ApplyDamage(teamBCharacter, Time.deltaTime);
        }
#endif
    }

    private void OnGUI()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
            return;

        const float panelWidth = 390f;
        const float panelHeight = 220f;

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

        if (mapData == null)
        {
            statusMessage =
                "GeneratedMap의 MapZoneMapData를 찾지 못했습니다. " +
                "FPS Tools > Generate FPS Map으로 맵을 다시 생성하세요.";

            Debug.LogError($"[{name}] {statusMessage}", this);
            return;
        }

        if (teamACharacter == null || teamBCharacter == null)
        {
            statusMessage =
                "TeamACharacter와 TeamBCharacter의 " +
                "TeamCharacterNetworkController를 찾지 못했습니다.";

            Debug.LogError($"[{name}] {statusMessage}", this);
            return;
        }

        if (!mapData.TryGetZoneAtWorldPosition(
                teamACharacter.transform.position,
                out MapZoneId teamAZone))
        {
            statusMessage =
                "Team A 캐릭터의 위치가 생성된 맵 구역 데이터에 없습니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return;
        }

        if (!mapData.TryGetZoneAtWorldPosition(
                teamBCharacter.transform.position,
                out MapZoneId teamBZone))
        {
            statusMessage =
                "Team B 캐릭터의 위치가 생성된 맵 구역 데이터에 없습니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return;
        }

        if (!MapZoneDefinition.IsSpawnZone(teamAZone) ||
            !MapZoneDefinition.IsSpawnZone(teamBZone))
        {
            statusMessage =
                "테스트 시작 시 두 캐릭터가 모두 스폰 방에 있어야 합니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return;
        }

        if (teamAZone == teamBZone)
        {
            statusMessage =
                "Team A와 Team B 캐릭터를 서로 다른 스폰 방에 배치하세요.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
            return;
        }

        ClearOverlay();

        activeZones.Clear();
        previewZones.Clear();
        damageTimers.Clear();

        previewZones.Add(teamAZone);
        previewZones.Add(teamBZone);

        previewRemaining = Mathf.Max(1f, previewDuration);
        testRunning = true;
        testComplete = false;
        statusMessage = "테스트 진행 중";

        if (teamACharacter.Health == null ||
            teamBCharacter.Health == null)
        {
            statusMessage =
                "경고: CharacterHealth 참조가 없는 캐릭터는 피해를 받지 않습니다.";

            Debug.LogWarning($"[{name}] {statusMessage}", this);
        }

        if (CreateOverlayMaterials())
        {
            CreateOverlayRoot();
            RefreshOverlays();
        }
        else
        {
            statusMessage =
                "오버레이 셰이더를 찾지 못했습니다. " +
                "진행 정보와 미니맵 표시는 계속 사용할 수 있습니다.";
        }

        ZoneStatesChanged?.Invoke();

        Debug.Log(
            $"[{name}] 금지 구역 테스트 시작. 첫 예고: " +
            $"{MapZoneDefinition.GetDisplayName(teamAZone)}, " +
            $"{MapZoneDefinition.GetDisplayName(teamBZone)}",
            this);
#endif
    }

    private void ActivatePreviewZones()
    {
        foreach (MapZoneId zone in previewZones)
        {
            if (MapZoneDefinition.IsBanEligible(zone))
                activeZones.Add(zone);
        }

        previewZones.Clear();
        RefreshOverlays();
        ZoneStatesChanged?.Invoke();

        if (activeZones.Count >= GetBanEligibleZoneCount())
        {
            testRunning = false;
            testComplete = true;
            statusMessage =
                "중앙 전투 구역을 제외한 금지 대상 8개 구역이 모두 활성화됐습니다.";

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

        int count = Mathf.Min(2, remaining.Count);

        for (int i = 0; i < count; i++)
        {
            int index = random.Next(remaining.Count);
            previewZones.Add(remaining[index]);
            remaining.RemoveAt(index);
        }

        RefreshOverlays();
        ZoneStatesChanged?.Invoke();
    }

    private void ApplyDamage(
        TeamCharacterNetworkController character,
        float deltaTime)
    {
        if (character == null ||
            !character.gameObject.activeInHierarchy)
        {
            if (character != null)
                damageTimers.Remove(character);

            return;
        }

        CharacterHealth health = character.Health;

        if (health == null || health.IsDead)
        {
            damageTimers.Remove(character);
            return;
        }

        if (mapData == null ||
            !mapData.TryGetZoneAtWorldPosition(
                character.transform.position,
                out MapZoneId zone) ||
            !MapZoneDefinition.IsBanEligible(zone) ||
            !activeZones.Contains(zone))
        {
            damageTimers[character] = 0f;
            return;
        }

        if (!damageTimers.TryGetValue(
                character,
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

        damageTimers[character] =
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

    private bool CreateOverlayMaterials()
    {
        Shader shader = Shader.Find("Sprites/Default");

        if (shader == null)
        {
            Debug.LogError(
                $"[{name}] Sprites/Default 셰이더를 찾지 못했습니다.",
                this);

            return false;
        }

        activeMaterial = new Material(shader)
        {
            name = "Forbidden Zone Active (Test)",
            color = new Color(1f, 0.08f, 0.08f, 0.34f)
        };

        previewMaterial = new Material(shader)
        {
            name = "Forbidden Zone Preview (Test)",
            color = new Color(1f, 0.72f, 0.08f, 0.32f)
        };

        return true;
    }

    private void CreateOverlayRoot()
    {
        GameObject root =
            new GameObject("Runtime Zone Test Overlay");

        overlayRoot = root.transform;
        overlayRoot.SetParent(mapData.transform, false);
        overlayRoot.localPosition = Vector3.up * overlayHeight;
        overlayRoot.localRotation = Quaternion.identity;
        overlayRoot.localScale = Vector3.one;
    }

    private void RefreshOverlays()
    {
        if (overlayRoot == null ||
            activeMaterial == null ||
            previewMaterial == null ||
            mapData == null)
        {
            return;
        }

        foreach (MapZoneId zone in activeZones)
            SetZoneOverlay(zone, activeMaterial);

        foreach (MapZoneId zone in previewZones)
            SetZoneOverlay(zone, previewMaterial);
    }

    private void SetZoneOverlay(MapZoneId zone, Material material)
    {
        if (!MapZoneDefinition.IsBanEligible(zone) ||
            mapData == null)
        {
            return;
        }

        foreach (MapZoneTile entry in mapData.ZoneTiles)
        {
            if (entry.Zone != zone)
                continue;

            if (!tileOverlays.TryGetValue(
                    entry.Tile,
                    out MeshRenderer renderer) ||
                renderer == null)
            {
                renderer = CreateTileOverlay(entry.Tile);
                tileOverlays[entry.Tile] = renderer;
            }

            renderer.sharedMaterial = material;
        }
    }

    private MeshRenderer CreateTileOverlay(Vector2Int tile)
    {
        GameObject tileObject =
            GameObject.CreatePrimitive(PrimitiveType.Quad);

        tileObject.name =
            $"Zone Test Tile ({tile.x}, {tile.y})";

        tileObject.transform.SetParent(overlayRoot, false);
        tileObject.transform.localPosition =
            mapData.GetTileLocalCenter(tile) +
            Vector3.up * overlayHeight;

        tileObject.transform.localRotation =
            Quaternion.Euler(-90f, 0f, 0f);

        tileObject.transform.localScale =
            new Vector3(mapData.TileSize, mapData.TileSize, 1f);

        Collider tileCollider =
            tileObject.GetComponent<Collider>();

        if (tileCollider != null)
            Destroy(tileCollider);

        MeshRenderer renderer =
            tileObject.GetComponent<MeshRenderer>();

        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = 10;

        return renderer;
    }

    private void ResetTest()
    {
#if UNITY_EDITOR
        testRunning = false;
        testComplete = false;
        previewRemaining = 0f;

        activeZones.Clear();
        previewZones.Clear();
        damageTimers.Clear();

        ClearOverlay();

        ResolveTestCharacters();
        ResetCharacterHealth(teamACharacter);
        ResetCharacterHealth(teamBCharacter);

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

    private void ClearOverlay()
    {
        if (overlayRoot != null)
            DestroyRuntimeObject(overlayRoot.gameObject);

        overlayRoot = null;
        tileOverlays.Clear();

        if (activeMaterial != null)
            DestroyRuntimeObject(activeMaterial);

        if (previewMaterial != null)
            DestroyRuntimeObject(previewMaterial);

        activeMaterial = null;
        previewMaterial = null;
    }

    private static void DestroyRuntimeObject(UnityEngine.Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(target);
        else
            UnityEngine.Object.DestroyImmediate(target);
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
        ClearOverlay();
    }
}
