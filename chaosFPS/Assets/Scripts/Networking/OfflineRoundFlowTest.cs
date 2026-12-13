using ChaosFPS.Networking;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[AddComponentMenu("ChaosFPS/Testing/Offline Round Flow Test")]
public sealed class OfflineRoundFlowTest : MonoBehaviour
{
    [SerializeField] private RoundTerrainLayout roundTerrain;

    private const int WinsToWinMatch = 2;
    private const float RoundDurationSeconds = 60f;
    private const float IntermissionSeconds = 10f;
    private const float MatchResultSeconds = 10f;

    private enum TestState
    {
        Ready,
        RoundActive,
        AwaitingWinner,
        Intermission,
        MatchResult
    }

    [Header("Display")]
    [SerializeField] private bool showOverlay = true;

    [SerializeField] private bool soloMapTest;

    private void Start()
    {
        if (!soloMapTest || !IsOffline)
            return;

        GameObject root = GameObject.Find("PlayerRoot");
        var rounds = ChaosFPS.Networking.MatchRoundController.Instance;
        if (root == null || !root.TryGetComponent(out LegMovement player) ||
            rounds == null || !rounds.TryStartSoloMap(player))
        {
            Debug.LogError("[Solo Map Test] Could not find a safe spawn or the scene references.", this);
        }
    }

    private TestState state = TestState.Ready;

    private int roundNumber;
    private int teamAWins;
    private int teamBWins;
    private int lastRoundWinner;
    private int matchWinner;

    private float phaseEndsAt;
    private bool hasCompletedMatch;
    private bool loadResultScenePending;

    public static bool HasOfflineMatchResult { get; private set; }
    public static int OfflineMatchWinner { get; private set; }
    public static int OfflineTeamAWins { get; private set; }
    public static int OfflineTeamBWins { get; private set; }

    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle timerStyle;
    private GUIStyle resultStyle;

    private bool IsOffline =>
        !NetworkServer.active &&
        !NetworkClient.active;

    private void Update()
    {
        // 온라인 호스트/클라이언트 실행 중에는 오프라인 테스트를 초기화하고
        // 테스트 라운드 진행을 중단한다.
        if (!IsOffline)
        {
            ResetTestState();
            return;
        }

        switch (state)
        {
            case TestState.RoundActive:
                if (Time.unscaledTime >= phaseEndsAt)
                    state = TestState.AwaitingWinner;
                break;

            case TestState.Intermission:
                if (Time.unscaledTime >= phaseEndsAt)
                {
                    roundNumber++;
                    BeginRound();
                }
                break;

            case TestState.MatchResult:
                if (loadResultScenePending)
                {
                    loadResultScenePending = false;
                    SceneManager.LoadScene(MatchSceneNames.Result);
                    return;
                }

                if (Time.unscaledTime >= phaseEndsAt)
                {
                    state = TestState.Ready;
                    hasCompletedMatch = true;
                }
                break;
        }
    }

    private void OnGUI()
    {
        if (!showOverlay || !IsOffline)
            return;

        EnsureStyles();

        float width = Mathf.Max(
            280f,
            Mathf.Min(560f, Screen.width - 24f)
        );

        const float height = 350f;

        Rect windowRect = new Rect(
            (Screen.width - width) * 0.5f,
            20f,
            width,
            height
        );

        GUI.Box(windowRect, GUIContent.none);

        GUILayout.BeginArea(
            new Rect(
                windowRect.x + 16f,
                windowRect.y + 12f,
                windowRect.width - 32f,
                windowRect.height - 24f
            )
        );

        GUILayout.Label("오프라인 라운드 테스트", titleStyle);
        GUILayout.Space(8f);

        GUILayout.Label(
            $"라운드 {Mathf.Max(roundNumber, 0)}    " +
            $"점수  Team A {teamAWins} : {teamBWins} Team B",
            bodyStyle
        );

        GUILayout.Space(12f);

        switch (state)
        {
            case TestState.Ready:
                DrawReadyState();
                break;

            case TestState.RoundActive:
                DrawRoundActiveState();
                break;

            case TestState.AwaitingWinner:
                DrawAwaitingWinnerState();
                break;

            case TestState.Intermission:
                DrawIntermissionState();
                break;

            case TestState.MatchResult:
                DrawMatchResultState();
                break;
        }

        GUILayout.EndArea();
    }

    private void DrawReadyState()
    {
        if (hasCompletedMatch && matchWinner != 0)
        {
            GUILayout.Label(
                $"이전 테스트 결과: Team {TeamName(matchWinner)} 승리 " +
                $"({teamAWins} : {teamBWins})",
                resultStyle
            );
        }
        else
        {
            GUILayout.Label(
                "시작을 누르면 60초 라운드 테스트가 시작됩니다.",
                bodyStyle
            );
        }

        GUILayout.Space(12f);

        if (GUILayout.Button("테스트 시작", GUILayout.Height(44f)))
            StartTest();
    }

