using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed class NetworkTeamLobbyPanel : MonoBehaviour
    {
        private const int TeamCapacity = 3;
        private static readonly Color Shell = new Color32(18, 22, 28, 255);
        private static readonly Color Ink = new Color32(237, 243, 240, 255);
        private static readonly Color Muted = new Color32(155, 173, 177, 255);
        private static readonly Color Mint = new Color32(135, 232, 172, 255);
        private static readonly Color Amber = new Color32(234, 189, 117, 255);

        private bool showRoster;
        private bool exitMenuOpen;
        private NetworkManager manager;

        private readonly List<Texture2D> generatedTextures =
            new List<Texture2D>();

        private Texture2D shellTexture;
        private GUIStyle titleStyle;
        private GUIStyle statusStyle;
        private GUIStyle sectionStyle;
        private GUIStyle bodyStyle;
        private GUIStyle noteStyle;
        private GUIStyle teamHeadingStyle;
        private GUIStyle roleHeadingStyle;
        private GUIStyle startHeadingStyle;
        private GUIStyle startNoteStyle;
        private GUIStyle badgeStyle;


        private void Awake()
        {
            manager = NetworkManager.singleton;
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape) ||
                ThirdPartyLicensePanel.IsOpen || ThirdPartyLicensePanel.HandledEscapeThisFrame)
                return;

            NetworkPlayerRoleState local = GetLocalPlayerState();
            if (local == null || !local.IsMatchStarted)
                exitMenuOpen = !exitMenuOpen;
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
            if (ThirdPartyLicensePanel.IsOpen)
                return;
            GameUiFont.ApplyToGui();
            if (manager == null)
                manager = NetworkManager.singleton;

            NetworkPlayerRoleState local = GetLocalPlayerState();
            if (local != null && local.IsMatchStarted)
                return;

            EnsureStyles();
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            if (scale <= 0f)
                return;

            float width = Screen.width / scale;
            float height = Screen.height / scale;
            var players = GetPlayers();
            bool isHost = manager != null && manager.mode == NetworkManagerMode.Host;
            Matrix4x4 previousMatrix = GUI.matrix;
            bool wasEnabled = GUI.enabled;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            try
            {
                LobbyArtwork.Draw(LobbyArtwork.Header, new Rect(0f, 0f, width, 65f));
                GUI.Label(new Rect(34f, 0f, 470f, 65f), "대환장 FPS", titleStyle);
                GUI.enabled = wasEnabled && !exitMenuOpen;
                if (DrawModeButton(new Rect(width - 788f, 13f, 180f, 37f), "게임 종료", false))
                {
                    exitMenuOpen = true;
                    GUI.enabled = false;
                }
                if (DrawModeButton(new Rect(width - 590f, 13f, 180f, 37f), "라이선스", false))
                    ThirdPartyLicensePanel.Open();
                var connectionBadge = new Rect(width - 392f, 13f, 170f, 37f);
                var countBadge = new Rect(width - 208f, 13f, 176f, 37f);
                bool connected = isHost || NetworkClient.isConnected;
                LobbyArtwork.Draw(connected ? LobbyArtwork.AccentButton : LobbyArtwork.Header, connectionBadge);
                LobbyArtwork.Draw(LobbyArtwork.Header, countBadge);
                string connectionLabel = isHost ? "HOST ONLINE" : NetworkClient.isConnected
                    ? "CLIENT ONLINE" : NetworkClient.active ? "CONNECTING" : "OFFLINE";
                DrawLabel(connectionBadge, connectionLabel, badgeStyle, connected ? Mint : Muted);
                DrawLabel(countBadge, $"{players.Count}/6 CONNECTED", badgeStyle, Ink);

                if (local == null)
                    showRoster = false;

                float center = width * 0.5f;
                float top = (height - 900f) * 0.5f + 167f;
                if (!showRoster && local != null && local.Team == ChaosTeam.Unassigned)
                    GUI.Label(new Rect(center - 460f, top - 39f, 920f, 28f),
                        "팀 이름을 클릭한 뒤 역할을 선택하세요.", noteStyle);

                if (showRoster)
                {
                    const float rosterWidth = 884f;
                    const float horizontalPadding = 32f;
                    float rosterHeight = Mathf.Max(295f, 142f + players.Count * 69f);
                    float rosterLeft = center - rosterWidth * 0.5f;
                    DrawRosterArt(RosterPanel, Rect.MinMaxRect(
                        rosterLeft - horizontalPadding, top - 20f,
                        rosterLeft + rosterWidth + horizontalPadding, top + rosterHeight + 32f));
                    GUI.BeginGroup(new Rect(rosterLeft, top, rosterWidth, rosterHeight));
                    DrawRoster(players, rosterHeight, isHost, CountTeam(players, ChaosTeam.TeamA),
                        CountTeam(players, ChaosTeam.TeamB));
                    GUI.EndGroup();
                }
                else
                {
                    DrawTeamCard(new Rect(center - 464f, top, 448f, 520f),
                        ChaosTeam.TeamA, players, local, new Color32(73, 211, 224, 255));
                    DrawTeamCard(new Rect(center + 16f, top, 448f, 520f),
                        ChaosTeam.TeamB, players, local, new Color32(244, 155, 88, 255));
                }

                if (local != null && !showRoster)
                {
                    if (DrawModeButton(new Rect(32f, height - 89f, 188f, 49f),
                            "참가자 목록", false))
                        showRoster = !showRoster;

                    if (local.Role != PlayerRole.Unassigned &&
                        DrawModeButton(new Rect(230f, height - 89f, 138f, 49f), "역할 해제", false))
                        local.RequestRole(PlayerRole.Unassigned);
                }

                DrawStartButton(local, players, isHost, width, height);
                GUI.enabled = wasEnabled;
                if (exitMenuOpen)
                    DrawExitMenu(width, height, isHost);
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.enabled = wasEnabled;
            }
        }

        private void DrawExitMenu(float width, float height, bool isHost)
        {
            var rect = new Rect((width - 440f) * 0.5f, (height - 174f) * 0.5f, 440f, 174f);
            Color previousColor = GUI.color;
            GUI.color = Muted;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Shell;
            GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f),
                Texture2D.whiteTexture);
            GUI.color = previousColor;
            DrawLabel(new Rect(rect.x + 24f, rect.y + 14f, rect.width - 48f, 32f),
                "게임 종료", sectionStyle, Ink);
            DrawLabel(new Rect(rect.x + 24f, rect.y + 54f, rect.width - 48f, 30f),
                isHost ? "종료하면 모든 참가자의 연결이 끊깁니다." : "게임을 종료할까요?",
                noteStyle, Ink);
            if (DrawModeButton(new Rect(rect.x + 24f, rect.y + 108f, 188f, 42f), "취소", false))
                exitMenuOpen = false;
            if (DrawModeButton(new Rect(rect.x + 228f, rect.y + 108f, 188f, 42f), "종료", true))
                MatchRoundHud.QuitGame();
        }

        private void DrawTeamCard(Rect rect, ChaosTeam team, List<NetworkPlayerRoleState> players,
            NetworkPlayerRoleState local, Color accent)
        {
            int count = CountTeam(players, team);
            bool selected = local != null && local.Team == team;
            bool isTeamA = team == ChaosTeam.TeamA;
            LobbyArtwork.Draw(isTeamA ? LobbyArtwork.TeamA : LobbyArtwork.TeamB, rect);
            Rect header = new Rect(rect.x + 14f, rect.y + 11f, rect.width - 28f, 52f);
            string teamName = team == ChaosTeam.TeamA ? "TEAM A" : "TEAM B";
            if (local != null && !selected && count < TeamCapacity &&
                GUI.Button(header, GUIContent.none, GUIStyle.none))
                local.RequestTeam(team);

            string teamCaption = selected ? $"{teamName}  {count}/3  ·  내 팀" : $"{teamName}  {count}/3 PLAYERS";
            DrawLabel(header, teamCaption, teamHeadingStyle, accent);

            DrawRoleSlot(rect, 82f, "HEAD", PlayerRole.Head, team, accent, players, local);
            DrawRoleSlot(rect, 214f, "BODY", PlayerRole.Body, team, accent, players, local);
            DrawRoleSlot(rect, 391f, "LEGS", PlayerRole.Legs, team, accent, players, local);

            if (selected && local.Role == PlayerRole.Body)
            {
                bool hand = BodyControlModePanel.UsesHand;
                if (DrawModeButton(new Rect(rect.x + 14f, rect.y + 338f, 204f, 37f), "HAND + VOICE", hand))
                    BodyControlModePanel.SelectMode(BodyControlModePanel.ControlMode.HandVoice);
                if (DrawModeButton(new Rect(rect.x + 230f, rect.y + 338f, 204f, 37f), "KEYBOARD + MOUSE", !hand))
                    BodyControlModePanel.SelectMode(BodyControlModePanel.ControlMode.KeyboardMouse);
            }
        }

        private void DrawRoleSlot(Rect card, float y, string label, PlayerRole role, ChaosTeam team,
            Color accent, List<NetworkPlayerRoleState> players, NetworkPlayerRoleState local)
        {
            NetworkPlayerRoleState occupant = players.Find(player => player.Team == team && player.Role == role);
            bool mine = occupant != null && occupant == local;
            bool available = local != null && local.Team == team && occupant == null;
            Rect rect = new Rect(card.x + 14f, card.y + y, card.width - 28f, 112f);
            Rect slot = team == ChaosTeam.TeamA
                ? (mine ? LobbyArtwork.SelectedA : LobbyArtwork.SlotA)
                : (mine ? LobbyArtwork.SelectedB : LobbyArtwork.SlotB);
            LobbyArtwork.Draw(slot, rect);

            if (available && GUI.Button(rect, GUIContent.none, GUIStyle.none))
                local.RequestRole(role);

            Rect icon = role == PlayerRole.Head ? LobbyArtwork.Head :
                role == PlayerRole.Body ? LobbyArtwork.Body : LobbyArtwork.Legs;
            float iconHeight = role == PlayerRole.Head ? 56f : 64f;
            float iconWidth = iconHeight * icon.width / icon.height;
            Color oldColor = GUI.color;
            GUI.color = accent;
            LobbyArtwork.Draw(icon, new Rect(rect.x + 66f - iconWidth * 0.5f,
                rect.center.y - iconHeight * 0.5f, iconWidth, iconHeight));
            GUI.color = oldColor;

            Color textColor = mine ? Shell : Ink;
            DrawLabel(new Rect(rect.x + 129f, rect.y + 15f, rect.width - 145f, 35f),
                label, roleHeadingStyle, textColor);
            string detail = occupant != null ? $"PLAYER {occupant.netId}" : available ? "선택 가능" : "빈 자리";
            if (mine)
                detail += " · 나";
            DrawLabel(new Rect(rect.x + 129f, rect.y + 55f, rect.width - 145f, 26f),
                detail, bodyStyle, mine ? Shell : Muted);
        }

        private bool DrawModeButton(Rect rect, string title, bool selected)
        {
            LobbyArtwork.Draw(selected ? LobbyArtwork.AccentButton : LobbyArtwork.NeutralButton, rect);
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            DrawLabel(rect, title, teamHeadingStyle, Ink);
            return clicked;
        }

        private void DrawStartButton(NetworkPlayerRoleState local, List<NetworkPlayerRoleState> players,
            bool isHost, float width, float height)
        {
            const float buttonHeight = 116f;
            Rect rect = new Rect(width - 399f, height - 26f - buttonHeight, 367f, buttonHeight);
            bool ready = isHost && local != null && CanStart(players);
            if (ready)
            {
                LobbyArtwork.Draw(LobbyArtwork.AccentButton, rect);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    local.RequestStartMatch();
                DrawLabel(rect, "START MATCH", startHeadingStyle, Ink);
            }
            else
            {
                LobbyArtwork.Draw(LobbyArtwork.NeutralButton, rect);
                DrawLabel(new Rect(rect.x + 12f, rect.y + 15f, rect.width - 24f, 47f),
                    "START MATCH", startHeadingStyle, Ink);
                DrawLabel(new Rect(rect.x + 12f, rect.y + 64f, rect.width - 24f, 28f),
                    local == null ? "로비에 먼저 접속하세요" :
                    isHost ? "양 팀의 인원과 역할을 배정하세요" : "호스트가 경기를 시작합니다", startNoteStyle, Ink);
            }
        }

        private static void DrawLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            Color previous = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = previous;
        }

        private static readonly Rect RosterPanel = new Rect(895, 305, 843, 158);
        private static readonly Rect RosterRowNeutral = new Rect(38, 107, 842, 153);
        private static readonly Rect RosterRowA = new Rect(38, 305, 842, 158);
        private static readonly Rect RosterRowB = new Rect(895, 106, 848, 155);
        private static readonly Rect RosterButton = new Rect(296, 520, 422, 94);
        private static readonly Rect RosterButtonA = new Rect(1059, 520, 419, 92);
        private static readonly Rect RosterButtonB = new Rect(296, 684, 422, 95);
        private static readonly Rect RosterButtonSelected = new Rect(1059, 685, 422, 95);
        private Texture2D rosterAtlas;
        private GUIStyle rosterRoleStyle;

        private void DrawRosterArt(Rect source, Rect target)
        {
            if (rosterAtlas == null)
                return;

            var uv = new Rect(source.x / rosterAtlas.width, 1f - source.yMax / rosterAtlas.height,
                source.width / rosterAtlas.width, source.height / rosterAtlas.height);
            GUI.DrawTextureWithTexCoords(target, rosterAtlas, uv, true);
        }

        private void DrawRoster(
            List<NetworkPlayerRoleState> players,
            float panelHeight,
            bool isHost,
            int teamACount,
            int teamBCount)
        {
            const float headerHeight = 65f;
            GUI.Label(new Rect(27f, 0f, 420f, headerHeight), "참가자 목록", roleHeadingStyle);
            GUI.Label(
                new Rect(581f, 0f, 272f, headerHeight),
                players.Count + " / 6 CONNECTED",
                statusStyle
            );

            var back = new Rect(317f, panelHeight - 55f, 250f, 40f);
            DrawRosterArt(RosterButton, back);
            if (GUI.Button(back, GUIContent.none, GUIStyle.none))
                showRoster = false;
            DrawLabel(back, "팀 화면으로 돌아가기", badgeStyle, Ink);

            if (players.Count == 0)
            {
                GUI.Label(
                    new Rect(24f, 75f, 560f, 48f),
                    "접속한 플레이어가 아직 없습니다.",
                    bodyStyle
                );
                return;
            }

            float rowStartY = headerHeight + 16f;
            const float rowHeight = 63f;
            const float rowGap = 6f;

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
            Rect card = new Rect(24f, y, 836f, height);
            Color teamColor = player.Team == ChaosTeam.TeamA ? (Color)new Color32(73, 211, 224, 255) :
                player.Team == ChaosTeam.TeamB ? (Color)new Color32(244, 155, 88, 255) : Muted;
            DrawRosterArt(player.Team == ChaosTeam.TeamA ? RosterRowA :
                player.Team == ChaosTeam.TeamB ? RosterRowB : RosterRowNeutral, card);

            bool isMe = player == GetLocalPlayerState();
            string playerName = $"PLAYER {player.netId}" + (isMe ? (isHost ? " (Host)" : " · 나") : "");
            DrawLabel(new Rect(43f, y, 220f, height), playerName, roleHeadingStyle, Ink);
            DrawLabel(new Rect(273f, y, 205f, height),
                player.Team == ChaosTeam.Unassigned ? "미배정" : TeamName(player.Team) + " - " + RoleName(player.Role), rosterRoleStyle, teamColor);

            if (!isHost)
                return;

            DrawAssignButton(
                player, ChaosTeam.TeamA, teamACount,
                new Rect(485f, y + 9f, 106f, 45f), "TEAM A"
            );
            DrawAssignButton(
                player, ChaosTeam.TeamB, teamBCount,
                new Rect(605f, y + 9f, 106f, 45f), "TEAM B"
            );

            Rect clear = new Rect(725f, y + 9f, 112f, 45f);
            DrawRosterArt(player.Team == ChaosTeam.Unassigned ? RosterButtonSelected : RosterButton, clear);
            if (GUI.Button(clear, GUIContent.none, GUIStyle.none))
            {
                GetLocalPlayerState()?.RequestHostAssignTeam(
                    player.netId,
                    ChaosTeam.Unassigned
                );
            }
            DrawLabel(clear, "미배정", teamHeadingStyle, Ink);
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
            bool isTeamA = targetTeam == ChaosTeam.TeamA;
            DrawRosterArt(selected ? (isTeamA ? RosterButtonA : RosterButtonB) : RosterButton, rect);
            if (canAssign && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                GetLocalPlayerState()?.RequestHostAssignTeam(
                    player.netId,
                    targetTeam
                );
            }

            Color teamColor = isTeamA ? new Color32(73, 211, 224, 255) : new Color32(244, 155, 88, 255);
            DrawLabel(rect, label, teamHeadingStyle, selected ? teamColor : canAssign ? Ink : Muted);
        }

        private void EnsureStyles()
        {
            if (shellTexture != null)
                return;

            shellTexture = MakeTexture(new Color(Shell.r, Shell.g, Shell.b, 0.92f));

            rosterAtlas = Resources.Load<Texture2D>("Lobby/Roster");
            rosterRoleStyle = MakeLabelStyle(22, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
            titleStyle = MakeLabelStyle(30, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            statusStyle = MakeLabelStyle(15, FontStyle.Bold, Mint, TextAnchor.MiddleRight);
            sectionStyle = MakeLabelStyle(17, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            teamHeadingStyle = MakeLabelStyle(25, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            roleHeadingStyle = MakeLabelStyle(27, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
            startHeadingStyle = MakeLabelStyle(36, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            startNoteStyle = MakeLabelStyle(17, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            badgeStyle = MakeLabelStyle(20, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            bodyStyle = MakeLabelStyle(15, FontStyle.Bold, Ink, TextAnchor.MiddleLeft);
            noteStyle = MakeLabelStyle(14, FontStyle.Normal, Muted, TextAnchor.MiddleLeft);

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
