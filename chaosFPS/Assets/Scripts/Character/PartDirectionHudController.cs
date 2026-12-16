using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PartDirectionHudController : MonoBehaviour
{
    [SerializeField] private RoleCameraController roleCameraController;

    private PartDirectionHud hud;

    private void Awake()
    {
        if (roleCameraController == null)
            roleCameraController = GetComponent<RoleCameraController>();
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || roleCameraController == null ||
            roleCameraController.CurrentView != RoleCameraController.ViewRole.Head)
            return;

        bool useTeamBColor = false;
        if (NetworkClient.active || NetworkServer.active)
        {
            if (!roleCameraController.IsRenderingTeamHeadView)
                return;

            var local = NetworkClient.localPlayer;
            if (local == null || !local.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
                !player.IsMatchStarted || player.Role != PlayerRole.Head)
                return;
            useTeamBColor = player.Team == ChaosTeam.TeamB;
        }

        var rotation = roleCameraController.GetHeadHudRotationTarget();
        if (rotation == null)
            return;

        hud ??= new PartDirectionHud();
        hud.Draw(rotation, useTeamBColor);
    }

    private void OnDestroy()
    {
        hud?.Dispose();
    }
}
