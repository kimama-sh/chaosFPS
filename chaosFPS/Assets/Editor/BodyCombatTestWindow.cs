#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using ChaosFPS.Body;
using ChaosFPS.Networking;
using Mirror;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Place this file in Assets/Editor. All test-state changes are Play-mode-only.
[InitializeOnLoad]
public sealed class BodyCombatTestWindow : EditorWindow
{
    const string PendingKey = "BodyCombatTest.Pending";
    const string WebcamKey = "BodyCombatTest.Webcam";
    const ushort TestPort = 17840;
    [SerializeField] bool useWebcam;
    static string message = "MatchScene을 열고 Host / Client를 각각 실행하세요.";

    static BodyCombatTestWindow()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("FPS Tools/Body Combat Test")]
    static void Open()
    {
        var window = GetWindow<BodyCombatTestWindow>("Body Combat Test");
        window.minSize = new Vector2(400, 450);
        window.Show();
    }

    void OnInspectorUpdate() { Repaint(); }

    void OnGUI()
    {
        EditorGUILayout.LabelField("BODY 전투 테스트 · 에디터 전용", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("6인 로비 대신 두 창의 역할만 임시 지정합니다. 씬·프리팹은 저장하지 않습니다.", MessageType.Info);
        bool webcam = EditorGUILayout.Toggle("이 창에서 웹캠 사용", useWebcam);
        if (webcam != useWebcam)
        {
            useWebcam = webcam;
            if (EditorApplication.isPlaying) ApplyWebcam(webcam);
        }
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(NetworkServer.active || NetworkClient.active || EditorApplication.isCompiling))
        {
            if (GUILayout.Button("원본: 테스트 Host 시작", GUILayout.Height(32))) Start("host", useWebcam);
            if (GUILayout.Button("클론: 테스트 Client 접속", GUILayout.Height(32))) Start("client", useWebcam);
        }
        int players = NetworkServer.active ? Players().Length : 0;
        EditorGUILayout.LabelField(NetworkServer.active ? $"Host 접속 인원: {players} / 2" :
            NetworkClient.isConnected ? "Client 연결됨" : "연결 전");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Host 창에서 역할 지정", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(!NetworkServer.active || players != 2))
        {
            if (GUILayout.Button("Host = HEAD / Client = BODY")) Configure(PlayerRole.Head, PlayerRole.Body);
            if (GUILayout.Button("Host = BODY / Client = HEAD")) Configure(PlayerRole.Body, PlayerRole.Head);
            if (GUILayout.Button("Host = BODY / Client = LEGS")) Configure(PlayerRole.Body, PlayerRole.Legs);
            if (GUILayout.Button("TeamA BODY / TeamB HEAD")) Configure(PlayerRole.Body, PlayerRole.Head, true);
            if (GUILayout.Button("TeamA BODY / TeamB BODY")) Configure(PlayerRole.Body, PlayerRole.Body, true);
            if (GUILayout.Button("TeamA BODY / TeamB LEGS"))
                Configure(PlayerRole.Body, PlayerRole.Legs, true);

            if (GUILayout.Button("TeamB 최루탄 효과 3초"))
                TeamCharacterNetworkController.FindServerTeam(ChaosTeam.TeamB)?.ServerApplyTearGas();
            if (GUILayout.Button("표적 HP · 탄약 · 배치 초기화")) ResetArena();
        }
        EditorGUILayout.Space();
        var identity = NetworkClient.localPlayer;
        var local = identity != null ? identity.GetComponent<NetworkPlayerRoleState>() : null;
        var character = local != null ? TeamCharacterNetworkController.FindClientTeam(local.Team) : null;
        var weapon = character != null ? character.GetComponent<TeamShotgunState>() : null;
        EditorGUILayout.LabelField("현재 역할", local != null ? $"{local.Team} / {local.Role}" : "미지정");
        if (weapon != null)
            EditorGUILayout.LabelField("서버 탄약", $"{weapon.RoundsInMagazine}/2" +
                (weapon.IsReloading ? $" · 장전 {weapon.ReloadRemaining:0.0}s" : ""));
        using (new EditorGUI.DisabledScope(local == null || local.Role != PlayerRole.Body || !local.IsMatchStarted))
        {
            if (GUILayout.Button("BODY: 조준 방향으로 한 발 발사", GUILayout.Height(32)))
            {
                if (character != null && character.BodyAim != null)
                    identity.GetComponent<BodyFireRequest>().RequestFire(character.BodyAim.GetAimRay().direction);
            }
            if (GUILayout.Button("BODY: 장전 요청")) identity.GetComponent<BodyFireRequest>().RequestReload();
        }
        EditorGUILayout.HelpBox(message, MessageType.None);
        EditorGUILayout.HelpBox("Game 화면에서도 클릭 / R을 사용할 수 있습니다. 종료할 때는 두 창 모두 Play를 끄세요.", MessageType.Info);
    }

    static void Start(string mode, bool webcam)
    {
        if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().name != "MatchScene")
        {
            message = "MatchScene 하나만 열어주세요. 다른 씬을 덮어쓰지는 않습니다.";
            return;
        }
        SessionState.SetBool(WebcamKey, webcam);
        if (EditorApplication.isPlaying) StartSession(mode, webcam);
        else
        {
            SessionState.SetString(PendingKey, mode);
            EditorApplication.isPlaying = true;
        }
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        string mode = SessionState.GetString(PendingKey, "");
        SessionState.SetString(PendingKey, "");
        if (mode != "") EditorApplication.delayCall += () => StartSession(mode, SessionState.GetBool(WebcamKey, false));
    }

    static void ApplyWebcam(bool active)
    {
        foreach (var input in UnityEngine.Object.FindObjectsOfType<BodyHandInput>(true)) input.enabled = active;
    }

    static void StartSession(string mode, bool webcam)
    {
        if (!EditorApplication.isPlaying) return;
        if (NetworkManager.singleton != null || NetworkServer.active || NetworkClient.active)
        {
            message = "기존 NetworkManager가 있습니다. 두 창 모두 Play를 끈 뒤 다시 시작하세요.";
            return;
        }
        ApplyWebcam(webcam);
        foreach (var flow in UnityEngine.Object.FindObjectsOfType<OfflineRoundFlowTest>(true)) flow.enabled = false;
        foreach (var panel in UnityEngine.Object.FindObjectsOfType<MapZoneProgressionTest>(true)) panel.enabled = false;
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/NetworkPlayer.prefab");
        if (playerPrefab == null) { message = "NetworkPlayer 프리팹을 찾지 못했습니다."; return; }

        var testCharacters = UnityEngine.Object.FindObjectsOfType<TeamCharacterNetworkController>(true);
        foreach (var character in testCharacters)
        {
            var camera = character.BodyAim?.ViewCamera;
            if (camera == null) continue;

            foreach (var target in testCharacters)
            {
                if (target == character) continue;
                foreach (var renderer in target.GetComponentsInChildren<Renderer>(true))
                    camera.cullingMask |= 1 << renderer.gameObject.layer;
            }
        }

        var root = new GameObject("[TEST] Combat Network Manager");
        var transport = root.AddComponent<kcp2k.KcpTransport>();
        transport.port = TestPort;
        var manager = root.AddComponent<NetworkManager>();
        manager.transport = transport;
        manager.playerPrefab = playerPrefab;
        manager.networkAddress = "127.0.0.1";
        manager.runInBackground = true;
        if (mode == "host") manager.StartHost(); else manager.StartClient();

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "[TEST] Combat Floor";
        floor.transform.position = new Vector3(0, 49, 0);
        floor.transform.localScale = new Vector3(24, 1, 24);
        message = mode == "host" ? "Client 접속 후 위의 역할 조합을 선택하세요." : "Host에서 역할을 지정하면 카메라가 연결됩니다.";
    }

    static NetworkPlayerRoleState[] Players() => NetworkServer.spawned.Values
        .Where(identity => identity != null)
        .Select(identity => identity.GetComponent<NetworkPlayerRoleState>())
        .Where(player => player != null && player.connectionToClient != null).ToArray();

    static void SetField(NetworkBehaviour component, string name, object value)
    {
        var field = component.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new MissingFieldException(component.GetType().Name, name);
        field.SetValue(component, value);
        component.SetDirty();
    }

    static void Configure(PlayerRole hostRole, PlayerRole clientRole, bool clientOnTeamB = false)
    {
        var players = Players();
        if (!NetworkServer.active || players.Length != 2) return;
        foreach (var player in players)
        {
            bool isHost = player.connectionToClient == NetworkServer.localConnection;
            SetField(player, "team", clientOnTeamB && !isHost ? ChaosTeam.TeamB : ChaosTeam.TeamA);
            SetField(player, "role", player.connectionToClient == NetworkServer.localConnection ? hostRole : clientRole);
            SetField(player, "matchStarted", true);
        }
        ResetArena();
        message = $"Host TeamA / {hostRole}, Client {(clientOnTeamB ? "TeamB" : "TeamA")} / {clientRole}.";
    }

    static void ResetArena()
    {
        if (!NetworkServer.active) return;
        var round = MatchRoundController.Instance;
        if (round == null) { message = "MatchRoundController를 찾지 못했습니다."; return; }
        // Freeze automatic progression and victory scene changes only for this Play session.
        round.enabled = false;
        var unbind = typeof(MatchRoundController).GetMethod("UnbindDeathHandlers", BindingFlags.Instance | BindingFlags.NonPublic);
        if (unbind == null) throw new MissingMethodException("UnbindDeathHandlers");
        unbind.Invoke(round, null);
        SetField(round, "flowState", MatchRoundFlowState.RoundActive);
        var teamA = TeamCharacterNetworkController.FindServerTeam(ChaosTeam.TeamA);
        var teamB = TeamCharacterNetworkController.FindServerTeam(ChaosTeam.TeamB);
        if (teamA == null || teamB == null) { message = "두 팀 캐릭터가 모두 필요합니다."; return; }
        var characters = new[] { teamA, teamB };
        var players = Players();
        for (int i = 0; i < characters.Length; i++)
        {
            var character = characters[i];
            character.transform.SetPositionAndRotation(new Vector3(0, 50, i * 4f), Quaternion.identity);
            character.ServerResetRoundState();
            if (character.LegMovement != null)
                character.LegMovement.enabled = players.Any(player =>
                    player.Team == character.Team && player.Role == PlayerRole.Legs);
        }

        var hostBodyCamera = teamA.BodyAim?.ViewCamera;
        if (hostBodyCamera != null)
        {
            Vector3 cameraGroundPosition = hostBodyCamera.transform.position;
            cameraGroundPosition.y = teamA.transform.position.y;
            Vector3 forward = Vector3.ProjectOnPlane(hostBodyCamera.transform.forward, Vector3.up).normalized;
            teamB.transform.position = cameraGroundPosition + forward * 4f;
        }
        Physics.SyncTransforms();
        message = "표적 HP, 팀 탄약과 배치를 초기화했습니다. 자동 라운드 진행은 테스트 중 멈춰 있습니다.";
    }
}
#endif
