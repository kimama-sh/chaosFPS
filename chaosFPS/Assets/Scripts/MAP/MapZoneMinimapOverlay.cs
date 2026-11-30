using System.Collections.Generic;
using Mirror;
using nickmaltbie.MinimapTools.Icon;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class MapZoneMinimapOverlay : MonoBehaviour
{
    [Header("Optional references")]
    [SerializeField] private SimpleStaticMinimap minimap;
    [SerializeField] private MapZoneMapData mapData;
    [SerializeField] private MapZoneProgressionTest progression;

    [Header("Hide this icon from the Legs minimap")]
    [SerializeField] private AbstractSpriteIcon localPlayerIcon;

    private MapZoneMinimapGraphic graphic;
    private MapZoneProgressionTest boundProgression;
    private bool warnedMissingIcon;
    private RoleCameraController viewController;

    private void Awake()
    {
        ResolveReferences();
        EnsureGraphic();
        BindProgression();
        ConfigureGraphic();
        UpdateGraphicVisibility();
    }

    private void Start()
    {
        ResolveReferences();
        EnsureGraphic();
        BindProgression();
        ConfigureGraphic();
        UpdateGraphicVisibility();
    }

    private void LateUpdate()
    {
        if (minimap == null || mapData == null)
            ResolveReferences();

        if (graphic == null)
            EnsureGraphic();

        if (graphic != null)
            ConfigureGraphic();
        UpdateGraphicVisibility();

        //RemoveLocalPlayerIcon();
    }

    private void OnEnable()
    {
        ResolveReferences();
        BindProgression();
    }

    private void OnDisable()
    {
        UnbindProgression();
    }

    private void OnDestroy()
    {
        UnbindProgression();
    }

    private void ResolveReferences()
    {
        if (minimap == null)
            minimap = GetComponent<SimpleStaticMinimap>();

        if (mapData == null)
            mapData = FindObjectOfType<MapZoneMapData>(true);

        if (progression == null)
            progression = FindObjectOfType<MapZoneProgressionTest>(true);

        if (localPlayerIcon == null)
            localPlayerIcon = FindLocalPlayerIcon();

        ResolveViewController();
    }

    private AbstractSpriteIcon FindLocalPlayerIcon()
    {
        // 네트워크 플레이에서는 로컬 플레이어의 아이콘을 우선 찾는다.
        if (NetworkClient.localPlayer != null)
        {
            AbstractSpriteIcon networkIcon =
                NetworkClient.localPlayer
                    .GetComponentInChildren<AbstractSpriteIcon>(true);

            if (networkIcon != null)
                return networkIcon;
        }

        // 오프라인 디버그에서는 PlayerRoot의 RoleCameraController를 이용해 찾는다.
        RoleCameraController[] controllers =
            FindObjectsOfType<RoleCameraController>(true);

        foreach (RoleCameraController controller in controllers)
        {
            if (controller == null || !controller.isActiveAndEnabled)
                continue;

            AbstractSpriteIcon debugIcon =
                controller.GetComponentInChildren<AbstractSpriteIcon>(true);

            if (debugIcon != null)
                return debugIcon;
        }

        return null;
    }

    private void ResolveViewController()
    {
        if (viewController != null &&
            viewController.isActiveAndEnabled &&
            viewController.gameObject.scene == gameObject.scene)
            return;

        viewController = null;
        RoleCameraController[] controllers =
            FindObjectsOfType<RoleCameraController>(true);

        foreach (RoleCameraController controller in controllers)
        {
            if (controller == null ||
                !controller.isActiveAndEnabled ||
                controller.gameObject.scene != gameObject.scene)
                continue;

            viewController = controller;
            break;
        }
    }

    private void EnsureGraphic()
    {
        if (graphic != null)
            return;

        graphic = GetComponentInChildren<MapZoneMinimapGraphic>(true);

        if (graphic == null)
        {
            GameObject graphicObject = new GameObject(
                "Map Zone Overlay",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(MapZoneMinimapGraphic));

            RectTransform rectTransform =
                graphicObject.GetComponent<RectTransform>();

            rectTransform.SetParent(transform, false);
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;

            graphic = graphicObject.GetComponent<MapZoneMinimapGraphic>();
        }

        graphic.transform.SetAsLastSibling();
    }

    private void ConfigureGraphic()
    {
        if (graphic == null || minimap == null || mapData == null)
            return;

        graphic.Configure(minimap, mapData, progression);
    }

    private void UpdateGraphicVisibility()
    {
        if (graphic == null)
            return;

        ResolveViewController();

        // RoleCameraController는 현재 Legs HUD를 Debug 시점에서만 켠다.
        // 구역 그래픽도 같은 조건을 적용해 Head/Body 화면에서는 그리지 않는다.
        bool shouldShow =
            viewController != null &&
            viewController.CurrentView == RoleCameraController.ViewRole.Debug;

        if (graphic.enabled != shouldShow)
            graphic.enabled = shouldShow;
    }

    private void RemoveLocalPlayerIcon()
    {
        if (minimap == null)
            return;

        if (localPlayerIcon == null)
            localPlayerIcon = FindLocalPlayerIcon();

        if (localPlayerIcon != null)
        {
            // 아이콘 컴포넌트나 플레이어 오브젝트는 유지하고,
            // 이 Legs 미니맵에서만 로컬 플레이어 아이콘을 제거한다.
            minimap.RemoveIcon(localPlayerIcon);
            return;
        }

        if (!warnedMissingIcon)
        {
            Debug.LogWarning(
                "[MapZoneMinimapOverlay] 로컬 플레이어의 AbstractSpriteIcon을 찾지 못했습니다. " +
                "NetworkClient.localPlayer 또는 활성 RoleCameraController 아래에 " +
                "아이콘 컴포넌트가 있는지 확인하세요.",
                this);

            warnedMissingIcon = true;
        }
    }

    private void BindProgression()
    {
        if (progression == boundProgression)
            return;

        UnbindProgression();

        boundProgression = progression;

        if (boundProgression != null)
            boundProgression.ZoneStatesChanged += OnZoneStatesChanged;
    }

    private void UnbindProgression()
    {
        if (boundProgression != null)
            boundProgression.ZoneStatesChanged -= OnZoneStatesChanged;

        boundProgression = null;
    }

    private void OnZoneStatesChanged()
    {
        if (graphic != null)
            graphic.SetVerticesDirty();
    }
}