    private void DrawRoundActiveState()
    {
        int secondsLeft = Mathf.Max(
            0,
            Mathf.CeilToInt(phaseEndsAt - Time.unscaledTime)
        );

        GUILayout.Label("라운드 진행 중", bodyStyle);
        GUILayout.Label(FormatTime(secondsLeft), timerStyle);
        GUILayout.Label(
            "시간이 끝나면 승리 팀 선택 버튼이 나타납니다.",
            bodyStyle
        );
    }

    private void DrawAwaitingWinnerState()
    {
        GUILayout.Label(
            "60초 종료 — 이번 라운드의 승리 팀을 선택하세요.",
            bodyStyle
        );

        GUILayout.Space(12f);

        GUILayout.BeginHorizontal();

        if (GUILayout.Button("Team A 승리", GUILayout.Height(48f)))
            SelectRoundWinner(1);

        if (GUILayout.Button("Team B 승리", GUILayout.Height(48f)))
            SelectRoundWinner(2);

        GUILayout.EndHorizontal();
    }

    private void DrawIntermissionState()
    {
        int secondsLeft = Mathf.Max(
            0,
            Mathf.CeilToInt(phaseEndsAt - Time.unscaledTime)
        );

        GUILayout.Label(
            $"이번 라운드 승리: Team {TeamName(lastRoundWinner)}",
            resultStyle
        );

        GUILayout.Label(
            $"다음 라운드까지 {secondsLeft}초",
            timerStyle
        );
    }

    private void DrawMatchResultState()
    {
        int secondsLeft = Mathf.Max(
            0,
            Mathf.CeilToInt(phaseEndsAt - Time.unscaledTime)
        );

        GUILayout.Label(
            $"매치 승리: Team {TeamName(matchWinner)}",
            resultStyle
        );

        GUILayout.Label(
            $"최종 점수  Team A {teamAWins} : {teamBWins} Team B",
            bodyStyle
        );

        GUILayout.Label(
            $"결과 화면으로 이동하기까지 {secondsLeft}초",
            bodyStyle
        );
    }

    private void StartTest()
    {
        if (!IsOffline)
            return;

        ClearOfflineMatchResult();

        teamAWins = 0;
        teamBWins = 0;
        roundNumber = 1;
        lastRoundWinner = 0;
        matchWinner = 0;
        hasCompletedMatch = false;
        loadResultScenePending = false;

        BeginRound();
    }

    private void BeginRound()
    {
        roundTerrain?.RandomizeForOfflineRound();

        state = TestState.RoundActive;
        phaseEndsAt = Time.unscaledTime + RoundDurationSeconds;

        Debug.Log(
            $"[OfflineRoundFlowTest] Round {roundNumber} started."
        );
    }

    private void SelectRoundWinner(int winningTeam)
    {
        if (!IsOffline || state != TestState.AwaitingWinner)
            return;

        if (winningTeam != 1 && winningTeam != 2)
            return;

        lastRoundWinner = winningTeam;

        if (winningTeam == 1)
            teamAWins++;
        else
            teamBWins++;

        Debug.Log(
            $"[OfflineRoundFlowTest] Round {roundNumber} winner: " +
            $"Team {TeamName(winningTeam)} " +
            $"(Team A {teamAWins} : {teamBWins} Team B)"
        );

        if (teamAWins >= WinsToWinMatch ||
            teamBWins >= WinsToWinMatch)
        {
            matchWinner = winningTeam;
            state = TestState.MatchResult;
            phaseEndsAt = Time.unscaledTime + MatchResultSeconds;

            HasOfflineMatchResult = true;
            OfflineMatchWinner = matchWinner;
            OfflineTeamAWins = teamAWins;
            OfflineTeamBWins = teamBWins;

            loadResultScenePending = true;

            Debug.Log(
                $"[OfflineRoundFlowTest] Match winner: " +
                $"Team {TeamName(matchWinner)}. " +
                "Loading MatchResultScene."
            );
        }
        else
        {
            state = TestState.Intermission;
            phaseEndsAt = Time.unscaledTime + IntermissionSeconds;
        }
    }

    private void ResetTestState()
    {
        state = TestState.Ready;
        roundNumber = 0;
        teamAWins = 0;
        teamBWins = 0;
        lastRoundWinner = 0;
        matchWinner = 0;
        phaseEndsAt = 0f;
        hasCompletedMatch = false;
        loadResultScenePending = false;

        ClearOfflineMatchResult();
    }

    private static void ClearOfflineMatchResult()
    {
        HasOfflineMatchResult = false;
        OfflineMatchWinner = 0;
        OfflineTeamAWins = 0;
        OfflineTeamBWins = 0;
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
            return;

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        bodyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };

        timerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 38,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        resultStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
    }

    private static string TeamName(int team)
    {
        if (team == 1)
            return "A";

        if (team == 2)
            return "B";

        return "-";
    }

    private static string FormatTime(int totalSeconds)
    {
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        return $"{minutes:00}:{seconds:00}";
    }
}