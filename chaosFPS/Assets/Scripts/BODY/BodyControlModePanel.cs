using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChaosFPS.Body;
using ChaosFPS.Networking;

// Created automatically once per game process. No scene attachment is needed.
public sealed class BodyControlModePanel : MonoBehaviour
{
    public enum ControlMode { HandVoice, KeyboardMouse }
    public enum Equipment { Gun, Grenade, MudBall, TearGas, Scope }
    public static ControlMode Mode { get; private set; } = ControlMode.HandVoice;
    public static Equipment Selected { get; private set; } = Equipment.Gun;
    public static bool UsesHand => Mode == ControlMode.HandVoice;
    private static BodyHandInput.HandGesture lastGesture;
    private static BodyControlModePanel instance;
    private static string notice = "";
    private static float noticeUntil;
    private GUIStyle titleStyle, textStyle, buttonStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        instance = null;
        Mode = ControlMode.HandVoice;
        Selected = Equipment.Gun;
        lastGesture = BodyHandInput.HandGesture.None;
        notice = "";
        noticeUntil = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreatePanel()
    {
        if (instance != null) return;
        var holder = new GameObject("Body Control Mode");
        instance = holder.AddComponent<BodyControlModePanel>();
        DontDestroyOnLoad(holder);
    }

    private static bool MatchStarted => NetworkClient.localPlayer != null &&
        NetworkClient.localPlayer.TryGetComponent<NetworkPlayerRoleState>(out var player) &&
        player.IsMatchStarted;

    public static void ReadItemKeys()
    {
        if (Input.GetKeyDown(KeyCode.U)) Toggle(Equipment.Grenade);
        else if (Input.GetKeyDown(KeyCode.I)) Toggle(Equipment.MudBall);
        else if (Input.GetKeyDown(KeyCode.O)) Toggle(Equipment.TearGas);
        else if (Input.GetKeyDown(KeyCode.P)) Toggle(Equipment.Scope);
    }

    private static void Toggle(Equipment item)
    {
        Selected = Selected == item ? Equipment.Gun : item;
        if (NetworkClient.localPlayer != null &&
            NetworkClient.localPlayer.TryGetComponent<BodyFireRequest>(out var weapon))
            weapon.RequestHeldEquipment(Selected);
    }

    public static void ReadHandSelection(BodyHandInput.HandGesture gesture)
    {
        if (gesture == BodyHandInput.HandGesture.None || gesture == lastGesture) return;
        lastGesture = gesture;
        // Gun is also the shared aiming pose: it must not cancel an item.
        switch (gesture)
        {
            case BodyHandInput.HandGesture.Grenade: Toggle(Equipment.Grenade); break;
            case BodyHandInput.HandGesture.MudBall: Toggle(Equipment.MudBall); break;
            case BodyHandInput.HandGesture.TearGas: Toggle(Equipment.TearGas); break;
            case BodyHandInput.HandGesture.Scope: Toggle(Equipment.Scope); break;
        }
    }

    public static void RequestUse(BodyFireRequest weapon, BodyAim aim)
    {
        if (weapon == null || aim == null) return;
        if (Selected == Equipment.Gun)
        {
            weapon.RequestFire(aim.GetAimRay().direction);
            return;
        }
        if (Selected == Equipment.Grenade)
        {
            weapon.RequestGrenade(aim.GetAimRay().direction);
            return;
        }
        if (Selected == Equipment.MudBall)
        {
            weapon.RequestMudBall(aim.GetAimRay().direction);
            return;
        }
        if (Selected == Equipment.TearGas)
        {
            weapon.RequestGrenade(aim.GetAimRay().direction, tearGas: true);
            return;
        }
        if (Selected == Equipment.Scope)
        {
            weapon.RequestScope();
            return;
        }
        notice = Selected + ": item effect not connected yet";
        noticeUntil = Time.unscaledTime + 2.5f;
        Debug.Log("[BodyInput] " + notice);
    }

    public static void GrenadeResult(bool accepted, string message)
    {
        notice = message;
        noticeUntil = Time.unscaledTime + 2.5f;
    }

