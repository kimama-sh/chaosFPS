using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class MatchResultSceneController : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float returnDelaySeconds = 10f;

        private static readonly Color TeamAColor = new Color32(73, 211, 224, 255);
        private static readonly Color TeamBColor = new Color32(244, 155, 88, 255);
        private readonly HashSet<NetworkConnectionToClient> readyPlayers =
            new HashSet<NetworkConnectionToClient>();

        private float returnAt;
        private bool returnScheduled;
        private bool localReady;
        private GUIStyle labelStyle;
        private Texture2D panel;
        private Texture2D button;
        private Texture2D background;

        private void Start()
        {
            if (NetworkServer.active)
            {
                returnAt = Time.unscaledTime + returnDelaySeconds;
                returnScheduled = true;
            }

            if (NetworkClient.active)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                panel = Resources.Load<Texture2D>("Lobby/ResultPanel");
                button = Resources.Load<Texture2D>("Lobby/ResultButton");
                background = Resources.Load<Texture2D>("Lobby/LobbyBackground");
            }
        }

        internal void ServerMarkReady(NetworkConnectionToClient connection)
        {
            if (NetworkServer.active && returnScheduled && connection != null)
                readyPlayers.Add(connection);
        }

        private void Update()
        {
            if (!returnScheduled || !NetworkServer.active)
                return;

            if (Time.unscaledTime >= returnAt || AllPlayersReady())
                ReturnOnlinePlayersToLobby();
        }

        private bool AllPlayersReady()
        {
            bool hasPlayers = false;
            foreach (NetworkConnectionToClient connection in NetworkServer.connections.Values)
            {
                if (connection.identity == null)
                    continue;

                hasPlayers = true;
                if (!readyPlayers.Contains(connection))
                    return false;
            }

            return hasPlayers;
        }

        private void ReturnOnlinePlayersToLobby()
        {
            returnScheduled = false;
            NetworkManager manager = NetworkManager.singleton;
            if (manager == null)
            {
                Debug.LogError("[MatchResult] NetworkManager is missing.", this);
                return;
            }

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity != null && identity.TryGetComponent(out NetworkPlayerRoleState player))
                    player.ServerResetForLobby();
            }

            manager.ServerChangeScene(MatchSceneNames.Lobby);
        }

        private void OnGUI()
        {
            if (!NetworkClient.active)
                return;

            GameUiFont.ApplyToGui();
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }

            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            if (background != null)
                GUI.DrawTexture(screen, background, ScaleMode.ScaleAndCrop);
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.47f);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = previousColor;

            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            if (scale <= 0f)
                return;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.BeginGroup(new Rect((Screen.width / scale - 960f) * 0.5f,
                (Screen.height / scale - 510f) * 0.5f, 960f, 510f));

            DrawResult();

            GUI.EndGroup();
            GUI.matrix = previousMatrix;
        }

        private void DrawResult()
        {
            var frame = new Rect(0f, 0f, 960f, 510f);
            if (panel != null)
                GUI.DrawTexture(frame, panel);
            else
                GUI.Box(frame, GUIContent.none);

            NetworkIdentity localIdentity = NetworkClient.localPlayer;
            if (localIdentity == null ||
                !localIdentity.TryGetComponent(out NetworkPlayerRoleState local) || !local.HasMatchResult)
            {
                DrawLabel(new Rect(0f, 50f, 960f, 110f), "결과 불러오는 중", 55, Color.white);
                return;
            }

            bool hasTeam = local.Team == ChaosTeam.TeamA || local.Team == ChaosTeam.TeamB;
            string title = hasTeam ? (local.Team == local.MatchWinner ? "최종 승리" : "최종 패배") : "매치 결과";
            Color titleColor = local.Team == ChaosTeam.TeamA ? TeamAColor :
                local.Team == ChaosTeam.TeamB ? TeamBColor : Color.white;
            DrawLabel(new Rect(0f, 38f, 960f, 122f), title, 82, titleColor);
            DrawLabel(new Rect(86f, 184f, 255f, 132f), "TEAM A", 69, TeamAColor);
            DrawLabel(new Rect(345f, 184f, 111f, 132f), local.ResultTeamAWins.ToString(), 124, TeamAColor);
            DrawLabel(new Rect(453f, 184f, 54f, 132f), ":", 105, Color.white);
            DrawLabel(new Rect(504f, 184f, 111f, 132f), local.ResultTeamBWins.ToString(), 124, TeamBColor);
            DrawLabel(new Rect(619f, 184f, 255f, 132f), "TEAM B", 69, TeamBColor);

            var back = new Rect(310f, 376f, 340f, 72f);
            if (button != null)
                GUI.DrawTexture(back, button);

            if (!localReady && GUI.Button(back, GUIContent.none, button != null ? GUIStyle.none : GUI.skin.button))
            {
                localReady = true;
                local.CmdReadyToReturnToLobby();
            }

            DrawLabel(back, localReady ? "다른 참가자 대기 중" : "로비로 돌아가기", 33, Color.white);
        }

        private void DrawLabel(Rect rect, string text, int size, Color color)
        {
            labelStyle.fontSize = size;
            labelStyle.normal.textColor = color;
            GUI.Label(rect, text, labelStyle);
        }
    }
}
