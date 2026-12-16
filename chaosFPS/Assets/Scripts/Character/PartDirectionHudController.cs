using UnityEngine;
using Mirror;
using ChaosFPS.Networking;

[DisallowMultipleComponent]
public sealed class PartDirectionHudController : MonoBehaviour
{
    [SerializeField] private RoleCameraController roleCameraController;

    private PartRotationController currentRotation;
    private GameObject hudRoot;

    private void Awake()
    {
        ResolveRoleCameraController();
    }

    private void LateUpdate()
    {
        ResolveRoleCameraController();

        // 온라인에서는 실제 플레이어 역할을 검사
        if (NetworkClient.active || NetworkServer.active)
        {
            if (NetworkClient.localPlayer == null ||
                !NetworkClient.localPlayer.TryGetComponent<NetworkPlayerRoleState>(
                    out var player) ||
                !player.IsMatchStarted ||
                player.Role != PlayerRole.Head)
            {
                DestroyHud();
                return;
            }
        }

        // 기존 머리 HUD 처리
        PartRotationController requestedRotation = null;

        if (roleCameraController != null &&
            roleCameraController.CurrentView ==
            RoleCameraController.ViewRole.Head)
        {
            requestedRotation =
                roleCameraController.GetHeadHudRotationTarget();
        }

        if (requestedRotation == currentRotation)
            return;

        DestroyHud();

        currentRotation = requestedRotation;

        if (currentRotation != null)
            hudRoot = PartDirectionHud.Create(currentRotation);
    }

    private void ResolveRoleCameraController()
    {
        if (roleCameraController == null)
            roleCameraController = GetComponent<RoleCameraController>();
    }

    private void DestroyHud()
    {
        if (hudRoot == null)
        {
            currentRotation = null;
            return;
        }

        if (Application.isPlaying)
            Destroy(hudRoot);
        else
            DestroyImmediate(hudRoot);

        hudRoot = null;
        currentRotation = null;
    }

    private void OnDisable()
    {
        DestroyHud();
    }

    private void OnDestroy()
    {
        DestroyHud();
    }
}