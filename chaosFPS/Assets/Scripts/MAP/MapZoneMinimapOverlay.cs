using System.Collections.Generic;
using Mirror;
using nickmaltbie.MinimapTools.Icon;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;
using UnityEngine.UI;
using ChaosFPS.Networking;

[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]
public sealed class MapZoneMinimapOverlay : MonoBehaviour
{
    [Header("Optional references")]
    [SerializeField] private SimpleStaticMinimap minimap;
    [SerializeField] private MapZoneMapData mapData;

    [Header("Hide this icon from the Legs minimap")]
    [SerializeField] private AbstractSpriteIcon localPlayerIcon;

    private MapZoneMinimapGraphic graphic;
    private MapZoneMinimapGraphic zoneArtwork;
    private Image mapFrame;
    private bool warnedMissingIcon;
    private RoleCameraController viewController;
    private RectTransform mapRect;
    private RectTransform mapBackground;
    private Vector2 originalAnchorMin;
    private Vector2 originalAnchorMax;
    private Vector2 originalPivot;
    private Vector2 originalSizeDelta;
    private Vector2 originalPosition;
    private bool layoutCaptured;
    private bool layoutReady;

    private void Awake()
    {
        ResolveReferences();
        CaptureLayout();
        EnsureGraphic();
        ConfigureGraphic();
        UpdateGraphicVisibility();
    }

    private void Start()
    {
        ResolveReferences();
        EnsureGraphic();
        ConfigureGraphic();
        UpdateGraphicVisibility();
    }

    private void OnEnable()
    {
        layoutReady = false;
        Canvas.willRenderCanvases += RefreshLayoutBeforeRender;
        UpdateGraphicVisibility();
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= RefreshLayoutBeforeRender;
        layoutReady = false;
    }

    private void CaptureLayout()
    {
        if (layoutCaptured || minimap == null) return;
        mapRect = minimap.transform as RectTransform;
        if (mapRect == null) return;
        // Save the authored stretch/padding before SimpleStaticMinimap.Start()
        // replaces it with a size measured while the HUD is first activating.
        originalAnchorMin = mapRect.anchorMin;
        originalAnchorMax = mapRect.anchorMax;
        originalPivot = mapRect.pivot;
        originalSizeDelta = mapRect.sizeDelta;
        originalPosition = mapRect.anchoredPosition;
        layoutCaptured = true;
    }

    private void RefreshLayoutBeforeRender()
    {
        if (!isActiveAndEnabled || minimap == null || !layoutCaptured ||
            !(mapRect.parent is RectTransform parent)) return;
        if (mapBackground == null)
            mapBackground = minimap.transform.Find("Background") as RectTransform;
        if (mapBackground == null) return;

        Vector2 available = Vector2.Scale(parent.rect.size, originalAnchorMax - originalAnchorMin)
            + originalSizeDelta;
        Vector2Int size = minimap.GetSize();
        if (available.x <= 0f || available.y <= 0f || size.x <= 0 || size.y <= 0)
        {
            layoutReady = false;
            UpdateGraphicVisibility();
            return;
        }
        Vector2 anchor = originalAnchorMin + Vector2.Scale(originalAnchorMax - originalAnchorMin, originalPivot);
        Vector2 center = parent.rect.min + Vector2.Scale(parent.rect.size, anchor) + originalPosition
            + Vector2.Scale(Vector2.one * 0.5f - originalPivot, available);
        float scale = Mathf.Min(available.x / size.x, available.y / size.y);
        Vector2 fitted = new Vector2(size.x * scale, size.y * scale);
        Vector2 position = center - parent.rect.center;
        Vector2 half = Vector2.one * 0.5f;
        bool changed = !layoutReady || mapRect.sizeDelta != fitted || mapRect.anchoredPosition != position ||
            mapRect.anchorMin != half || mapRect.anchorMax != half ||
            mapBackground.anchorMin != half || mapBackground.anchorMax != half ||
            mapBackground.anchoredPosition != Vector2.zero || mapBackground.sizeDelta != (Vector2)size;
        mapRect.anchorMin = mapRect.anchorMax = half;
        mapRect.pivot = half;
        mapRect.anchoredPosition = position;
        mapRect.sizeDelta = fitted;
        // Icons are children of Background. Center it explicitly instead of
        // depending on the anchors left behind by Image.SetNativeSize().
        mapBackground.anchorMin = mapBackground.anchorMax = half;
        mapBackground.pivot = half;
        mapBackground.anchoredPosition = Vector2.zero;
        mapBackground.sizeDelta = size;
        mapBackground.localScale = Vector3.one * minimap.MapScale;
        layoutReady = true;
        if (changed)
        {
            minimap.LateUpdate();
            ConfigureGraphic();
        }
        UpdateGraphicVisibility();
    }

    private void LateUpdate()
    {
        if (minimap == null || mapData == null)
            ResolveReferences();

        if (graphic == null)
            EnsureGraphic();

        RefreshLayoutBeforeRender();

        if (graphic != null)
            ConfigureGraphic();
        UpdateGraphicVisibility();

        //RemoveLocalPlayerIcon();
    }

    private void ResolveReferences()
    {
        if (minimap == null)
            minimap = GetComponent<SimpleStaticMinimap>();

        if (mapData == null)
            mapData = FindObjectOfType<MapZoneMapData>(true);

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
        zoneArtwork = CreateLayer<MapZoneMinimapGraphic>("Forbidden zone artwork");
        zoneArtwork.transform.SetSiblingIndex(graphic.transform.GetSiblingIndex());
        mapFrame = CreateLayer<Image>("Minimap frame");
        mapFrame.sprite = LegsMinimapArt.Frame;
        mapFrame.raycastTarget = false;
    }

    private T CreateLayer<T>(string layerName) where T : Graphic
    {
        var layer = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
        var rect = layer.GetComponent<RectTransform>();
        rect.SetParent(graphic.transform.parent, false);
        rect.anchorMin = ((RectTransform)graphic.transform).anchorMin;
        rect.anchorMax = ((RectTransform)graphic.transform).anchorMax;
        rect.offsetMin = ((RectTransform)graphic.transform).offsetMin;
        rect.offsetMax = ((RectTransform)graphic.transform).offsetMax;
        return layer.GetComponent<T>();
    }

    private void ConfigureGraphic()
    {
        if (graphic == null || minimap == null || mapData == null)
            return;

        graphic.Configure(minimap, mapData, coordinateSpace: mapBackground);
        if (zoneArtwork != null)
            zoneArtwork.Configure(minimap, mapData, drawZoneArtwork: true, coordinateSpace: mapBackground);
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

        shouldShow &= layoutReady;
        if (graphic.enabled != shouldShow)
            graphic.enabled = shouldShow;
        if (zoneArtwork != null)
            zoneArtwork.enabled = shouldShow && LegsMinimapArt.Atlas != null;
        if (mapFrame != null)
            mapFrame.enabled = shouldShow && mapFrame.sprite != null;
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

}
