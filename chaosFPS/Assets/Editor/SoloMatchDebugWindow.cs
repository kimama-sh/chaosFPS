using ChaosFPS.Networking;
using Mirror;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SoloMatchDebugWindow : EditorWindow
{
    private const string LobbyPath = "Assets/Scenes/TeamLobbyScene.unity";

    [SerializeField] private int inputMode;
    private static readonly string[] InputModes = { "키보드 + 마우스", "손 + 음성" };

    private bool startingHost;
    private double startDeadline;
    private string status;

    [MenuItem("FPS Tools/Solo Match Debug")]
    private static void Open()
    {
        GetWindow<SoloMatchDebugWindow>("Solo Match Debug");
    }

    private void OnInspectorUpdate()
    {
        if (startingHost)
        {
            var local = GetLocalPlayer();
            if (local != null)
            {
                startingHost = false;
                status = local.ServerStartSoloDebugMatch(PlayerRole.Body)
                    ? null
                    : "혼자 테스트 경기를 시작하지 못했습니다. Play를 종료한 뒤 다시 시도하세요.";
            }
            else if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup >= startDeadline)
            {
                startingHost = false;
                status = "Host 연결을 확인하지 못했습니다. Unity Console을 확인하세요.";
            }
        }

        Repaint();
    }

    private void OnGUI()
    {
        bool inLobby = SceneManager.GetActiveScene().path == LobbyPath;
        var local = GetLocalPlayer();
        bool inSoloMatch = EditorApplication.isPlaying && local != null && local.IsSoloDebugMatch &&
                           SceneManager.GetActiveScene().name == MatchSceneNames.Game;

        if (inSoloMatch)
        {
            EditorGUILayout.LabelField("현재 역할", $"{local.Team} / {local.Role}");
            EditorGUILayout.LabelField("BODY 조작", InputModes[BodyControlModePanel.UsesHand ? 1 : 0]);
            DrawTeamControls(local, ChaosTeam.TeamA);
            DrawTeamControls(local, ChaosTeam.TeamB);
            return;
        }

        EditorGUILayout.HelpBox(
            "TeamLobbyScene을 열고 Play를 누른 뒤 이 창에서 혼자 테스트 경기를 시작하세요. " +
            "게임 화면에서 조작하고, 이 창에서 팀과 역할을 바꿀 수 있습니다.",
            MessageType.Info);

        var manager = NetworkManager.singleton;
        using (new EditorGUI.DisabledScope(
                   !EditorApplication.isPlaying || !inLobby || manager == null ||
                   NetworkServer.active || NetworkClient.active || startingHost))
        {
            inputMode = EditorGUILayout.Popup("BODY 조작", inputMode, InputModes);
            if (GUILayout.Button("혼자 테스트 경기 시작"))
            {
                BodyControlModePanel.SelectMode(inputMode == 0
                    ? BodyControlModePanel.ControlMode.KeyboardMouse
                    : BodyControlModePanel.ControlMode.HandVoice);
                status = null;
                startingHost = true;
                startDeadline = EditorApplication.timeSinceStartup + 15;
                manager.maxConnections = 1;
                manager.StartHost();
            }
        }

        if (status != null)
            EditorGUILayout.HelpBox(status, MessageType.Warning);
    }

    private static void DrawTeamControls(NetworkPlayerRoleState local, ChaosTeam team)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(team.ToString(), GUILayout.Width(55));
            if (GUILayout.Button("HEAD"))
                local.ServerSetSoloDebugRole(team, PlayerRole.Head);
            if (GUILayout.Button("BODY"))
                local.ServerSetSoloDebugRole(team, PlayerRole.Body);
            if (GUILayout.Button("LEGS"))
                local.ServerSetSoloDebugRole(team, PlayerRole.Legs);
        }
    }

    private static NetworkPlayerRoleState GetLocalPlayer()
    {
        var identity = NetworkClient.localPlayer;
        return identity != null ? identity.GetComponent<NetworkPlayerRoleState>() : null;
    }
}
