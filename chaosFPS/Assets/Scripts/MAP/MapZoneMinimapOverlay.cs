using System.Collections.Generic;
using Mirror;
using nickmaltbie.MinimapTools.Icon;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;
using ChaosFPS.Networking;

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
        // ��Ʈ��ũ �÷��̿����� ���� �÷��̾��� �������� �켱 ã�´�.
        if (NetworkClient.localPlayer != null)
        {
            AbstractSpriteIcon networkIcon =
                NetworkClient.localPlayer
                    .GetComponentInChildren<AbstractSpriteIcon>(true);

            if (networkIcon != null)
                return networkIcon;
        }

        // �������� ����׿����� PlayerRoot�� RoleCameraController�� �̿��� ã�´�.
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

        bool shouldShow = false;

        if (NetworkClient.active || NetworkServer.active)
        {
            // 온라인에서는 다리 담당자에게만 표시
            if (NetworkClient.localPlayer != null &&
                NetworkClient.localPlayer.TryGetComponent(
                    out NetworkPlayerRoleState player))
            {
                shouldShow =
                    player.IsMatchStarted &&
                    player.Role == PlayerRole.Legs;
            }
        }
        else
        {
            // 기존 오프라인 테스트 방식 유지
            ResolveViewController();

            shouldShow =
                viewController != null &&
                viewController.CurrentView ==
                    RoleCameraController.ViewRole.Debug;
        }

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
            // ������ ������Ʈ�� �÷��̾� ������Ʈ�� �����ϰ�,
            // �� Legs �̴ϸʿ����� ���� �÷��̾� �������� �����Ѵ�.
            minimap.RemoveIcon(localPlayerIcon);
            return;
        }

        if (!warnedMissingIcon)
        {
            Debug.LogWarning(
                "[MapZoneMinimapOverlay] ���� �÷��̾��� AbstractSpriteIcon�� ã�� ���߽��ϴ�. " +
                "NetworkClient.localPlayer �Ǵ� Ȱ�� RoleCameraController �Ʒ��� " +
                "������ ������Ʈ�� �ִ��� Ȯ���ϼ���.",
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