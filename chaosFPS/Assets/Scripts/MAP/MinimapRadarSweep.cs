using nickmaltbie.MinimapTools.Icon;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;
using UnityEngine.UI;
using Mirror;
using ChaosFPS.Networking;

[RequireComponent(typeof(Image))]
public sealed class MinimapRadarSweep : MonoBehaviour
{
    [SerializeField] private SimpleStaticMinimap minimap;
    [SerializeField] private AbstractSpriteIcon playerIcon;
    [SerializeField, Min(1f)] private float radius = 140f;
    [SerializeField, Min(0.1f)] private float secondsPerTurn = 3f;

    [Header("Footprint Detection")]
    [SerializeField] private FootstepHistory ownFootprints;
    [SerializeField] private FootstepHistory enemyFootprints;
    [SerializeField] private bool showOwnFootprintsForTest = true;
    [SerializeField] private Sprite testFootprintSprite;

    private RectTransform radar;
    private Image radarImage;
    private RectTransform mapBackground;
    private Texture2D texture;
    private Sprite sprite;
    private int tweenId = -1;

    private void Start()
    {
        if (minimap == null || playerIcon == null)
            return;

        mapBackground = minimap.transform.Find("Background") as RectTransform;
        if (mapBackground == null)
            return;

        radarImage = GetComponent<Image>();
        radar = radarImage.rectTransform;
        radar.SetAsLastSibling();
        radar.anchorMin = radar.anchorMax = new Vector2(0.5f, 0.5f);
        radar.pivot = new Vector2(0.5f, 0.5f);
        radar.sizeDelta = Vector2.one * (radius * 2f);

        const int size = 256;
        texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        var pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float angle = Mathf.Repeat(
                    Mathf.Atan2(-dx, dy) * Mathf.Rad2Deg, 360f);

                if (dx * dx + dy * dy >= half * half || angle > 42f)
                    continue;

                float distance = Mathf.Sqrt(dx * dx + dy * dy) / half;
                float scanLine = 0.56f * Mathf.Exp(-angle / 1.4f);
                float trail = 0.13f * Mathf.Pow(1f - angle / 42f, 2f);
                float edgeFade = 1f - Mathf.SmoothStep(
                    0f, 1f, Mathf.InverseLerp(0.76f, 1f, distance));

                byte alpha = (byte)Mathf.RoundToInt(
                    255f * (scanLine + trail) * edgeFade);

                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        sprite = Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f));

        radarImage.sprite = sprite;
        radarImage.raycastTarget = false;

        LateUpdate();
        StartSweep();
    }

    private void OnEnable()
    {
        if (radar != null)
            StartSweep();
    }

    private void OnDisable()
    {
        if (tweenId == -1)
            return;

        LeanTween.cancel(tweenId);
        tweenId = -1;
    }

    private void OnDestroy()
    {
        Destroy(sprite);
        Destroy(texture);
    }

    private void LateUpdate()
    {
        if (radar == null || mapBackground == null || playerIcon == null)
            return;

        var local = NetworkClient.localPlayer;
        bool isTeamB = local != null &&
            local.TryGetComponent<NetworkPlayerRoleState>(out var player) && player.Team == ChaosTeam.TeamB;
        radarImage.color = isTeamB
            ? ChaosFPS.Body.BodyEquipmentHud.TeamBAccentColor
            : new Color32(100, 220, 221, 255);

        Vector2 uv = minimap.GetMinimapPosition(playerIcon.GetWorldSpace());
        Rect bounds = mapBackground.rect;
        Vector2 point = bounds.min + Vector2.Scale(uv, bounds.size);

        radar.position = mapBackground.TransformPoint(point);
    }

    private void StartSweep()
    {
        tweenId = LeanTween.value(gameObject, angle =>
        {
            FootstepHistory source = ResolveFootprintSource();

            if (source != null)
            {
                for (int i = source.Footprints.Count - 1; i >= 0; i--)
                {
                    Vector3 position =
                        source.Footprints[i].position;

                    Vector2 uv =
                        minimap.GetMinimapPosition(position);

                    Rect mapRect = mapBackground.rect;

                    Vector2 mapPoint =
                        mapRect.min +
                        Vector2.Scale(uv, mapRect.size);

                    Vector3 worldPoint =
                        mapBackground.TransformPoint(mapPoint);

                    Vector2 offset =
                        radar.InverseTransformPoint(worldPoint);

                    float angleToPoint = Mathf.Repeat(
                        Mathf.Atan2(offset.x, offset.y)
                        * Mathf.Rad2Deg,
                        360f
                    );

                    float sweptAngle = Mathf.Repeat(
                        radar.localEulerAngles.z - angle,
                        360f
                    );

                    // 레이더 범위 및 탐지 각도 확인
                    if (offset.sqrMagnitude > 0.01f &&
                        offset.sqrMagnitude <= radius * radius &&
                        angleToPoint <= sweptAngle)
                    {
                        ShowTestFootprint(mapPoint);

                        // 이미 탐지된 발자국 제거
                        source.ConsumeAt(i);
                    }
                }
            }

            radar.localRotation =
                Quaternion.Euler(0f, 0f, angle);

        }, 0f, -360f, secondsPerTurn)
        .setEaseLinear()
        .setLoopClamp()
        .id;
    }

    private void ShowTestFootprint(Vector2 mapPoint)
    {
        Sprite artwork = LegsMinimapArt.Footprint;
        Sprite markerSprite = artwork != null ? artwork : testFootprintSprite;
        if (markerSprite == null)
            return;

        var marker = new GameObject("Test Footprint", typeof(Image));
        var image = marker.GetComponent<Image>();
        var rect = image.rectTransform;

        rect.SetParent(mapBackground, false);
        rect.anchorMin = rect.anchorMax = mapBackground.pivot;
        rect.anchoredPosition = mapPoint;
        rect.sizeDelta = new Vector2(18f, 18f);

        image.sprite = markerSprite;
        image.preserveAspect = true;
        image.color = artwork != null ? Color.white : (Color)new Color32(255, 218, 110, 255);
        image.raycastTarget = false;

        LeanTween.value(marker, alpha =>
        {
            Color tint = image.color;
            tint.a = alpha;
            image.color = tint;

        }, 1f, 0f, 1.5f)
        .setOnComplete(() => Destroy(marker));
    }

    private FootstepHistory ResolveFootprintSource()
    {
        if (!NetworkClient.active)
        {
            return showOwnFootprintsForTest
                ? ownFootprints
                : enemyFootprints;
        }

        if (NetworkClient.localPlayer == null ||
            !NetworkClient.localPlayer.TryGetComponent(
                out NetworkPlayerRoleState player))
            return null;

        if (player.Role != PlayerRole.Legs ||
            !player.IsMatchStarted ||
            !MatchRoundController.LocalRoundActive)
            return null;

        ChaosTeam enemyTeam;

        if (player.Team == ChaosTeam.TeamA)
            enemyTeam = ChaosTeam.TeamB;
        else if (player.Team == ChaosTeam.TeamB)
            enemyTeam = ChaosTeam.TeamA;
        else
            return null;

        TeamCharacterNetworkController enemy =
            TeamCharacterNetworkController.FindClientTeam(
                enemyTeam
            );

        if (enemy == null)
            return null;

        return enemy.GetComponent<FootstepHistory>();
    }
}
