using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Mirror;
using UnityEngine;
using ChaosFPS.Body;
using ChaosFPS.Networking;

// Attach once to MatchScene / PlayerRoot, alongside RoleCameraController.
// This is a local development bridge; speech recognition runs in Python.
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class BodyVoiceInput : MonoBehaviour
{
    [SerializeField, Range(1024, 65535)] private int listenPort = 17841;
    [SerializeField] private bool requireApplicationFocus = true;
    private UdpClient receiver;
    private float retryAt;
    private readonly HashSet<string> seen = new HashSet<string>();
    private readonly Queue<string> recent = new Queue<string>();

    [Serializable]
    private sealed class FirePacket
    {
        public string kind;
        public string session;
        public long sequence;
        public long sentUtcMs;
    }

    private bool TryGetLocalBody(
        out BodyFireRequest fire, out BodyAim aim)
    {
        fire = null;
        aim = null;
        if (!BodyControlModePanel.UsesHand ||
            (requireApplicationFocus && !Application.isFocused) ||
            NetworkLobbyPanel.IsTyping || !NetworkClient.isConnected ||
            !MatchRoundController.LocalRoundActive)
            return false;

        var identity = NetworkClient.localPlayer;
        if (identity == null ||
            !identity.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Body || !player.IsMatchStarted ||
            !identity.TryGetComponent(out fire))
            return false;

        var character = TeamCharacterNetworkController.FindClientTeam(player.Team);
        if (character == null || character.Health == null || character.Health.IsDead)
            return false;

        aim = character.BodyAim;
        return aim != null && aim.ViewCamera != null && aim.ViewCamera.isActiveAndEnabled;
    }

    private void Update()
    {
        if (!TryGetLocalBody(out var fire, out var aim))
        {
            CloseReceiver();
            return;
        }

        if (receiver == null)
        {
            if (Time.unscaledTime < retryAt) return;
            try
            {
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, listenPort));
                receiver.Client.Blocking = false;
                Debug.Log($"[Voice] Listening on 127.0.0.1:{listenPort}", this);
            }
            catch (SocketException error)
            {
                CloseReceiver();
                retryAt = Time.unscaledTime + 2f;
                Debug.LogWarning($"[Voice] Cannot open port {listenPort}: {error.Message}", this);
                return;
            }
        }

        // Main-thread, non-blocking reads. Never call Unity/Mirror from a socket thread.
        for (int i = 0; i < 8; i++)
        {
            try
            {
                if (!receiver.Client.Poll(0, SelectMode.SelectRead)) break;
                IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                byte[] bytes = receiver.Receive(ref sender);
                if (!IPAddress.IsLoopback(sender.Address) || bytes.Length > 512) continue;

                FirePacket packet;
                try { packet = JsonUtility.FromJson<FirePacket>(Encoding.UTF8.GetString(bytes)); }
                catch (ArgumentException) { continue; }

                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (packet == null || packet.kind != "fire" || packet.sequence <= 0 ||
                    !Guid.TryParseExact(packet.session, "N", out _) ||
                    packet.sentUtcMs < now - 1000 || packet.sentUtcMs > now + 250)
                    continue;

                string key = packet.session + ":" + packet.sequence;
                if (!seen.Add(key)) continue;
                recent.Enqueue(key);
                while (recent.Count > 128) seen.Remove(recent.Dequeue());

                BodyControlModePanel.RequestUse(fire, aim);
                Debug.Log($"[Voice] Use requested #{packet.sequence}", this);
            }
            catch (SocketException error)
            {
                if (error.SocketErrorCode != SocketError.WouldBlock)
                {
                    Debug.LogWarning($"[Voice] Receive failed: {error.Message}", this);
                    CloseReceiver();
                    retryAt = Time.unscaledTime + 2f;
                }
                break;
            }
        }
    }

    private void CloseReceiver()
    {
        receiver?.Close();
        receiver = null;
    }

    private void OnDisable() => CloseReceiver();
    private void OnDestroy() => CloseReceiver();
}
