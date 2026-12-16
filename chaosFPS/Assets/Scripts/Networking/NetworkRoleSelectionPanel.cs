using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkRoleSelectionPanel : MonoBehaviour
    {
        private const float PanelX = 660f;
        private const float PanelY = 18f;
        private const float PanelWidth = 340f;
        private const float PanelHeight = 205f;

        private static readonly PlayerRole[] Roles =
        {
            PlayerRole.Head,
            PlayerRole.Body,
            PlayerRole.Legs
        };

        private static readonly Color Shell =
            new Color32(18, 22, 28, 255);

        private static readonly Color Surface =
            new Color32(30, 40, 47, 255);

        private static readonly Color Stroke =
            new Color32(48, 67, 75, 255);

        private static readonly Color Ink =
            new Color32(237, 243, 240, 255);

        private static readonly Color Muted =
            new Color32(155, 173, 177, 255);

        private static readonly Color Mint =
            new Color32(135, 232, 172, 255);

        private static readonly Color ActiveSurface =
            new Color32(25, 62, 46, 255);

        private readonly List<Texture2D> generatedTextures =
            new List<Texture2D>();

        private int windowId;
        private GUIStyle windowStyle;
        private GUIStyle titleStyle;
        private GUIStyle noteStyle;
        private GUIStyle roleButtonStyle;
        private GUIStyle selectedRoleButtonStyle;
        private GUIStyle disabledRoleButtonStyle;
        private GUIStyle releaseButtonStyle;

        private void Awake()
        {
            windowId = GetInstanceID();
        }

        private void OnGUI()
        {
            GameUiFont.ApplyToGui();
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MatchSceneNames.Lobby)
                return;

            if (!NetworkClient.active || !NetworkClient.isConnected)
                return;

            NetworkPlayerRoleState local = GetLocalPlayerState();

            if (local == null || local.IsMatchStarted)
                return;

            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 900f, 0.72f, 1.15f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            GUI.Window(
                windowId,
                new Rect(PanelX, PanelY, PanelWidth, PanelHeight),
                id => DrawWindow(local),
                GUIContent.none,
                windowStyle
            );

            GUI.matrix = previousMatrix;
        }

        private void DrawWindow(NetworkPlayerRoleState local)
        {
            GUI.Label(
                new Rect(18f, 12f, PanelWidth - 36f, 31f),
                "YOUR ROLE",
                titleStyle
            );

            string teamText = local.Team == ChaosTeam.TeamA
                ? "TEAM A"
                : local.Team == ChaosTeam.TeamB
                    ? "TEAM B"
                    : "먼저 팀을 선택하세요.";

            GUI.Label(
                new Rect(18f, 46f, PanelWidth - 36f, 25f),
                teamText,
                noteStyle
            );

            float buttonWidth = 96f;
            float gap = 8f;
            float startX = 18f;

            for (int i = 0; i < Roles.Length; i++)
            {
                PlayerRole role = Roles[i];
                bool selected = local.Role == role;
                bool taken = local.IsRoleTakenByTeammate(role);
                bool canSelect =
                    local.Team != ChaosTeam.Unassigned &&
                    (!taken || selected);

                GUI.enabled = canSelect;

                GUIStyle style = selected
                    ? selectedRoleButtonStyle
                    : canSelect ? roleButtonStyle : disabledRoleButtonStyle;

                string label = role.ToString().ToUpperInvariant() +
                               (selected ? "\nSELECTED" : taken ? "\nTAKEN" : "");

                Rect buttonRect = new Rect(
                    startX + i * (buttonWidth + gap),
                    80f,
                    buttonWidth,
                    62f
                );

                if (GUI.Button(buttonRect, label, style))
                    local.RequestRole(role);
            }

            GUI.enabled = local.Role != PlayerRole.Unassigned;

            if (GUI.Button(
                    new Rect(18f, 154f, PanelWidth - 36f, 32f),
                    "RELEASE ROLE",
                    releaseButtonStyle))
            {
                local.RequestRole(PlayerRole.Unassigned);
            }

            GUI.enabled = true;

            GUI.DragWindow(new Rect(0f, 0f, PanelWidth, 38f));
        }

        private void EnsureStyles()
        {
            if (windowStyle != null)
                return;

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.normal.background = MakeTexture(Shell);
            windowStyle.onNormal.background = windowStyle.normal.background;
            windowStyle.border = new RectOffset(1, 1, 1, 1);
            windowStyle.padding = new RectOffset(0, 0, 0, 0);

            titleStyle = MakeLabelStyle(
                20,
                FontStyle.Bold,
                Ink,
                TextAnchor.MiddleLeft
            );

            noteStyle = MakeLabelStyle(
                13,
                FontStyle.Bold,
                Muted,
                TextAnchor.MiddleLeft
            );

            roleButtonStyle = MakeButtonStyle(
                Surface,
                new Color32(35, 52, 58, 255),
                Ink
            );

            selectedRoleButtonStyle = MakeButtonStyle(
                ActiveSurface,
                new Color32(34, 78, 56, 255),
                Mint
            );

            disabledRoleButtonStyle = MakeButtonStyle(
                new Color32(28, 35, 39, 255),
                new Color32(28, 35, 39, 255),
                Muted
            );

            releaseButtonStyle = MakeButtonStyle(
                Stroke,
                new Color32(62, 82, 89, 255),
                Ink
            );
        }

        private GUIStyle MakeLabelStyle(
            int fontSize,
            FontStyle fontStyle,
            Color color,
            TextAnchor alignment)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = alignment
            };

            style.normal.textColor = color;
            return style;
        }

        private GUIStyle MakeButtonStyle(
            Color normal,
            Color hover,
            Color text)
        {
            Texture2D normalTexture = MakeTexture(normal);
            Texture2D hoverTexture = MakeTexture(hover);

            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                padding = new RectOffset(5, 5, 3, 3),
                border = new RectOffset(1, 1, 1, 1)
            };

            style.normal.background = normalTexture;
            style.hover.background = hoverTexture;
            style.active.background = hoverTexture;
            style.normal.textColor = text;
            style.hover.textColor = text;
            style.active.textColor = text;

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

        private void OnDestroy()
        {
            foreach (Texture2D texture in generatedTextures)
            {
                if (texture != null)
                    Destroy(texture);
            }

            generatedTextures.Clear();
        }
    }
}
