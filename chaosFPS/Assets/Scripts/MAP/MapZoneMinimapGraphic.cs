using System.Collections.Generic;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MapZoneMinimapGraphic : MaskableGraphic
{
    [SerializeField, Min(0.5f)] private float borderThickness = 3.5f;
    [SerializeField] private Color borderColor = Color.black;

    private SimpleStaticMinimap minimap;
    private MapZoneMapData mapData;
    private MapZoneProgressionTest progression;

    public void Configure(
        SimpleStaticMinimap minimap,
        MapZoneMapData mapData,
        MapZoneProgressionTest progression)
    {
        this.minimap = minimap;
        this.mapData = mapData;
        this.progression = progression;

        raycastTarget = false;
        maskable = true;
        color = Color.white;

        SetVerticesDirty();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
        maskable = true;
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();

        if (minimap == null ||
            mapData == null ||
            rectTransform == null)
        {
            return;
        }

        Rect rect = rectTransform.rect;
        IReadOnlyList<MapZoneTile> zoneTiles = mapData.ZoneTiles;
        HashSet<Vector2Int> allMapTiles = new HashSet<Vector2Int>();

        foreach (MapZoneTile entry in zoneTiles)
            allMapTiles.Add(entry.Tile);

        // 금지 예정·활성 타일을 그림.
        if (progression != null)
        {
            foreach (MapZoneTile entry in zoneTiles)
            {
                Color tileColor;

                if (progression.IsZoneActive(entry.Zone))
                {
                    tileColor = new Color(1f, 0.08f, 0.08f, 0.68f);
                }
                else if (progression.IsZonePreview(entry.Zone))
                {
                    tileColor = new Color(1f, 0.72f, 0.08f, 0.62f);
                }
                else
                {
                    continue;
                }

                // 중앙 구역은 최종 전투 구역이므로 표시하지 않음.
                if (!MapZoneDefinition.IsBanEligible(entry.Zone))
                    continue;

                Vector2[] corners = GetTileLocalCorners(entry.Tile, rect);
                AddQuad(vertexHelper, corners, tileColor);
            }
        }

        // 타일 데이터의 바깥쪽 노출 면만 연결해 전체 맵 외곽선을 그림.
        foreach (MapZoneTile entry in zoneTiles)
        {
            Vector2[] corners = GetTileLocalCorners(entry.Tile, rect);
            Vector2 tileCenter = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;

            if (!allMapTiles.Contains(entry.Tile + Vector2Int.left))
                AddBorderSegment(vertexHelper, corners[0], corners[1], tileCenter);

            if (!allMapTiles.Contains(entry.Tile + Vector2Int.up))
                AddBorderSegment(vertexHelper, corners[1], corners[2], tileCenter);

            if (!allMapTiles.Contains(entry.Tile + Vector2Int.right))
                AddBorderSegment(vertexHelper, corners[2], corners[3], tileCenter);

            if (!allMapTiles.Contains(entry.Tile + Vector2Int.down))
                AddBorderSegment(vertexHelper, corners[3], corners[0], tileCenter);
        }
    }

    private Vector2[] GetTileLocalCorners(Vector2Int tile, Rect rect)
    {
        Vector3[] worldCorners = mapData.GetTileWorldCorners(tile);
        Vector2[] localCorners = new Vector2[worldCorners.Length];

        for (int i = 0; i < worldCorners.Length; i++)
        {
            Vector2 normalized = minimap.GetMinimapPosition(worldCorners[i]);
            localCorners[i] = new Vector2(
                rect.xMin + normalized.x * rect.width,
                rect.yMin + normalized.y * rect.height);
        }

        return localCorners;
    }

    private static void AddQuad(
        VertexHelper vertexHelper,
        Vector2[] corners,
        Color quadColor)
    {
        int firstVertex = vertexHelper.currentVertCount;

        vertexHelper.AddVert(corners[0], quadColor, Vector2.zero);
        vertexHelper.AddVert(corners[1], quadColor, Vector2.up);
        vertexHelper.AddVert(corners[2], quadColor, Vector2.one);
        vertexHelper.AddVert(corners[3], quadColor, Vector2.right);

        vertexHelper.AddTriangle(firstVertex, firstVertex + 1, firstVertex + 2);
        vertexHelper.AddTriangle(firstVertex, firstVertex + 2, firstVertex + 3);
    }

    private void AddBorderSegment(
        VertexHelper vertexHelper,
        Vector2 start,
        Vector2 end,
        Vector2 tileCenter)
    {
        Vector2 inward = (tileCenter - (start + end) * 0.5f).normalized;
        Vector2 inset = inward * (borderThickness * 0.5f);
        start += inset;
        end += inset;

        Vector2 direction = end - start;
        if (direction.sqrMagnitude < 0.000001f)
            return;

        Vector2 normal = new Vector2(-direction.y, direction.x).normalized *
                         (borderThickness * 0.5f);

        int firstVertex = vertexHelper.currentVertCount;
        vertexHelper.AddVert(start - normal, borderColor, Vector2.zero);
        vertexHelper.AddVert(start + normal, borderColor, Vector2.up);
        vertexHelper.AddVert(end + normal, borderColor, Vector2.one);
        vertexHelper.AddVert(end - normal, borderColor, Vector2.right);

        vertexHelper.AddTriangle(firstVertex, firstVertex + 1, firstVertex + 2);
        vertexHelper.AddTriangle(firstVertex, firstVertex + 2, firstVertex + 3);
    }
}