    public static void MudResult(string message)
    {
        notice = message;
        noticeUntil = Time.unscaledTime + 2.5f;
    }

    private static string MudCount()
    {
        var identity = NetworkClient.localPlayer;
        if (identity == null || !identity.TryGetComponent<NetworkPlayerRoleState>(out var player)) return "--";
        var character = TeamCharacterNetworkController.FindClientTeam(player.Team);
        return character != null && character.TryGetComponent<TeamMudState>(out var stock)
            ? stock.Remaining + "/" + TeamMudState.Capacity : "--";
    }

    private static string GrenadeCount()
    {
        var identity = NetworkClient.localPlayer;
        if (identity == null || !identity.TryGetComponent<NetworkPlayerRoleState>(out var player)) return "--";
        var character = TeamCharacterNetworkController.FindClientTeam(player.Team);
        return character != null && character.TryGetComponent<TeamGrenadeState>(out var stock)
            ? stock.Remaining + "/" + TeamGrenadeState.Capacity : "not configured";
    }

    public static void SelectMode(ControlMode mode)
    {
        if (instance != null)
            instance.Choose(mode);
    }

    private void Choose(ControlMode mode)
    {
        if (MatchStarted) return;
        Mode = mode;
        Selected = Equipment.Gun;
        lastGesture = BodyHandInput.HandGesture.None;
        notice = "";
        // Close local webcam/UDP input immediately when switching before a match.
        foreach (var hand in FindObjectsOfType<BodyHandInput>())
            hand.StopTracking();
        Debug.Log("[BodyInput] Control mode: " + Mode);
    }

    private void OnGUI()
    {
        bool matchStarted = MatchStarted;
        if (SceneManager.GetActiveScene().name == MatchSceneNames.Lobby)
            return;

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, wordWrap = true };
        }
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldBackground = GUI.backgroundColor;
        float scale = Mathf.Min(1f, Screen.width / 1100f, Screen.height / 650f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float x = Screen.width / scale - 550f;
        try
        {
            if (!matchStarted)
            {
                GUI.Box(new Rect(x, 20, 530, 210), GUIContent.none);
                GUI.Label(new Rect(x + 16, 30, 500, 35), "BODY / CONTROL MODE", titleStyle);
                GUI.backgroundColor = UsesHand ? new Color(0.35f, 0.85f, 0.65f) : oldBackground;
                if (GUI.Button(new Rect(x + 16, 76, 240, 62), "HAND + VOICE", buttonStyle))
                    Choose(ControlMode.HandVoice);
                GUI.backgroundColor = !UsesHand ? new Color(0.35f, 0.85f, 0.65f) : oldBackground;
                if (GUI.Button(new Rect(x + 274, 76, 240, 62), "KEYBOARD + MOUSE", buttonStyle))
                    Choose(ControlMode.KeyboardMouse);
                GUI.backgroundColor = oldBackground;
                GUI.Label(new Rect(x + 16, 150, 500, 65),
                    "Local setting / locked when the match starts.\nGrenades + mud enabled / other items: selection preview.", textStyle);
            }
            else if (NetworkClient.localPlayer.TryGetComponent<NetworkPlayerRoleState>(out var player) &&
                player.Role == PlayerRole.Body)
            {
                GUI.Box(new Rect(x, 20, 530, 145), GUIContent.none);
                GUI.Label(new Rect(x + 15, 28, 500, 35), UsesHand ? "HAND + VOICE" : "KEYBOARD + MOUSE", titleStyle);
                GUI.Label(new Rect(x + 15, 67, 500, 30), "ITEM: " + Selected, textStyle);
                GUI.Label(new Rect(x + 15, 100, 500, 55),
                    Time.unscaledTime < noticeUntil ? notice :
                    UsesHand
                        ? (Selected == Equipment.Gun ? "Gesture select / voice use / fist reload" : "Gesture select / voice use")
                        : (Selected == Equipment.Gun ? "U I O P: items (toggle) / R: reload" : "U I O P: items / same key: gun"), textStyle);
            }
        }
        finally
        {
            GUI.matrix = oldMatrix;
            GUI.backgroundColor = oldBackground;
        }
    }
}
