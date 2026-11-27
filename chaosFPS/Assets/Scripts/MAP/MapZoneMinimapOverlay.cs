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

    private void Awake()
    {
        ResolveReferences();
        EnsureGraphic();
        BindProgression();
        ConfigureGraphic();
    }

    private void Start()
    {
        ResolveReferences();
        EnsureGraphic();
        BindProgression();
        ConfigureGraphic();
    }

    private void LateUpdate()
    {
        if (minimap == null || mapData == null)
            ResolveReferences();

        if (graphic == null)
            EnsureGraphic();

        if (graphic != null)
            ConfigureGraphic();

        RemoveLocalPlayerIcon();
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

        if (localPlayerIcon == null && NetworkClient.localPlayer != null)
        {
            localPlayerIcon =
                NetworkClient.localPlayer.GetComponentInChildren<AbstractSpriteIcon>(true);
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

    private void RemoveLocalPlayerIcon()
    {
        if (minimap == null)
            return;

        // Network player가 늦게 생성되는 경우에도 로컬 아이콘을 찾아 제거함.
        if (localPlayerIcon == null && NetworkClient.localPlayer != null)
        {
            localPlayerIcon =
                NetworkClient.localPlayer.GetComponentInChildren<AbstractSpriteIcon>(true);
        }

        if (localPlayerIcon != null)
        {
            // 아이콘 컴포넌트나 플레이어 오브젝트는 비활성화하지 않고,
            // 이 미니맵에서만 해당 아이콘을 제거함.
            minimap.RemoveIcon(localPlayerIcon);
            return;
        }

        if (!warnedMissingIcon)
        {
            Debug.LogWarning(
                "[MapZoneMinimapOverlay] 로컬 플레이어의 AbstractSpriteIcon을 찾지 못했습니다. " +
                "Local Player Icon 참조를 확인하세요.",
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
