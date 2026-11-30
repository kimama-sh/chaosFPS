using System.Collections.Generic;
using nickmaltbie.MinimapTools.Minimap.Simple;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MapZoneMinimapGraphic : MaskableGraphic
{
    [SerializeField, Min(0.5f)] private float borderThickness = 4.5f;
    [SerializeField] private Color borderColor = new Color32(144, 173, 183, 255);

    private static readonly Vector2Int[] FloodDirections =
    {
        Vector2Int.left,
        Vector2Int.right,
        Vector2Int.up,
        Vector2Int.down
    };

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

        // 맵 외부와 연결된 빈 공간을 찾는다.
        // 이 공간 쪽 경계만 그려 내부 벽·둘러싸인 빈 공간의 선을 제외한다.
        HashSet<Vector2Int> exteriorEmptyTiles =
            FindExteriorEmptyTiles(allMapTiles);

        // 금지 예정·활성 타일을 그린다.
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

                // 중앙 구역은 최종 전투 구역이므로 표시하지 않는다.
                if (!MapZoneDefinition.IsBanEligible(entry.Zone))
                    continue;

                Vector2[] corners = GetTileLocalCorners(entry.Tile, rect);
                AddQuad(vertexHelper, corners, tileColor);
            }
        }

        // 맵 외부와 연결된 빈 공간에 접한 외곽 경계만 그린다.
        foreach (MapZoneTile entry in zoneTiles)
        {
            Vector2Int tile = entry.Tile;
            Vector2[] corners = GetTileLocalCorners(tile, rect);
            Vector2 tileCenter =
                (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;

            Vector2Int leftTile = tile + Vector2Int.left;
            if (!allMapTiles.Contains(leftTile) &&
                exteriorEmptyTiles.Contains(leftTile))
            {
                AddBorderSegment(
                    vertexHelper, corners[0], corners[1], tileCenter);
            }

            Vector2Int upperTile = tile + Vector2Int.up;
            if (!allMapTiles.Contains(upperTile) &&
                exteriorEmptyTiles.Contains(upperTile))
            {
                AddBorderSegment(
                    vertexHelper, corners[1], corners[2], tileCenter);
            }

            Vector2Int rightTile = tile + Vector2Int.right;
            if (!allMapTiles.Contains(rightTile) &&
                exteriorEmptyTiles.Contains(rightTile))
            {
                AddBorderSegment(
                    vertexHelper, corners[2], corners[3], tileCenter);
            }

            Vector2Int lowerTile = tile + Vector2Int.down;
            if (!allMapTiles.Contains(lowerTile) &&
                exteriorEmptyTiles.Contains(lowerTile))
            {
                AddBorderSegment(
                    vertexHelper, corners[3], corners[0], tileCenter);
            }
        }
    }

    private static HashSet<Vector2Int> FindExteriorEmptyTiles(
        HashSet<Vector2Int> mapTiles)
    {
        HashSet<Vector2Int> exterior = new HashSet<Vector2Int>();

        if (mapTiles == null || mapTiles.Count == 0)
            return exterior;

        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int minY = int.MaxValue;
        int maxY = int.MinValue;

        foreach (Vector2Int tile in mapTiles)
        {
            if (tile.x < minX)
                minX = tile.x;
            if (tile.x > maxX)
                maxX = tile.x;
            if (tile.y < minY)
                minY = tile.y;
            if (tile.y > maxY)
                maxY = tile.y;
        }

        // 전체 맵보다 한 칸 넓은 검색 영역을 만들어 바깥에서 flood fill한다.
        int searchMinX = minX - 1;
        int searchMaxX = maxX + 1;
        int searchMinY = minY - 1;
        int searchMaxY = maxY + 1;

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        Vector2Int start = new Vector2Int(searchMinX, searchMinY);

        if (mapTiles.Contains(start))
            return exterior;

        exterior.Add(start);
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();

            foreach (Vector2Int direction in FloodDirections)
            {
                Vector2Int next = current + direction;

                if (next.x < searchMinX ||
                    next.x > searchMaxX ||
                    next.y < searchMinY ||
                    next.y > searchMaxY)
                {
                    continue;
                }

                if (mapTiles.Contains(next) || !exterior.Add(next))
                    continue;

                queue.Enqueue(next);
            }
        }

        return exterior;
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