using ChaosFPS.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class OnlineRoundHudStyle : MonoBehaviour
{
    private static readonly Color32 Shell = new Color32(18, 25, 30, 245);
    private static readonly Color32 Surface = new Color32(30, 40, 47, 245);
    private static readonly Color32 Stroke = new Color32(53, 69, 77, 255);
    private static readonly Color32 Ink = new Color32(237, 243, 240, 255);
    private static readonly Color32 Muted = new Color32(161, 179, 181, 255);
    private static readonly Color32 Mint = new Color32(135, 232, 172, 255);
    private static readonly Color32 Dim = new Color32(7, 11, 14, 205);

    [Header("Layout")]
    [SerializeField, Min(0)] private float topOffset = 24f;
    [SerializeField] private int sortingOrder = 105;

    private Canvas canvas;
    private GameObject scorePanel;
    private GameObject intermissionPanel;
    private GameObject resultOverlay;

    private Text teamALabel;
    private Text teamAScore;
    private Text roundLabel;
    private Text phaseLabel;
    private Text teamBLabel;
    private Text teamBScore;
    private Text intermissionTitle;
    private Text intermissionSubtitle;
    private Text resultTitle;
    private Text resultSubtitle;
    private Text resultScore;
    private Font font;

    private void Awake()
    {
        font = GameUiFont.Default;
        BuildUi();
    }

    private void Update()
    {
        bool networkSession = NetworkServer.active || NetworkClient.active;
        MatchRoundController controller = MatchRoundController.Instance;

        if (canvas == null)
            return;

        if (!networkSession || controller == null)
        {
            canvas.enabled = false;
            return;
        }

        canvas.enabled = true;
        UpdateUi(controller);
    }

    private void BuildUi()
    {
        GameObject canvasObject = new GameObject(
            "Online Round HUD Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

        scorePanel = CreatePanel(
            canvasRect, "Round Score Panel", Shell,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -topOffset),
            new Vector2(620f, 96f));

        RectTransform scoreRect = scorePanel.GetComponent<RectTransform>();
        CreatePanel(
            scoreRect, "Top Accent", Mint,
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero,
            new Vector2(0f, 3f));
        CreatePanel(
            scoreRect, "Team A Accent", Stroke,
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), Vector2.zero,
            new Vector2(4f, 0f));
        CreatePanel(
            scoreRect, "Team B Accent", Stroke,
            new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(1f, 0.5f), Vector2.zero,
            new Vector2(4f, 0f));

        teamALabel = CreateText(
            scoreRect, "Team A Label", "TEAM A", 22f, 12f,
            150f, 20f, 13, Muted, FontStyle.Bold, TextAnchor.MiddleCenter);
        teamAScore = CreateText(
            scoreRect, "Team A Score", "0", 22f, 32f,
            150f, 52f, 36, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
        roundLabel = CreateText(
            scoreRect, "Round Label", "ROUND 1", 190f, 15f,
            240f, 34f, 23, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
        phaseLabel = CreateText(
            scoreRect, "Round Phase", "ROUND LIVE", 190f, 53f,
            240f, 22f, 12, Mint, FontStyle.Bold, TextAnchor.MiddleCenter);
        teamBLabel = CreateText(
            scoreRect, "Team B Label", "TEAM B", 448f, 12f,
            150f, 20f, 13, Muted, FontStyle.Bold, TextAnchor.MiddleCenter);
        teamBScore = CreateText(
            scoreRect, "Team B Score", "0", 448f, 32f,
            150f, 52f, 36, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);

        intermissionPanel = CreatePanel(
            canvasRect, "Round Result Banner", Surface,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -topOffset - 108f),
            new Vector2(500f, 76f));
        CreatePanel(
            intermissionPanel.GetComponent<RectTransform>(),
            "Result Accent", Mint,
            new Vector2(0f, 0f), new Vector2(0f, 1f),
            new Vector2(0f, 0.5f), Vector2.zero,
            new Vector2(4f, 0f));
        intermissionTitle = CreateText(
            intermissionPanel.GetComponent<RectTransform>(),
            "Intermission Title", "TEAM A WINS ROUND 1",
            20f, 9f, 460f, 28f, 19, Ink,
            FontStyle.Bold, TextAnchor.MiddleCenter);
        intermissionSubtitle = CreateText(
            intermissionPanel.GetComponent<RectTransform>(),
            "Intermission Subtitle", "NEXT ROUND STARTING",
            20f, 41f, 460f, 22f, 12, Mint,
            FontStyle.Bold, TextAnchor.MiddleCenter);

        resultOverlay = CreatePanel(
            canvasRect, "Match Result Overlay", Dim,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero);

        GameObject resultCard = CreatePanel(
            resultOverlay.GetComponent<RectTransform>(),
            "Match Result Card", Shell,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(620f, 280f));
        RectTransform resultRect = resultCard.GetComponent<RectTransform>();
        CreatePanel(
            resultRect, "Result Card Accent", Mint,
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0.5f, 1f), Vector2.zero,
            new Vector2(0f, 5f));
        resultTitle = CreateText(
            resultRect, "Match Result Title", "TEAM A WINS THE MATCH",
            30f, 54f, 560f, 54f, 28, Ink,
            FontStyle.Bold, TextAnchor.MiddleCenter);
        resultSubtitle = CreateText(
            resultRect, "Match Result Subtitle", "RETURNING TO LOBBY",
            30f, 116f, 560f, 30f, 14, Mint,
            FontStyle.Bold, TextAnchor.MiddleCenter);
        CreatePanel(
            resultRect, "Result Divider", Stroke,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -164f),
            new Vector2(460f, 1f));
        resultScore = CreateText(
            resultRect, "Final Score", "TEAM A  2  —  0  TEAM B",
            30f, 184f, 560f, 40f, 19, Ink,
            FontStyle.Bold, TextAnchor.MiddleCenter);

        intermissionPanel.SetActive(false);
        resultOverlay.SetActive(false);
        scorePanel.SetActive(false);
    }

    private void UpdateUi(MatchRoundController controller)
    {
        MatchRoundFlowState state = controller.State;
        bool inRoundFlow = state != MatchRoundFlowState.WaitingForMatch;

        var local = NetworkClient.localPlayer;
        bool roleHasScore = local != null &&
            local.TryGetComponent<NetworkPlayerRoleState>(out var player) &&
            player.IsMatchStarted && player.Role != PlayerRole.Unassigned;
        scorePanel.SetActive(inRoundFlow && !roleHasScore);
        intermissionPanel.SetActive(state == MatchRoundFlowState.Intermission);
        resultOverlay.SetActive(state == MatchRoundFlowState.MatchResult);

        if (!inRoundFlow)
            return;

        teamAScore.text = controller.TeamAWins.ToString();
        teamBScore.text = controller.TeamBWins.ToString();
        roundLabel.text = $"ROUND {Mathf.Max(1, controller.RoundNumber)}";

        switch (state)
        {
            case MatchRoundFlowState.RoundActive:
                phaseLabel.text = "ROUND LIVE";
                break;
            case MatchRoundFlowState.Intermission:
                phaseLabel.text = "ROUND COMPLETE";
                intermissionTitle.text =
                    $"{TeamName(controller.LastRoundWinner)} WINS ROUND {controller.RoundNumber}";
                intermissionSubtitle.text = "NEXT ROUND STARTING";
                break;
            case MatchRoundFlowState.MatchResult:
                phaseLabel.text = "MATCH COMPLETE";
                resultTitle.text = $"{TeamName(controller.MatchWinner)} WINS THE MATCH";
                resultSubtitle.text = "RETURNING TO LOBBY";
                resultScore.text =
                    $"TEAM A  {controller.TeamAWins}  —  {controller.TeamBWins}  TEAM B";
                break;
        }
    }

    private static string TeamName(ChaosTeam team)
    {
        if (team == ChaosTeam.TeamA)
            return "TEAM A";
        if (team == ChaosTeam.TeamB)
            return "TEAM B";
        return "NO WINNER";
    }

    private GameObject CreatePanel(
        RectTransform parent,
        string objectName,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 sizeDelta)
    {
        GameObject panel = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        Image image = panel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return panel;
    }

    private Text CreateText(
        RectTransform parent,
        string objectName,
        string value,
        float x,
        float y,
        float width,
        float height,
        int fontSize,
        Color color,
        FontStyle style,
        TextAnchor alignment)
    {
        GameObject textObject = new GameObject(
            objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);

        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = style;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}
