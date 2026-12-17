using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using ChaosFPS.Body;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class BodyVoiceInput : MonoBehaviour
{
    [SerializeField] private bool autoStartRecognizer = true;
    [SerializeField, Range(1024, 65535)] private int listenPort = 17841;
    [SerializeField] private bool requireApplicationFocus = false;
    [SerializeField] private bool showVoiceStatus = true;
    [SerializeField] private int microphoneDeviceIndex = -1;
    [SerializeField, Min(0.0001f)] private float speechThreshold = 0.012f;
    [SerializeField, Min(10f)] private float startupTimeoutSeconds = 90f;

    private UdpClient receiver;
    private Process recognizer;
    private string token;
    private bool failed;
    private float startedAt;
    private float statusUntil;
    private GUIStyle statusStyle;
    private readonly HashSet<string> seen = new HashSet<string>();
    private readonly Queue<string> recent = new Queue<string>();
    public bool IsReady { get; private set; }
    public string Status { get; private set; } = "Voice: idle";
    public string LogPath => Path.Combine(Application.persistentDataPath, "VoiceRecognizer.log");

    [Serializable]
    private sealed class VoicePacket
    {
        public string kind;
        public string message;
        public string token;
        public string session;
        public long sequence;
        public long sentUtcMs;
    }

    private bool SessionWanted()
    {
        if (!BodyControlModePanel.UsesHand || !NetworkClient.isConnected) return false;
        var identity = NetworkClient.localPlayer;
        return identity != null && identity.TryGetComponent<NetworkPlayerRoleState>(out var player) &&
            player.Role == PlayerRole.Body && player.IsMatchStarted;
    }

    private bool CanUse(out BodyFireRequest fire, out BodyAim aim)
    {
        fire = null;
        aim = null;
        if ((requireApplicationFocus && !Application.isFocused) || NetworkLobbyPanel.IsTyping ||
            !MatchRoundController.LocalRoundActive) return false;
        var identity = NetworkClient.localPlayer;
        if (identity == null || !identity.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Body || !player.IsMatchStarted ||
            !identity.TryGetComponent(out fire)) return false;
        var character = TeamCharacterNetworkController.FindClientTeam(player.Team);
        if (character == null || character.Health == null || character.Health.IsDead) return false;
        aim = character.BodyAim;
        return aim != null && aim.ViewCamera != null && aim.ViewCamera.isActiveAndEnabled;
    }

    private void Update()
    {
        if (!SessionWanted())
        {
            StopSession();
            failed = false;
            return;
        }
        if (failed) return;
        if (receiver == null && !StartSession()) return;
        if (recognizer != null)
        {
            try
            {
                if (recognizer.HasExited)
                {
                    // Read a final UDP error before replacing it with an exit code.
                    ReadPackets();
                    if (!failed) Fail("Voice exited (" + recognizer.ExitCode + "). See VoiceRecognizer.log");
                    return;
                }
            }
            catch (InvalidOperationException)
            {
                Fail("Voice process is unavailable");
                return;
            }
        }
        ReadPackets();
        if (!failed && autoStartRecognizer && !IsReady &&
            Time.unscaledTime - startedAt > startupTimeoutSeconds)
            Fail("Voice startup timed out. Check microphone and log");
    }

    private bool StartSession()
    {
        try
        {
            // Automatic helpers get their own local port, so no fixed-port collision.
            receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, autoStartRecognizer ? 0 : listenPort));
            receiver.Client.Blocking = false;
            startedAt = Time.unscaledTime;
            token = autoStartRecognizer ? Guid.NewGuid().ToString("N") : "";
            seen.Clear();
            recent.Clear();
            if (!autoStartRecognizer)
            {
                IsReady = true;
                SetStatus("Voice: manual listener " + listenPort, 3f);
                return true;
            }
            if (Application.platform != RuntimePlatform.WindowsEditor &&
                Application.platform != RuntimePlatform.WindowsPlayer)
                throw new NotSupportedException("Voice auto-start currently supports Windows x64");
            string root = Application.isEditor
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "Voice", "runtime", "VoiceRuntime"))
                : Path.Combine(Directory.GetParent(Application.dataPath).FullName, "VoiceRuntime");
            string executable = Path.Combine(root, "VoiceRuntime.exe");
            string model = Path.Combine(root, "model");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(model, "model.int8.onnx")) ||
                !File.Exists(Path.Combine(model, "tokens.txt")))
                throw new FileNotFoundException("Voice runtime/model missing. Run build_voice_runtime.ps1 first");
            int port = ((IPEndPoint)receiver.Client.LocalEndPoint).Port;
            int parentId;
            using (var current = Process.GetCurrentProcess()) parentId = current.Id;
            string arguments = "--managed --model " + Quote(model) + " --unity-port " + port +
                " --parent-pid " + parentId + " --token " + token + " --log-file " + Quote(LogPath) +
                " --threshold " + speechThreshold.ToString(CultureInfo.InvariantCulture);
            if (microphoneDeviceIndex >= 0) arguments += " --device " + microphoneDeviceIndex;
            recognizer = new Process();
            recognizer.StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = arguments,
                WorkingDirectory = root,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            // The distributed runtime includes the standard PortAudio backend only.
            recognizer.StartInfo.EnvironmentVariables.Remove("SD_ENABLE_ASIO");
            recognizer.OutputDataReceived += (sender, message) => { };
            recognizer.ErrorDataReceived += (sender, message) => { };
            if (!recognizer.Start()) throw new InvalidOperationException("Could not start voice runtime");
            recognizer.BeginOutputReadLine();
            recognizer.BeginErrorReadLine();
            IsReady = false;
            SetStatus("Voice: loading model...", 0f);
            Debug.Log("[Voice] Started owned runtime / UDP " + port + " / log: " + LogPath, this);
            return true;
        }
        catch (Exception error)
        {
            Fail(error.Message);
            return false;
        }
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "") + "\"";

    private void ReadPackets()
    {
        for (int i = 0; i < 16 && receiver != null; i++)
        {
            try
            {
                if (!receiver.Client.Poll(0, SelectMode.SelectRead)) break;
                var sender = new IPEndPoint(IPAddress.Any, 0);
                byte[] bytes = receiver.Receive(ref sender);
                if (!IPAddress.IsLoopback(sender.Address) || bytes.Length > 2048) continue;
                VoicePacket packet;
                try { packet = JsonUtility.FromJson<VoicePacket>(Encoding.UTF8.GetString(bytes)); }
                catch (ArgumentException) { continue; }
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (packet == null || packet.sentUtcMs < now - 1000 || packet.sentUtcMs > now + 250 ||
                    (autoStartRecognizer && packet.token != token)) continue;
                if (packet.kind == "error")
                {
                    Fail("Voice error: " + packet.message);
                    return;
                }
                if (autoStartRecognizer && (packet.kind == "ready" || packet.kind == "heartbeat"))
                {
                    if (packet.kind == "ready" || packet.message == "ready")
                    {
                        if (!IsReady)
                        {
                            IsReady = true;
                            SetStatus("Voice: READY", 3f);
                            Debug.Log("[Voice] Ready", this);
                        }
                    }
                    else if (!IsReady && packet.message == "calibrating")
                        SetStatus("Voice: keep quiet for one second...", 0f);
                    continue;
                }
                if (packet.kind != "fire" || packet.sequence <= 0 || !IsReady ||
                    !Guid.TryParseExact(packet.session, "N", out _)) continue;
                string key = packet.session + ":" + packet.sequence;
                if (!seen.Add(key)) continue;
                recent.Enqueue(key);
                while (recent.Count > 128) seen.Remove(recent.Dequeue());
                if (CanUse(out var fire, out var aim))
                {
                    BodyControlModePanel.RequestUse(fire, aim);
                    Debug.Log("[Voice] Use requested #" + packet.sequence, this);
                }
            }
            catch (SocketException error)
            {
                if (error.SocketErrorCode != SocketError.WouldBlock) Fail("Voice UDP: " + error.Message);
                break;
            }
        }
    }

    private void SetStatus(string text, float seconds)
    {
        Status = text;
        statusUntil = seconds > 0 ? Time.unscaledTime + seconds : float.PositiveInfinity;
    }
    private void Fail(string message)
    {
        StopSession();
        failed = true;
        SetStatus(message, 0f);
        Debug.LogWarning("[Voice] " + message + " / " + LogPath, this);
    }
    public void RetryVoice()
    {
        StopSession();
        failed = false;
    }
    private void StopSession()
    {
        receiver?.Close();
        receiver = null;
        IsReady = false;
        var owned = recognizer;
        recognizer = null;
        if (owned == null) return;
        try { if (!owned.HasExited) owned.StandardInput.WriteLine("stop"); }
        catch (Exception) { }
        // Cleanup never blocks Unity's main thread. Parent watchdog covers game crashes.
        Task.Run(() =>
        {
            try
            {
                if (!owned.WaitForExit(1500)) owned.Kill();
            }
            catch (Exception) { }
            finally { owned.Dispose(); }
        });
    }
    private void OnGUI()
    {
        if (!showVoiceStatus || !SessionWanted() || (!failed && IsReady && Time.unscaledTime > statusUntil)) return;
        if (statusStyle == null)
            statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
        float width = Mathf.Min(540f, Screen.width - 24f);
        var area = new Rect((Screen.width - width) * 0.5f, Screen.height - (failed ? 125f : 75f), width, failed ? 110f : 60f);
        GUI.Box(area, GUIContent.none);
        GUI.Label(new Rect(area.x + 12, area.y + 8, width - 24, 55), Status, statusStyle);
        if (failed && GUI.Button(new Rect(area.x + 12, area.y + 66, 150, 32), "Retry voice")) RetryVoice();
    }
    private void OnDisable() => StopSession();
    private void OnDestroy() => StopSession();
    private void OnApplicationQuit() => StopSession();
}
