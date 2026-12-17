using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class MatchRoundHud : MonoBehaviour
    {
        private static readonly Color TeamAColor = new Color32(73, 211, 224, 255);
        private static readonly Color TeamBColor = new Color32(244, 155, 88, 255);
        private GUIStyle label;
        private Texture2D panel;
        private bool exitMenuOpen;

        public static bool ExitMenuOpen { get; private set; }

        public static bool BlocksAim(Vector2 pointer)
        {
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            return ExitMenuOpen || (NetworkClient.active && MatchRoundController.Instance != null &&
                new Rect(20f * scale, 20f * scale, 165f * scale, 44f * scale).Contains(pointer));
        }

        private void Awake()
        {
            panel = Resources.Load<Texture2D>("Lobby/ResultPanel");
        }

        private void OnGUI()
        {
            MatchRoundController round = MatchRoundController.Instance;
            if (!NetworkClient.active || round == null)
                return;

            NetworkIdentity identity = NetworkClient.localPlayer;
            if (identity == null || !identity.TryGetComponent(out NetworkPlayerRoleState player))
                return;

            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            if (scale <= 0f)
                return;

            GameUiFont.ApplyToGui();
            if (label == null)
                label = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            if (round.State == MatchRoundFlowState.Intermission && !exitMenuOpen)
            {
                GUI.BeginGroup(new Rect((width - 480f) * 0.5f,
                    (height - 245f) * 0.5f, 480f, 245f));

                string outcome = player.Team == ChaosTeam.Unassigned ? "라운드 종료" :
                    player.Team == round.LastRoundWinner ? "라운드 승리" : "라운드 패배";
                Color accent = player.Team == ChaosTeam.TeamA ? TeamAColor :
                    player.Team == ChaosTeam.TeamB ? TeamBColor : Color.white;
                DrawCard(outcome, accent, round.TeamAWins, round.TeamBWins,
                    round.RoundNumber + 1, round.IntermissionSecondsRemaining);
                GUI.EndGroup();
            }

            DrawExitMenu(width, height);
            GUI.matrix = previousMatrix;
        }

        private void Update()
        {
            if (NetworkClient.active && Input.GetKeyDown(KeyCode.Escape))
                SetExitMenu(!exitMenuOpen);
        }

        private void OnDisable()
        {
            SetExitMenu(false);
        }

        private void SetExitMenu(bool open)
        {
            exitMenuOpen = open;
            ExitMenuOpen = open;
        }

        private void DrawExitMenu(float width, float height)
        {
            if (!exitMenuOpen)
            {
                if (GUI.Button(new Rect(20f, height - 64f, 165f, 44f), "나가기  [Esc]"))
                    SetExitMenu(true);
                return;
            }

            NetworkManager manager = NetworkManager.singleton;
            if (manager == null)
                return;

            bool isHost = manager.mode == NetworkManagerMode.Host;
            GUI.BeginGroup(new Rect((width - 480f) * 0.5f,
                (height - 245f) * 0.5f, 480f, 245f));
            var frame = new Rect(0f, 0f, 480f, 245f);
            if (panel != null)
                GUI.DrawTexture(frame, panel);
            else
                GUI.Box(frame, GUIContent.none);

            DrawLabel(new Rect(0f, 18f, 480f, 42f), "경기에서 나가기", 30, Color.white);
            DrawLabel(new Rect(0f, 65f, 480f, 42f),
                isHost ? "호스트가 나가면 모든 참가자의 연결이 종료됩니다." : "연결을 끊고 로비로 돌아갑니다.",
                18, Color.white);

            bool leave = GUI.Button(new Rect(28f, 125f, 202f, 44f), "로비로 나가기");
            bool quit = GUI.Button(new Rect(250f, 125f, 202f, 44f), "게임 종료");
            if (GUI.Button(new Rect(138f, 183f, 204f, 40f), "계속하기"))
                SetExitMenu(false);
            GUI.EndGroup();

            if (leave)
            {
                if (isHost)
                    manager.StopHost();
                else
                    manager.StopClient();
            }
            else if (quit)
            {
                QuitGame();
            }
        }

        internal static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void DrawCard(string outcome, Color accent, int a, int b, int nextRound, int remaining)
        {
            var frame = new Rect(0f, 0f, 480f, 245f);
            if (panel != null)
                GUI.DrawTexture(frame, panel);
            else
                GUI.Box(frame, GUIContent.none);

            DrawLabel(new Rect(0f, 22f, 480f, 51f), outcome, 43, accent);
            DrawLabel(new Rect(38f, 76f, 167f, 43f), $"TEAM A   {a}", 33, TeamAColor);
            DrawLabel(new Rect(205f, 76f, 70f, 43f), ":", 32, Color.white);
            DrawLabel(new Rect(275f, 76f, 167f, 43f), $"{b}   TEAM B", 33, TeamBColor);

            if (remaining > 3)
                DrawLabel(new Rect(0f, 151f, 480f, 53f), $"다음 라운드까지 {remaining}초", 27, Color.white);
            else
            {
                DrawLabel(new Rect(0f, 127f, 480f, 30f), $"ROUND {nextRound}", 24, Color.white);
                DrawLabel(new Rect(0f, 157f, 480f, 68f), remaining > 0 ? remaining.ToString() : "시작", 56, accent);
            }
        }

        private void DrawLabel(Rect rect, string text, int size, Color color)
        {
            label.fontSize = size;
            label.normal.textColor = color;
            GUI.Label(rect, text, label);
        }
    }
}
