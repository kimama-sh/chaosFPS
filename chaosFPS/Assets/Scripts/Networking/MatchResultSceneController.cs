using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class MatchResultSceneController : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float returnDelaySeconds = 10f;

        private float returnAt;
        private bool returnScheduled;

        private GUIStyle panelStyle;
        private GUIStyle titleStyle;
        private GUIStyle scoreStyle;
        private GUIStyle noteStyle;
        private Texture2D panelTexture;

        private void Start()
        {
            if (!NetworkServer.active)
                return;

            returnAt = Time.unscaledTime + returnDelaySeconds;
            returnScheduled = true;
        }

        private void Update()
        {
            if (!NetworkServer.active ||
                !returnScheduled ||
                Time.unscaledTime < returnAt)
                return;

            NetworkManager manager = NetworkManager.singleton;

            if (manager == null)
            {
                Debug.LogError(
                    "[MatchResult] NetworkManager.singleton을 찾지 못했습니다."
                );
                returnScheduled = false;
                return;
            }

            returnScheduled = false;

            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                NetworkPlayerRoleState player =
                    identity.GetComponent<NetworkPlayerRoleState>();

                if (player != null)
                    player.ServerResetForLobby();
            }

            manager.ServerChangeScene(MatchSceneNames.Lobby);
        }

        private void OnGUI()
        {
            if (!NetworkClient.active)
                return;

            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 900f, 0.72f, 1.15f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            const float width = 620f;
            const float height = 300f;

            Rect rect = new Rect(
                (Screen.width / scale - width) * 0.5f,
                (Screen.height / scale - height) * 0.5f,
                width,
                height
            );

            GUI.Box(rect, GUIContent.none, panelStyle);

            NetworkPlayerRoleState local = GetLocalPlayerState();

            string title = "MATCH RESULT";
            string score = "결과를 불러오는 중...";
            string note = "잠시 후 팀 선택 화면으로 돌아갑니다.";

            if (local != null && local.HasMatchResult)
            {
                bool won = local.Team == local.MatchWinner;

                title = won ? "VICTORY" : "DEFEAT";
                score =
                    $"TEAM A   {local.ResultTeamAWins}  -  " +
                    $"{local.ResultTeamBWins}   TEAM B";

                note = local.MatchWinner == ChaosTeam.TeamA
                    ? "TEAM A가 매치에서 승리했습니다."
                    : "TEAM B가 매치에서 승리했습니다.";
            }

            GUI.Label(
                new Rect(rect.x + 30f, rect.y + 45f, width - 60f, 55f),
                title,
                titleStyle
            );

            GUI.Label(
                new Rect(rect.x + 30f, rect.y + 125f, width - 60f, 55f),
                score,
                scoreStyle
            );

            GUI.Label(
                new Rect(rect.x + 30f, rect.y + 220f, width - 60f, 35f),
                note,
                noteStyle
            );

            GUI.matrix = previousMatrix;
        }

        private static NetworkPlayerRoleState GetLocalPlayerState()
        {
            NetworkIdentity localPlayer = NetworkClient.localPlayer;

            return localPlayer != null
                ? localPlayer.GetComponent<NetworkPlayerRoleState>()
                : null;
        }

        private void EnsureStyles()
        {
            if (panelStyle != null)
                return;

            panelTexture = MakeTexture(new Color32(18, 22, 28, 245));

            panelStyle = new GUIStyle(GUI.skin.box);
            panelStyle.normal.background = panelTexture;
            panelStyle.border = new RectOffset(1, 1, 1, 1);

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color32(135, 232, 172, 255) }
            };

            scoreStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 25,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color32(237, 243, 240, 255) }
            };

            noteStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                normal = { textColor = new Color32(155, 173, 177, 255) }
            };
        }

        private Texture2D MakeTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        private void OnDestroy()
        {
            if (panelTexture != null)
                Destroy(panelTexture);
        }
    }
}
