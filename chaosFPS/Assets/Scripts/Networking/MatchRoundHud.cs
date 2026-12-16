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

        private void Awake()
        {
            panel = Resources.Load<Texture2D>("Lobby/ResultPanel");
        }

        private void OnGUI()
        {
            MatchRoundController round = MatchRoundController.Instance;
            if (!NetworkClient.active || round == null || round.State != MatchRoundFlowState.Intermission)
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
            GUI.BeginGroup(new Rect((Screen.width / scale - 480f) * 0.5f,
                (Screen.height / scale - 245f) * 0.5f, 480f, 245f));

            string outcome = player.Team == ChaosTeam.Unassigned ? "라운드 종료" :
                player.Team == round.LastRoundWinner ? "라운드 승리" : "라운드 패배";
            Color accent = player.Team == ChaosTeam.TeamA ? TeamAColor :
                player.Team == ChaosTeam.TeamB ? TeamBColor : Color.white;
            int remaining = round.IntermissionSecondsRemaining;
            DrawCard(outcome, accent, round.TeamAWins, round.TeamBWins, round.RoundNumber + 1, remaining);

            GUI.EndGroup();
            GUI.matrix = previousMatrix;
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
