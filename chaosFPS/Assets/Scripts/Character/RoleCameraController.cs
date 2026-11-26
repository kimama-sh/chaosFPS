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

    private GameObject partDirectionHud;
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
    }

    private void Start()
    {
        SetView(startView);

        if (headCamera != null && TryGetComponent(out PartRotationController rotation))
            partDirectionHud = PartDirectionHud.Create(this, rotation);
    }

    private void OnDestroy()
    {
        if (partDirectionHud != null)
            Destroy(partDirectionHud);
    }

    private void Update()
    {
        // 팀 머리 카메라를 보는 동안에는 테스트용 숫자키 전환을 잠근다.
        if (NetworkLobbyPanel.IsTyping)
            return;

        if (teamBodyViewActive)
        {
            Vector3 mouse = Input.mousePosition;

            if (teamBodyAim != null &&
                bodyCamera != null &&
                bodyCamera.pixelRect.Contains((Vector2)mouse) &&
                !NetworkLobbyPanel.BlocksAim(mouse))
            {
                teamBodyAim.SetAim(bodyCamera.ScreenToViewportPoint(mouse));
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
        Camera teamCamera = teamAim != null ? teamAim.ViewCamera : null;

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
        SetView(viewBeforeTeamBody);
    }

    public void SetView(ViewRole role)
    {
        currentView = role;

        mapBodyControls.SetBodyView(role == ViewRole.Body && !teamBodyViewActive);

        if (legInput != null)
            legInput.enabled = role == ViewRole.Debug || role == ViewRole.Spectator;

        // 팀 머리의 화살표 입력은 네트워크 쪽에서 처리한다.
        if (testInput != null)
            testInput.enabled = !teamHeadViewActive && role != ViewRole.Body;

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
