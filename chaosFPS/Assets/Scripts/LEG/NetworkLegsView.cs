using Mirror;
using UnityEngine;
using ChaosFPS.Networking;

[RequireComponent(typeof(LegMovement))]
[RequireComponent(typeof(RoleCameraController))]
[DefaultExecutionOrder(500)]
public sealed class NetworkLegsView : MonoBehaviour
{
    private ChaosFPS.Body.BodyEquipmentHud scoreHud;

    private void OnGUI()
    {
        if (!legsViewActive || Event.current.type != EventType.Repaint)
            return;

        GameUiFont.ApplyToGui();
        scoreHud ??= new ChaosFPS.Body.BodyEquipmentHud();
        scoreHud.DrawScoreOnly();
    }

    private RoleCameraController roleCamera;
    private LegMovement legMovement;

    private LegAnimation legAnimation;

    private Collider[] proxyColliders;
    private Renderer[] proxyRenderers;

    private bool[] originalColliderStates;
    private bool[] originalRendererStates;

    private bool networkRigActive;
    private bool legsViewActive;

    private int originalCullingMask;
    private CameraClearFlags originalClearFlags;
    private Color originalBackgroundColor;

    private bool originalMovementEnabled;

    private void Awake()
    {
        roleCamera = GetComponent<RoleCameraController>();
        legMovement = GetComponent<LegMovement>();

        legAnimation = GetComponent<LegAnimation>();

        proxyColliders =
            GetComponentsInChildren<Collider>(true);

        proxyRenderers =
            GetComponentsInChildren<Renderer>(true);

        originalColliderStates =
            new bool[proxyColliders.Length];

        originalRendererStates =
            new bool[proxyRenderers.Length];

        for (int i = 0; i < proxyColliders.Length; i++)
        {
            originalColliderStates[i] =
                proxyColliders[i].enabled;
        }

        for (int i = 0; i < proxyRenderers.Length; i++)
        {
            originalRendererStates[i] =
                proxyRenderers[i].enabled;
        }

        originalMovementEnabled = legMovement.enabled;

        if (NetworkServer.active || NetworkClient.active)
            PrepareNetworkRig();
    }

    private void LateUpdate()
    {
        if (!NetworkServer.active && !NetworkClient.active)
        {
            if (networkRigActive)
                RestoreOfflineRig();

            return;
        }

        if (!networkRigActive)
            PrepareNetworkRig();

        NetworkIdentity localPlayer =
            NetworkClient.localPlayer;

        if (localPlayer == null ||
            !localPlayer.TryGetComponent(
                out NetworkPlayerRoleState player))
        {
            HideLegsView();
            return;
        }

        if (player.Role != PlayerRole.Legs ||
            !player.IsMatchStarted)
        {
            HideLegsView();
            return;
        }

        TeamCharacterNetworkController character =
            TeamCharacterNetworkController.FindClientTeam(
                player.Team
            );

        if (character == null ||
            character.LegMovement == null)
        {
            HideLegsView();
            return;
        }

        // 기존 PlayerRoot가 실제 팀 캐릭터 위치를 따라감
        transform.position = character.transform.position;

        // 실루엣 카메라가 하체 회전을 따라감
        if (legMovement.characterModel != null)
        {
            legMovement.characterModel.rotation =
                Quaternion.Euler(
                    0f,
                    character.LegMovement.LegYaw,
                    0f
                );
        }

        // 실제 온라인 캐릭터의 이동 속도를
        // 실루엣 애니메이션에 전달
        if (legAnimation != null)
        {
            NetworkLegSpeed speedSource =
                character.GetComponent<NetworkLegSpeed>();

            float speed = speedSource != null
                ? speedSource.CurrentSpeed
                : character.LegMovement.CurrentSpeed;

            legAnimation.SetExternalSpeed(speed);
        }

        if (!legsViewActive)
            ShowLegsView();

        // 오프라인 테스트용 입력은 비활성화
        if (roleCamera.legInput != null)
            roleCamera.legInput.enabled = false;
    }

    private void PrepareNetworkRig()
    {
        networkRigActive = true;

        // 오프라인 테스트 캐릭터의 직접 이동 방지
        legMovement.enabled = false;

        // 실제 온라인 캐릭터와 충돌하지 않도록 처리
        foreach (Collider item in proxyColliders)
        {
            if (item != null)
                item.enabled = false;
        }

        SetProxyVisible(false);
    }

    private void ShowLegsView()
    {
        legsViewActive = true;

        // 기존 다리 HUD 및 실루엣 카메라 활성화
        roleCamera.SetView(
            RoleCameraController.ViewRole.Debug
        );

        // 일반적인 3D 시야는 검은 배경으로 제한
        Camera camera = roleCamera.debugCamera;

        if (camera != null)
        {
            originalCullingMask = camera.cullingMask;
            originalClearFlags = camera.clearFlags;
            originalBackgroundColor = camera.backgroundColor;

            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
        }

        SetProxyVisible(true);

        Debug.Log("[Legs] Online legs view activated.");
    }

    private void HideLegsView()
    {
        if (!legsViewActive)
            return;

        legsViewActive = false;

        Camera camera = roleCamera.debugCamera;

        if (camera != null)
        {
            camera.cullingMask = originalCullingMask;
            camera.clearFlags = originalClearFlags;
            camera.backgroundColor = originalBackgroundColor;
        }

        SetProxyVisible(false);
    }

    private void SetProxyVisible(bool visible)
    {
        int silhouetteLayer =
            LayerMask.NameToLayer("LegsSilhouette");

        for (int i = 0; i < proxyRenderers.Length; i++)
        {
            Renderer item = proxyRenderers[i];

            if (item == null)
                continue;

            item.enabled =
                visible &&
                originalRendererStates[i] &&
                item.gameObject.layer == silhouetteLayer;
        }
    }

    private void RestoreOfflineRig()
    {
        HideLegsView();

        if (legAnimation != null)
            legAnimation.ClearExternalSpeed();

        networkRigActive = false;

        legMovement.enabled = originalMovementEnabled;

        for (int i = 0; i < proxyColliders.Length; i++)
        {
            if (proxyColliders[i] != null)
            {
                proxyColliders[i].enabled =
                    originalColliderStates[i];
            }
        }

        for (int i = 0; i < proxyRenderers.Length; i++)
        {
            if (proxyRenderers[i] != null)
            {
                proxyRenderers[i].enabled =
                    originalRendererStates[i];
            }
        }

        roleCamera.SetView(roleCamera.startView);
    }
}
