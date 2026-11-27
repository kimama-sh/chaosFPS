using UnityEngine;
using UnityEngine.UI;

public sealed class PartDirectionHud : Graphic
{
    private static readonly Color32 BodyColor = new Color32(255, 145, 45, 255);
    private static readonly Color32 LegsColor = new Color32(66, 167, 255, 255);

    private PartRotationController rotation;
    private Vector4 displayed;

    public static GameObject Create(PartRotationController rotation)
    {
        var root = new GameObject(
            "Part Direction HUD",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler)
        );

        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(
            root,
            rotation.gameObject.scene
        );

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var hud = new GameObject(
            "Direction Triangles",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(PartDirectionHud)
        ).GetComponent<PartDirectionHud>();

        hud.transform.SetParent(root.transform, false);
        hud.rectTransform.anchorMin = Vector2.zero;
        hud.rectTransform.anchorMax = Vector2.one;
        hud.rectTransform.offsetMin = Vector2.zero;
        hud.rectTransform.offsetMax = Vector2.zero;
        hud.rotation = rotation;
        hud.raycastTarget = false;

        var outline = hud.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(12, 16, 24, 255);
        outline.effectDistance = new Vector2(2f, 2f);
        outline.useGraphicAlpha = true;

        return root;
    }

    private void LateUpdate()
    {
        Vector4 next = Vector4.zero;

        if (rotation != null &&
            rotation.isActiveAndEnabled &&
            rotation.legMovement != null)
        {
            float body = rotation.BodyRelativeToHead / 180f;
            float legs = rotation.LegsRelativeToHead / 180f;

            Vector4 target = new Vector4(
                Mathf.Max(0f, -body),
                Mathf.Max(0f, body),
                Mathf.Max(0f, -legs),
                Mathf.Max(0f, legs)
            );

            // 각 방향의 삼각형을 개별적으로 보간한다.
            // 방향이 정반대로 바뀌는 경우 기존 삼각형이 줄면서
            // 반대쪽 삼각형이 커진다.
            float blend = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            next = Vector4.Lerp(displayed, target, blend);

            if ((next - target).sqrMagnitude < 0.00000001f)
                next = target;
        }

        if (!displayed.Equals(next))
        {
            displayed = next;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();

        Rect bounds = rectTransform.rect;
        float rowOffset = Mathf.Min(46f, bounds.height * 0.15f);

        AddTriangle(
            mesh, bounds, bounds.center.y + rowOffset,
            -1f, displayed.x, BodyColor
        );

        AddTriangle(
            mesh, bounds, bounds.center.y + rowOffset,
            1f, displayed.y, BodyColor
        );

        AddTriangle(
            mesh, bounds, bounds.center.y - rowOffset,
            -1f, displayed.z, LegsColor
        );

        AddTriangle(
            mesh, bounds, bounds.center.y - rowOffset,
            1f, displayed.w, LegsColor
        );
    }

    private static void AddTriangle(
        VertexHelper mesh,
        Rect bounds,
        float y,
        float direction,
        float amount,
        Color32 tint)
    {
        if (amount <= 0.0001f)
            return;

        float maxSize = Mathf.Min(
            88f,
            Mathf.Min(bounds.width * 0.14f, bounds.height * 0.25f)
        );

        float size = maxSize * Mathf.Sqrt(amount);
        float inset = Mathf.Min(36f, bounds.width * 0.04f);
        float tip = direction < 0f
            ? bounds.xMin + inset
            : bounds.xMax - inset;
        float back = tip - direction * size;
        float halfHeight = size * 0.42f;

        tint.a = (byte)Mathf.RoundToInt(
            255f * Mathf.Clamp01(amount * 12f)
        );

        int first = mesh.currentVertCount;

        mesh.AddVert(new Vector3(tip, y), tint, Vector2.zero);
        mesh.AddVert(
            new Vector3(back, y + halfHeight),
            tint,
            Vector2.zero
        );
        mesh.AddVert(
            new Vector3(back, y - halfHeight),
            tint,
            Vector2.zero
        );

        if (direction < 0f)
            mesh.AddTriangle(first, first + 1, first + 2);
        else
            mesh.AddTriangle(first, first + 2, first + 1);
    }
}
