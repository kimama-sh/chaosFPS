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
    private bool reloadGestureLatched;

    private bool teamHeadViewActive;
    private Camera previousHeadCamera;
    private ViewRole previousView;

    private bool teamBodyViewActive;
    private BodyAim teamBodyAim;
    private Camera previousBodyCamera;
    private ViewRole viewBeforeTeamBody;
    private GUIStyle ammoTitleStyle;
    private GUIStyle ammoStatusStyle;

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

            if (BodyControlModePanel.UsesHand)
            {
                if (bodyHandInput != null)
                {
                    if (bodyHandInput.TryReadAim(out var handAim))
                        teamBodyAim.SetAim(handAim);

                    var gesture = bodyHandInput.CurrentGesture;
                    BodyControlModePanel.ReadHandSelection(gesture);
                    if (gesture != BodyHandInput.HandGesture.None &&
                        gesture != BodyHandInput.HandGesture.Reload)
                        reloadGestureLatched = false;

                    if (gesture == BodyHandInput.HandGesture.Reload && !reloadGestureLatched)
                    {
                        reloadGestureLatched = true;
                        var player = NetworkClient.localPlayer;
                        if (BodyControlModePanel.Selected == BodyControlModePanel.Equipment.Gun &&
                            player != null && player.TryGetComponent<BodyFireRequest>(out var weapon))
                        {
                            weapon.RequestReload();
                            Debug.Log("[BodyHand] Reload requested", this);
                        }
                    }
                }
            }
            else
            {
                BodyControlModePanel.ReadItemKeys();
                Vector2 mouse = Input.mousePosition;
                if (bodyCamera.pixelRect.Contains(mouse) && !NetworkLobbyPanel.BlocksAim(mouse))
                {
                    Vector3 viewport = bodyCamera.ScreenToViewportPoint(mouse);
                    teamBodyAim.SetAim(new Vector2(viewport.x, viewport.y));
                    if (Input.GetMouseButtonDown(0) && NetworkClient.localPlayer != null &&
                        NetworkClient.localPlayer.TryGetComponent<BodyFireRequest>(out var weapon))
                        BodyControlModePanel.RequestUse(weapon, teamBodyAim);
                }
            }

            return;
        }

        if (teamHeadViewActive)
            return;

        if (NetworkClient.active)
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
            if (teamBodyAim != null && teamBodyAim != teamAim)
                teamBodyAim.SetLocalWeaponView(false);
            teamBodyAim = teamAim;
            teamBodyAim.SetLocalWeaponView(true);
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
        if (teamBodyAim != null)
            teamBodyAim.SetLocalWeaponView(false);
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



    private void DrawScopePreview()
    {
        if (!MatchRoundController.LocalRoundActive)
            return;

        var localPlayer = NetworkClient.localPlayer;
        if (localPlayer == null ||
            !localPlayer.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Head || !player.IsMatchStarted)
            return;

        if (player.Team != ChaosTeam.TeamA && player.Team != ChaosTeam.TeamB)
            return;

        var ownTeam = TeamCharacterNetworkController.FindClientTeam(player.Team);
        if (ownTeam == null || !ownTeam.IsScopeActive) return;
        var camera = ownTeam != null ? ownTeam.HeadCamera : null;
        if (camera == null)
            return;

        var enemyTeam = player.Team == ChaosTeam.TeamA ? ChaosTeam.TeamB : ChaosTeam.TeamA;
        var enemy = TeamCharacterNetworkController.FindClientTeam(enemyTeam);
        if (enemy == null || enemy.Health == null || enemy.Health.IsDead)
            return;

        Vector3 point = camera.WorldToScreenPoint(enemy.transform.position + Vector3.up * 1.8f);
        if (point.z <= 0f || !camera.pixelRect.Contains((Vector2)point))
            return;

        var previousColor = GUI.color;
        GUI.color = Color.cyan;
        GUI.DrawTexture(new Rect(point.x - 5f, Screen.height - point.y - 5f, 10f, 10f),
            Texture2D.whiteTexture);
        GUI.color = previousColor;
    }
    private void OnGUI()
    {

        DrawScopePreview();

        if (!teamBodyViewActive) return;
        MapBodyControls.DrawAimReticle(teamBodyAim);

        var localPlayer = NetworkClient.localPlayer;
        if (localPlayer == null ||
            !localPlayer.TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Body || !player.IsMatchStarted) return;

        var character = TeamCharacterNetworkController.FindClientTeam(player.Team);
        if (character == null) return;

        if (ammoTitleStyle == null)
        {
            ammoTitleStyle = new GUIStyle(GUI.skin.label);
            ammoTitleStyle.fontSize = 34;
            ammoTitleStyle.fontStyle = FontStyle.Bold;
            ammoTitleStyle.normal.textColor = Color.white;
            ammoStatusStyle = new GUIStyle(GUI.skin.label);
            ammoStatusStyle.fontSize = 22;
            ammoStatusStyle.normal.textColor = new Color(0.55f, 0.95f, 0.75f);
        }

        string title;
        string status;
        string throwHint = BodyControlModePanel.UsesHand ? "VOICE TO THROW" : "LMB TO THROW";
        switch (BodyControlModePanel.Selected)
        {
            case BodyControlModePanel.Equipment.Gun:
                if (!character.TryGetComponent<TeamShotgunState>(out var shotgun))
                {
                    title = "AMMO  --";
                    status = "NOT CONFIGURED";
                    break;
                }
                title = $"AMMO  {shotgun.RoundsInMagazine} / {TeamShotgunState.MagazineCapacity}";
                string reloadHint = BodyControlModePanel.UsesHand ? "FIST TO RELOAD" : "R TO RELOAD";
                if (character.TryGetComponent<TeamMudState>(out var mud) && mud.IsJammed)
                    status = "MUZZLE BLOCKED";
                else if (shotgun.IsReloading)
                    status = $"RELOADING  {shotgun.ReloadRemaining:0.0}s";
                else if (shotgun.RoundsInMagazine == 0)
                    status = "EMPTY - " + reloadHint;
                else if (shotgun.RoundsInMagazine == TeamShotgunState.MagazineCapacity)
                    status = "FULL";
                else
                    status = reloadHint;
                break;

            case BodyControlModePanel.Equipment.Grenade:
                if (character.TryGetComponent<TeamGrenadeState>(out var grenades))
                {
                    title = $"GRENADES  {grenades.Remaining} / {TeamGrenadeState.Capacity}";
                    status = grenades.Remaining == 0 ? "EMPTY" : throwHint;
                }
                else
                {
                    title = "GRENADES  --";
                    status = "NOT CONFIGURED";
                }
                break;

            case BodyControlModePanel.Equipment.MudBall:
                if (character.TryGetComponent<TeamMudState>(out var mudStock))
                {
                    title = $"MUD BALLS  {mudStock.Remaining} / {TeamMudState.Capacity}";
                    status = mudStock.Remaining == 0 ? "EMPTY" : throwHint;
                }
                else
                {
                    title = "MUD BALLS  --";
                    status = "NOT CONFIGURED";
                }
                break;

            case BodyControlModePanel.Equipment.TearGas:
                if (character.TryGetComponent<TeamGrenadeState>(out var tearGasStock) &&
                    tearGasStock.TearGasPrefab != null)
                {
                    title = $"TEAR GAS  {tearGasStock.TearGasRemaining} / {TeamGrenadeState.Capacity}";
                    status = tearGasStock.TearGasRemaining == 0 ? "EMPTY" : throwHint;
                }
                else
                {
                    title = "TEAR GAS  --";
                    status = "NOT CONFIGURED";
                }
                break;

            case BodyControlModePanel.Equipment.Scope:
                title = $"SCOPE  {character.ScopeRemaining} / {TeamCharacterNetworkController.ScopeCapacity}";
                if (character.IsScopeActive)
                    status = "ACTIVE";
                else if (character.ScopeRemaining == 0)
                    status = "EMPTY";
                else
                    status = BodyControlModePanel.UsesHand ? "VOICE TO USE" : "LMB TO USE";
                break;

            default:
                return;
        }

        if (character.Health == null || character.Health.IsDead)
            status = "UNAVAILABLE";
        else if (!MatchRoundController.LocalRoundActive)
            status = "ROUND PAUSED";

        float width = Mathf.Min(400f, Screen.width - 32f);
        float left = Screen.width - width - 16f;
        float top = Screen.height - 126f;
        Color previousColor = GUI.color;
        GUI.color = new Color(0.05f, 0.08f, 0.10f, 0.92f);
        GUI.DrawTexture(new Rect(left, top, width, 110f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(left + 18f, top + 10f, width - 36f, 48f), title, ammoTitleStyle);
        GUI.Label(new Rect(left + 18f, top + 65f, width - 36f, 35f), status, ammoStatusStyle);
        GUI.color = previousColor;
    }
}
