using Mirror;
using UnityEngine;
using ChaosFPS.Body;
using ChaosFPS.Networking;

[DefaultExecutionOrder(-50)]
public class RoleCameraController : MonoBehaviour
{
    public enum ViewRole
    {
        Head,
        Body,
        Debug,
        Spectator
    }

    [Header("Cameras")]
    public Camera headCamera;
    public Camera bodyCamera;
    public Camera debugCamera;
    public Camera spectatorCamera;

    [Header("Controllers")]
    public MapBodyControls mapBodyControls;
    public PartRotationTestInput testInput;
    public LegInputSource legInput;

    [Header("Settings")]
    public ViewRole startView = ViewRole.Debug;

    [SerializeField] private ViewRole currentView;
    [SerializeField] private GameObject legsHud;
    [SerializeField] private GameObject legsSilhouetteCamera;
    [SerializeField] private BodyHandInput bodyHandInput;

    private bool teamHeadViewActive;
    private Camera previousHeadCamera;
    private ViewRole previousView;

    private bool teamBodyViewActive;
    private BodyAim teamBodyAim;
    private Camera previousBodyCamera;
    private ViewRole viewBeforeTeamBody;

    public ViewRole CurrentView => currentView;

    private void Awake()
    {
        if (legInput == null)
            legInput = GetComponent<LegInputSource>();

        // 디버그 캐릭터와 네트워크 캐릭터 모두 같은 HUD 관리자를 사용한다.
        if (GetComponent<PartDirectionHudController>() == null)
            gameObject.AddComponent<PartDirectionHudController>();
    }

    private void Start()
    {
        SetView(startView);
    }

    private void Update()
    {
        // 입력 중인 UI가 있으면 카메라 전환 입력을 처리하지 않는다.
        if (NetworkLobbyPanel.IsTyping)
            return;

        if (teamBodyViewActive)
        {
            if (teamBodyAim == null || bodyCamera == null || !Application.isFocused)
                return;

            if (bodyHandInput != null && bodyHandInput.TryReadAim(out var handAim))
                teamBodyAim.SetAim(handAim);

            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0) &&
                bodyCamera.pixelRect.Contains(mouse) &&
                !NetworkLobbyPanel.BlocksAim(mouse) &&
                NetworkClient.localPlayer != null &&
                NetworkClient.localPlayer.TryGetComponent<BodyFireRequest>(out var fireRequest))
            {
                fireRequest.RequestFire(teamBodyAim.GetAimRay().direction);
            }

            return;
        }

        if (teamHeadViewActive)
            return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
            SetView(ViewRole.Head);
        else if (Input.GetKeyDown(KeyCode.Alpha2))
            SetView(ViewRole.Body);
        else if (Input.GetKeyDown(KeyCode.Alpha3))
            SetView(ViewRole.Debug);
        else if (Input.GetKeyDown(KeyCode.Alpha4))
            SetView(ViewRole.Spectator);
    }

    public PartRotationController GetHeadHudRotationTarget()
    {
        // 네트워크 Head 시점이면 팀 캐릭터의 Head Camera가 속한 캐릭터를 사용한다.
        if (teamHeadViewActive)
        {
            return headCamera != null
                ? headCamera.GetComponentInParent<PartRotationController>()
                : null;
        }

        // 오프라인 디버그 PlayerRoot에서는 자기 캐릭터의 각도를 사용한다.
        PartRotationController localRotation =
            GetComponent<PartRotationController>();

        if (localRotation != null)
            return localRotation;

        return headCamera != null
            ? headCamera.GetComponentInParent<PartRotationController>()
            : null;
    }

    public void SetTeamHeadView(Camera teamCamera)
    {
        if (teamCamera != null)
        {
            if (!teamHeadViewActive)
            {
                previousHeadCamera = headCamera;
                previousView = currentView;
            }

            SetCamera(headCamera, false);
            headCamera = teamCamera;
            teamHeadViewActive = true;
            SetView(ViewRole.Head);
            return;
        }

        if (!teamHeadViewActive)
            return;

        SetCamera(headCamera, false);
        headCamera = previousHeadCamera;
        previousHeadCamera = null;
        teamHeadViewActive = false;
        SetView(previousView);
    }

    public void SetTeamBodyView(BodyAim teamAim)
    {
        Camera teamCamera = teamAim != null
            ? teamAim.ViewCamera
            : null;

        if (teamCamera != null)
        {
            if (!teamBodyViewActive)
            {
                previousBodyCamera = bodyCamera;
                viewBeforeTeamBody = currentView;
            }

            SetCamera(bodyCamera, false);
            teamBodyAim = teamAim;
            teamBodyAim.SetAim(new Vector2(0.5f, 0.5f));
            bodyCamera = teamCamera;
            teamBodyViewActive = true;
            SetView(ViewRole.Body);
            return;
        }

        if (!teamBodyViewActive)
            return;

        SetCamera(bodyCamera, false);
        bodyCamera = previousBodyCamera;
        previousBodyCamera = null;
        teamBodyAim = null;
        teamBodyViewActive = false;
        bodyHandInput?.StopTracking();
        SetView(viewBeforeTeamBody);
    }

    public void SetView(ViewRole role)
    {
        currentView = role;

        mapBodyControls.SetBodyView(
            role == ViewRole.Body && !teamBodyViewActive
        );

        if (legInput != null)
        {
            legInput.enabled =
                role == ViewRole.Debug ||
                role == ViewRole.Spectator;
        }

        // 팀 Head 시점 입력은 네트워크 쪽에서 처리한다.
        if (testInput != null)
            testInput.enabled = !teamHeadViewActive &&
                                role != ViewRole.Body;

        SetCamera(headCamera, role == ViewRole.Head);
        SetCamera(bodyCamera, role == ViewRole.Body);
        SetCamera(debugCamera, role == ViewRole.Debug);
        SetCamera(spectatorCamera, role == ViewRole.Spectator);

        bool showLegsView = role == ViewRole.Debug;

        if (legsHud != null)
            legsHud.SetActive(showLegsView);

        if (legsSilhouetteCamera != null)
            legsSilhouetteCamera.SetActive(showLegsView);
    }

    private void SetCamera(Camera cam, bool active)
    {
        if (cam == null)
            return;

        cam.enabled = active;

        AudioListener listener = cam.GetComponent<AudioListener>();
        if (listener != null)
            listener.enabled = active;
    }

    private void OnGUI()
    {
        if (teamBodyViewActive)
            MapBodyControls.DrawAimReticle(teamBodyAim);
    }
}
