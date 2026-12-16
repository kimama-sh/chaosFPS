using Adrenak.UniVoice.Samples;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TeamVoiceTagSync : MonoBehaviour
{
    private const string TeamATag = "team_a";
    private const string TeamBTag = "team_b";

    [SerializeField] private bool logDiagnostics = true;

    private bool hasAppliedSettings;
    private ChaosTeam lastAppliedTeam = ChaosTeam.Unassigned;
    private int lastAppliedVoiceClientId = -1;
    private float nextDiagnosticAt;
    private string lastDiagnosticMessage;

    private static TeamVoiceTagSync instance;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        if (instance == this)
            Debug.Log($"[TeamVoice][DIAG] Persistent component enabled on {GetPath(transform)}", this);
    }

    private void Update()
    {
        if (!NetworkClient.active || !NetworkClient.isConnected)
        {
            hasAppliedSettings = false;
            lastAppliedTeam = ChaosTeam.Unassigned;
            lastAppliedVoiceClientId = -1;
            ReportDiagnostic("Waiting for Mirror client connection.");
            return;
        }

        NetworkIdentity localPlayer = NetworkClient.localPlayer;
        if (localPlayer == null)
        {
            ReportDiagnostic("Mirror connected, but NetworkClient.localPlayer is null.");
            return;
        }

        if (!localPlayer.TryGetComponent<NetworkPlayerRoleState>(
                out NetworkPlayerRoleState roleState))
        {
            ReportDiagnostic("Local player has no NetworkPlayerRoleState component.");
            return;
        }

        if (!UniVoiceMirrorSetupSample.HasSetUp)
        {
            ReportDiagnostic("UniVoiceMirrorSetupSample.HasSetUp is false.");
            return;
        }

        var session = UniVoiceMirrorSetupSample.ClientSession;
        if (session == null)
        {
            ReportDiagnostic("UniVoice ClientSession is null.");
            return;
        }

        if (session.Client == null)
        {
            ReportDiagnostic("UniVoice ClientSession.Client is null.");
            return;
        }

        var voiceClient = session.Client;
        int voiceClientId = voiceClient.ID;
        if (voiceClientId < 0)
        {
            ReportDiagnostic("UniVoice client has not joined Mirror voice server yet (ID < 0).");
            return;
        }

        ChaosTeam team = roleState.Team;
        if (hasAppliedSettings &&
            lastAppliedTeam == team &&
            lastAppliedVoiceClientId == voiceClientId)
        {
            return;
        }

        bool isTeamA = team == ChaosTeam.TeamA;
        bool isTeamB = team == ChaosTeam.TeamB;
        bool isAssignedTeam = isTeamA || isTeamB;

        voiceClient.UpdateVoiceSettings(settings =>
        {
            settings.SetMyTag(TeamATag, isTeamA);
            settings.SetMyTag(TeamBTag, isTeamB);

            settings.SetMutedTag(TeamATag, isTeamB || !isAssignedTeam);
            settings.SetMutedTag(TeamBTag, isTeamA || !isAssignedTeam);

            settings.SetDeafenedTag(TeamATag, isTeamB || !isAssignedTeam);
            settings.SetDeafenedTag(TeamBTag, isTeamA || !isAssignedTeam);

            settings.muteAll = !isAssignedTeam;
            settings.deafenAll = !isAssignedTeam;
        });

        hasAppliedSettings = true;
        lastAppliedTeam = team;
        lastAppliedVoiceClientId = voiceClientId;

        Debug.Log(
            $"[TeamVoice] Applied team={team}, voiceClientId={voiceClientId}, " +
            $"settings={voiceClient.YourVoiceSettings}",
            this
        );
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }


    private void ReportDiagnostic(string message)
    {
        if (!logDiagnostics)
            return;

        if (message == lastDiagnosticMessage &&
            Time.unscaledTime < nextDiagnosticAt)
            return;

        lastDiagnosticMessage = message;
        nextDiagnosticAt = Time.unscaledTime + 2f;
        Debug.LogWarning($"[TeamVoice][DIAG] {message}", this);
    }

    private static string GetPath(Transform current)
    {
        string path = current.name;
        while (current.parent != null)
        {
            current = current.parent;
            path = current.name + "/" + path;
        }

        return path;
    }
}
