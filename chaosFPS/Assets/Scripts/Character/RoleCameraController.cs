
using UnityEngine;
using ChaosFPS.Body;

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

    [SerializeField]
    private ViewRole currentView;
    [SerializeField] private GameObject legsHud;
    [SerializeField] private GameObject legsSilhouetteCamera;

    private GameObject partDirectionHud;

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
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            SetView(ViewRole.Head);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            SetView(ViewRole.Body);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            SetView(ViewRole.Debug);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            SetView(ViewRole.Spectator);
        }
    }

    public void SetView(ViewRole role)
    {
        currentView = role;

        // 기존 몸통 조작 및 사격 연동
        mapBodyControls.SetBodyView(
            role == ViewRole.Body
        );

        // 하체 입력은 개발용 시점에서만 허용
        if (legInput != null)
        {
            legInput.enabled = role == ViewRole.Debug || role == ViewRole.Spectator;
        }

        // 머리 및 개발용 회전 입력
        if (testInput != null)
        {
            testInput.enabled =
                role != ViewRole.Body;
        }

        // 카메라 전환
        SetCamera(
            headCamera,
            role == ViewRole.Head
        );

        SetCamera(
            bodyCamera,
            role == ViewRole.Body
        );

        SetCamera(
            debugCamera,
            role == ViewRole.Debug
        );

        SetCamera(spectatorCamera, role == ViewRole.Spectator);

        bool showLegsView = role == ViewRole.Debug; // 현재 숫자 3번 시점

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

        AudioListener listener =
            cam.GetComponent<AudioListener>();

        if (listener != null)
        {
            listener.enabled = active;
        }
    }
}
