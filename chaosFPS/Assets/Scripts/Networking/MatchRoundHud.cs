using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    public sealed class MatchRoundHud : MonoBehaviour
    {
        private GUIStyle boxStyle;
        private GUIStyle labelStyle;

        private void Awake()
        {
            boxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
        }

        private void OnGUI()
        {
            if (!Mirror.NetworkClient.active && !Mirror.NetworkServer.active)
                return;

            MatchRoundController controller = MatchRoundController.Instance;
            if (controller == null || controller.State == MatchRoundFlowState.WaitingForMatch)
                return;

            string score = $"TEAM A  {controller.TeamAWins}  -  {controller.TeamBWins}  TEAM B";
            string message;
            switch (controller.State)
            {
                case MatchRoundFlowState.RoundActive:
                    message = $"ROUND {controller.RoundNumber}\n{score}";
                    break;
                case MatchRoundFlowState.Intermission:
                    message = $"{controller.LastRoundWinner} wins the round\n{score}\nNext round starts in 10 seconds";
                    break;
                case MatchRoundFlowState.MatchResult:
                    message = $"{controller.MatchWinner} WINS THE MATCH!\n{score}\nReturning to lobby in 10 seconds";
                    break;
                default:
                    return;
            }

            float width = Mathf.Max(0f, Mathf.Min(520f, Screen.width - 32f));
            float height = controller.State == MatchRoundFlowState.RoundActive ? 72f : 118f;
            Rect box = new Rect((Screen.width - width) * 0.5f, 20f, width, height);
            GUI.Box(box, GUIContent.none, boxStyle);
            GUI.Label(box, message, labelStyle);
        }
    }
}
