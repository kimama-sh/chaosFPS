using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class NetworkTeamLobbyPanel : MonoBehaviour
    {
        private const int TeamCapacity = 3;
        private const float DesignWidth = 620f;
        private const float DesignHeight = 710f;

        private static readonly Color Shell = new Color32(18, 22, 28, 255);
        private static readonly Color Surface = new Color32(12, 22, 28, 255);
        private static readonly Color Stroke = new Color32(48, 67, 75, 255);
        private static readonly Color Ink = new Color32(237, 243, 240, 255);
        private static readonly Color Muted = new Color32(155, 173, 177, 255);
        private static readonly Color Mint = new Color32(135, 232, 172, 255);
        private static readonly Color ActiveSurface = new Color32(25, 62, 46, 255);
        private static readonly Color Amber = new Color32(234, 189, 117, 255);

        private Rect windowRect = new Rect(18f, 18f, DesignWidth, DesignHeight);
        private int windowId;
        private NetworkManager manager;

        private readonly List<Texture2D> generatedTextures =
            new List<Texture2D>();

        private GUIStyle windowStyle;
        private GUIStyle titleStyle;
        private GUIStyle statusStyle;
        private GUIStyle sectionStyle;
        private GUIStyle bodyStyle;
        private GUIStyle secondaryStyle;
        private GUIStyle teamButtonStyle;
        private GUIStyle selectedTeamButtonStyle;
        private GUIStyle assignmentButtonStyle;
        private GUIStyle selectedAssignmentButtonStyle;
        private GUIStyle disabledButtonStyle;
        private GUIStyle startButtonStyle;
        private GUIStyle disabledStartButtonStyle;
        private GUIStyle noteStyle;

        private Texture2D surfaceTexture;
        private Texture2D strokeTexture;
        private Texture2D mintTexture;
        private Texture2D activeTexture;

        private void Awake()
        {
            windowId = GetInstanceID();
            manager = NetworkManager.singleton;
        }

        private void OnDestroy()
        {
            foreach (Texture2D texture in generatedTextures)
            {
                if (texture != null)
                    Destroy(texture);
            }

            generatedTextures.Clear();
        }

        private void OnGUI()
        {
            if (manager == null)
                manager = NetworkManager.singleton;

            if (!NetworkClient.active || !NetworkClient.isConnected)
                return;

            NetworkPlayerRoleState local = GetLocalPlayerState();
            if (local != null && local.IsMatchStarted)
                return;

            EnsureStyles();

            float scale = Mathf.Min(1.15f,
                Screen.width / (DesignWidth + 36f), Screen.height / (DesignHeight + 36f));
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            windowRect.width = DesignWidth;
            windowRect.height = DesignHeight;
            windowRect.x = 18f;
            windowRect.y = 18f;

            GUI.Window(
                windowId,
                windowRect,
                DrawWindow,
                GUIContent.none,
                windowStyle
            );

            GUI.matrix = previousMatrix;
        }

        private void DrawWindow(int id)
        {
            NetworkPlayerRoleState local = GetLocalPlayerState();
            if (local == null)
            {
                DrawHeader(false);
                GUI.Label(
                    new Rect(24f, 105f, 560f, 48f),
                    "플레이어 상태를 기다리는 중...",
                    bodyStyle
                );
                GUI.DragWindow(new Rect(0f, 0f, DesignWidth, 68f));
                return;
            }

            List<NetworkPlayerRoleState> players = GetPlayers();
            int teamACount = CountTeam(players, ChaosTeam.TeamA);
            int teamBCount = CountTeam(players, ChaosTeam.TeamB);
            bool isHost = manager != null &&
                          manager.mode == NetworkManagerMode.Host;

            DrawHeader(isHost);
            DrawTeamPicker(local, teamACount, teamBCount);
            DrawRoster(players, isHost, teamACount, teamBCount);
            DrawFooter(local, players, isHost);

            GUI.DragWindow(new Rect(0f, 0f, DesignWidth, 68f));
        }

        private void DrawHeader(bool isHost)
        {
            GUI.DrawTexture(new Rect(0f, 0f, 5f, DesignHeight), mintTexture);
            GUI.Label(new Rect(24f, 15f, 320f, 45f), "TEAM LOBBY", titleStyle);

            string connection = isHost ? "HOST ONLINE" : "CLIENT ONLINE";
            GUI.Label(
                new Rect(390f, 23f, 204f, 28f),
                "■  " + connection,
                statusStyle
            );

            GUI.DrawTexture(new Rect(22f, 68f, 576f, 1f), strokeTexture);
        }

        private void DrawTeamPicker(
            NetworkPlayerRoleState local,
            int teamACount,
            int teamBCount)
        {
            GUI.Label(new Rect(24f, 82f, 260f, 26f), "YOUR TEAM", sectionStyle);
            GUI.Label(
                new Rect(300f, 82f, 294f, 26f),
                "현재 선택: " + TeamName(local.Team),
                secondaryStyle
            );

            float cardY = 112f;
            float cardWidth = 282f;
            float cardHeight = 74f;

            DrawTeamButton(
                new Rect(22f, cardY, cardWidth, cardHeight),
                local,
                ChaosTeam.TeamA,
                teamACount
            );

            DrawTeamButton(
                new Rect(316f, cardY, cardWidth, cardHeight),
                local,
                ChaosTeam.TeamB,
                teamBCount
            );
        }

        private void DrawTeamButton(
            Rect rect,
            NetworkPlayerRoleState local,
            ChaosTeam team,
            int count)
        {
            bool selected = local.Team == team;
            bool canSelect = count < TeamCapacity || selected;
            GUIStyle style = selected
                ? selectedTeamButtonStyle
                : canSelect ? teamButtonStyle : disabledButtonStyle;

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && canSelect;

            string label = (team == ChaosTeam.TeamA ? "TEAM A" : "TEAM B") +
                           "\n" + count + " / " + TeamCapacity + " PLAYERS";

            if (GUI.Button(rect, label, style))
                local.RequestTeam(team);

            GUI.enabled = previousEnabled;

            if (selected)
                GUI.DrawTexture(new Rect(rect.x, rect.y, 5f, rect.height), mintTexture);
        }

        private void DrawRoster(
            List<NetworkPlayerRoleState> players,
            bool isHost,
            int teamACount,
            int teamBCount)
        {
            GUI.Label(new Rect(24f, 201f, 300f, 25f), "PLAYER ROSTER", sectionStyle);
            GUI.Label(
                new Rect(430f, 201f, 164f, 25f),
                players.Count + " / 6 CONNECTED",
                secondaryStyle
            );

            if (players.Count == 0)
            {
                GUI.Label(
                    new Rect(24f, 238f, 560f, 48f),
                    "접속한 플레이어가 아직 없습니다.",
                    bodyStyle
                );
                return;
            }

            const float rowStartY = 233f;
            const float rowHeight = 48f;
            const float rowGap = 2f;

            for (int i = 0; i < players.Count; i++)
            {
                NetworkPlayerRoleState player = players[i];
                float y = rowStartY + i * (rowHeight + rowGap);
                DrawPlayerRow(
                    player,
                    isHost,
                    teamACount,
                    teamBCount,
                    y,
                    rowHeight
                );
            }
        }

        private void DrawPlayerRow(
            NetworkPlayerRoleState player,
            bool isHost,
            int teamACount,
            int teamBCount,
            float y,
            float height)
        {
            GUI.DrawTexture(new Rect(22f, y, 576f, height), surfaceTexture);
            GUI.DrawTexture(new Rect(22f, y, 3f, height), strokeTexture);

            GUI.Label(
                new Rect(34f, y + 3f, 330f, 21f),
                "PLAYER " + player.netId,
                bodyStyle
            );
            GUI.Label(
                new Rect(34f, y + 24f, 330f, 19f),
                TeamName(player.Team) + "   /   " + RoleName(player.Role),
                secondaryStyle
            );

            if (!isHost)
                return;

            DrawAssignButton(
                player, ChaosTeam.TeamA, teamACount,
                new Rect(378f, y + 6f, 58f, 36f), "A"
            );
            DrawAssignButton(
                player, ChaosTeam.TeamB, teamBCount,
                new Rect(442f, y + 6f, 58f, 36f), "B"
            );

            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled;
            if (GUI.Button(
                    new Rect(506f, y + 6f, 58f, 36f),
                    player.Team == ChaosTeam.Unassigned ? "—" : "×",
                    player.Team == ChaosTeam.Unassigned
                        ? selectedAssignmentButtonStyle
                        : assignmentButtonStyle))
            {
                GetLocalPlayerState()?.RequestHostAssignTeam(
                    player.netId,
                    ChaosTeam.Unassigned
                );
            }
            GUI.enabled = oldEnabled;
        }

        private void DrawAssignButton(
            NetworkPlayerRoleState player,
            ChaosTeam targetTeam,
            int teamCount,
            Rect rect,
            string label)
        {
            bool selected = player.Team == targetTeam;
            bool canAssign = teamCount < TeamCapacity || selected;
            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && canAssign;

            GUIStyle style = selected
                ? selectedAssignmentButtonStyle
                : canAssign ? assignmentButtonStyle : disabledButtonStyle;

            if (GUI.Button(rect, label, style))
            {
                GetLocalPlayerState()?.RequestHostAssignTeam(
                    player.netId,
                    targetTeam
                );
            }

            GUI.enabled = oldEnabled;
        }

        private void DrawFooter(
            NetworkPlayerRoleState local,
            List<NetworkPlayerRoleState> players,
            bool isHost)
        {
            GUI.DrawTexture(new Rect(22f, 548f, 576f, 1f), strokeTexture);

            DrawRolePicker(local);

            if (isHost)
            {
                bool canStart = CanStart(players);
                bool oldEnabled = GUI.enabled;
                GUI.enabled = oldEnabled && canStart;

                if (GUI.Button(
                        new Rect(22f, 610f, 576f, 58f),
                        "START MATCH  /  게임 시작",
                        canStart ? startButtonStyle : disabledStartButtonStyle))
                {
                    local.RequestStartMatch();
                }

                GUI.enabled = oldEnabled;

                GUI.Label(
                    new Rect(24f, 675f, 570f, 22f),
                    canStart
                        ? "시작 후에는 팀과 역할 선택이 잠깁니다."
                        : "양 팀의 인원 배정과 역할 선택을 완료해야 시작할 수 있습니다.",
                    secondaryStyle
                );
            }
            else
            {
                GUI.Label(
                    new Rect(24f, 618f, 570f, 35f),
                    "호스트가 팀 구성을 확정하고 게임을 시작할 때까지 대기 중입니다.",
                    secondaryStyle
                );
                GUI.Label(
                    new Rect(24f, 675f, 570f, 22f),
                    "시작 후에는 팀과 역할 선택이 잠깁니다.",
                    secondaryStyle
                );
            }
        }

        private void DrawRolePicker(NetworkPlayerRoleState local)
        {
            if (local.Team == ChaosTeam.Unassigned)
            {
                GUI.Label(new Rect(24f, 558f, 570f, 42f), "팀을 선택한 뒤 역할을 고르세요.", noteStyle);
                return;
            }

            DrawRoleChoice(local, PlayerRole.Head, new Rect(22f, 554f, 186f, 26f), "HEAD");
            DrawRoleChoice(local, PlayerRole.Body, new Rect(217f, 554f, 186f, 26f), "BODY");
            DrawRoleChoice(local, PlayerRole.Legs, new Rect(412f, 554f, 186f, 26f), "LEGS");

            if (local.Role != PlayerRole.Body) return;

            bool usesHand = BodyControlModePanel.UsesHand;
            if (GUI.Button(new Rect(22f, 582f, 282f, 24f), "HAND + VOICE",
                usesHand ? selectedAssignmentButtonStyle : assignmentButtonStyle))
                BodyControlModePanel.SelectMode(BodyControlModePanel.ControlMode.HandVoice);
            if (GUI.Button(new Rect(316f, 582f, 282f, 24f), "KEYBOARD + MOUSE",
                usesHand ? assignmentButtonStyle : selectedAssignmentButtonStyle))
                BodyControlModePanel.SelectMode(BodyControlModePanel.ControlMode.KeyboardMouse);
        }

        private void DrawRoleChoice(NetworkPlayerRoleState local, PlayerRole role, Rect rect, string label)
        {
            bool selected = local.Role == role;
            bool available = selected || !local.IsRoleTakenByTeammate(role);
            bool oldEnabled = GUI.enabled;
            GUI.enabled = oldEnabled && available;

            var style = selected ? selectedAssignmentButtonStyle :
                available ? assignmentButtonStyle : disabledButtonStyle;
            if (GUI.Button(rect, label, style) && !selected)
                local.RequestRole(role);

            GUI.enabled = oldEnabled;
        }

        private void EnsureStyles()
        {
            if (windowStyle != null)
                return;

            surfaceTexture = MakeTexture(Surface);
            strokeTexture = MakeTexture(Stroke);
            mintTexture = MakeTexture(Mint);
            activeTexture = MakeTexture(ActiveSurface);

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.normal.background = MakeTexture(Shell);
            windowStyle.onNormal.background = windowStyle.normal.background;
            windowStyle.border = new RectOffset(0, 0, 0, 0);
            windowStyle.padding = new RectOffset(0, 0, 0, 0);
            windowStyle.margin = new RectOffset(0, 0, 0, 0);

            titleStyle = MakeLabelStyle(30, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            statusStyle = MakeLabelStyle(15, FontStyle.Bold, Mint, TextAnchor.MiddleRight);
            sectionStyle = MakeLabelStyle(17, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            bodyStyle = MakeLabelStyle(15, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            secondaryStyle = MakeLabelStyle(13, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            noteStyle = MakeLabelStyle(14, FontStyle.Normal, Muted, TextAnchor.MiddleLeft);

            teamButtonStyle = MakeButtonStyle(
                Surface, new Color32(28, 43, 49, 255),
                new Color32(35, 52, 58, 255), Ink, 19
            );
            selectedTeamButtonStyle = MakeButtonStyle(
                ActiveSurface, new Color32(34, 78, 56, 255),
                new Color32(42, 92, 65, 255), Mint, 19
            );
            assignmentButtonStyle = MakeButtonStyle(
                Surface, new Color32(35, 52, 58, 255),
                new Color32(42, 62, 68, 255), Ink, 15
            );
            selectedAssignmentButtonStyle = MakeButtonStyle(
                ActiveSurface, new Color32(34, 78, 56, 255),
                new Color32(42, 92, 65, 255), Mint, 15
            );
            disabledButtonStyle = MakeButtonStyle(
                new Color32(28, 35, 39, 255),
                new Color32(28, 35, 39, 255),
                new Color32(28, 35, 39, 255), Muted, 15
            );
            startButtonStyle = MakeButtonStyle(
                Mint, new Color32(155, 242, 187, 255),
                new Color32(110, 210, 150, 255), Shell, 20
            );
            disabledStartButtonStyle = MakeButtonStyle(
                new Color32(48, 61, 64, 255),
                new Color32(48, 61, 64, 255),
                new Color32(48, 61, 64, 255), Muted, 19
            );
        }

        private GUIStyle MakeLabelStyle(
            int fontSize,
            FontStyle fontStyle,
            Color color,
            TextAnchor alignment)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = fontSize;
            style.fontStyle = fontStyle;
            style.alignment = alignment;
            style.normal.textColor = color;
            style.wordWrap = false;
            style.padding = new RectOffset(0, 0, 0, 0);
            return style;
        }

        private GUIStyle MakeButtonStyle(
            Color normal,
            Color hover,
            Color active,
            Color text,
            int fontSize)
        {
            GUIStyle style = new GUIStyle(GUI.skin.button);
            style.fontSize = fontSize;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.wordWrap = true;
            style.padding = new RectOffset(8, 8, 5, 5);
            style.border = new RectOffset(0, 0, 0, 0);
            style.margin = new RectOffset(0, 0, 0, 0);

            Texture2D normalTexture = MakeTexture(normal);
            Texture2D hoverTexture = MakeTexture(hover);
            Texture2D activeTexture = MakeTexture(active);

            style.normal.background = normalTexture;
            style.hover.background = hoverTexture;
            style.active.background = activeTexture;
            style.focused.background = normalTexture;
            style.onNormal.background = normalTexture;
            style.onHover.background = hoverTexture;
            style.onActive.background = activeTexture;
            style.onFocused.background = normalTexture;

            style.normal.textColor = text;
            style.hover.textColor = text;
            style.active.textColor = text;
            style.focused.textColor = text;
            style.onNormal.textColor = text;
            style.onHover.textColor = text;
            style.onActive.textColor = text;
            style.onFocused.textColor = text;
            return style;
        }

        private Texture2D MakeTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            generatedTextures.Add(texture);
            return texture;
        }

        private static NetworkPlayerRoleState GetLocalPlayerState()
        {
            NetworkIdentity localPlayer = NetworkClient.localPlayer;
            return localPlayer != null
                ? localPlayer.GetComponent<NetworkPlayerRoleState>()
                : null;
        }

        private static List<NetworkPlayerRoleState> GetPlayers()
        {
            var players = new List<NetworkPlayerRoleState>();

            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                if (identity == null)
                    continue;

                NetworkPlayerRoleState state =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (state != null)
                    players.Add(state);
            }

            players.Sort((a, b) => a.netId.CompareTo(b.netId));
            return players;
        }

        private static int CountTeam(
            List<NetworkPlayerRoleState> players,
            ChaosTeam team)
        {
            int count = 0;
            foreach (NetworkPlayerRoleState player in players)
            {
                if (player.Team == team)
                    count++;
            }
            return count;
        }

        private static bool CanStart(List<NetworkPlayerRoleState> players)
        {
            // 개발자용 2인 테스트
            if (TwoPlayerTestSettings.Enabled &&
                players.Count == 2)
            {
                int testTeamA = CountTeam(players, ChaosTeam.TeamA);
                int testTeamB = CountTeam(players, ChaosTeam.TeamB);

                if (testTeamA != 1 || testTeamB != 1)
                    return false;

                foreach (NetworkPlayerRoleState player in players)
                {
                    if (player.Role != PlayerRole.Legs)
                        return false;
                }

                return true;
            }

            // 기존 6인 게임 시작 조건
            if (players.Count != TeamCapacity * 2)
                return false;

            int teamA = CountTeam(players, ChaosTeam.TeamA);
            int teamB = CountTeam(players, ChaosTeam.TeamB);

            if (teamA != TeamCapacity || teamB != TeamCapacity)
                return false;

            foreach (NetworkPlayerRoleState player in players)
            {
                if (player.Team != ChaosTeam.TeamA &&
                    player.Team != ChaosTeam.TeamB)
                    return false;
            }

            return HasCompleteRoleSet(players, ChaosTeam.TeamA) &&
                HasCompleteRoleSet(players, ChaosTeam.TeamB);
        }

        private static bool HasCompleteRoleSet(
            List<NetworkPlayerRoleState> players,
            ChaosTeam targetTeam)
        {
            bool hasHead = false;
            bool hasBody = false;
            bool hasLegs = false;
            int playerCount = 0;

            foreach (NetworkPlayerRoleState player in players)
            {
                if (player.Team != targetTeam)
                    continue;

                playerCount++;

                switch (player.Role)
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

            return playerCount == TeamCapacity &&
                   hasHead &&
                   hasBody &&
                   hasLegs;
        }

        private static string TeamName(ChaosTeam team)
        {
            switch (team)
            {
                case ChaosTeam.TeamA:
                    return "TEAM A";
                case ChaosTeam.TeamB:
                    return "TEAM B";
                default:
                    return "UNASSIGNED";
            }
        }

        private static string RoleName(PlayerRole role)
        {
            return role == PlayerRole.Unassigned
                ? "ROLE NOT SELECTED"
                : role.ToString().ToUpperInvariant();
        }
    }
}
