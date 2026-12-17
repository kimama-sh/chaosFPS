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
    private bool drawZoneArtwork;
    private RectTransform coordinateSpace;
    public override Texture mainTexture => drawZoneArtwork && LegsMinimapArt.Atlas != null
        ? LegsMinimapArt.Atlas : base.mainTexture;

    public void Configure(
        SimpleStaticMinimap minimap,
        MapZoneMapData mapData,
        bool drawZoneArtwork = false,
        RectTransform coordinateSpace = null)
    {
        this.minimap = minimap;
        this.mapData = mapData;
        this.coordinateSpace = coordinateSpace;
        if (this.drawZoneArtwork != drawZoneArtwork)
        {
            this.drawZoneArtwork = drawZoneArtwork;
            SetMaterialDirty();
        }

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
        if (drawZoneArtwork)
        {
            DrawZoneTiles(vertexHelper, rect, zoneTiles);
            return;
        }
        HashSet<Vector2Int> allMapTiles = new HashSet<Vector2Int>();

        foreach (MapZoneTile entry in zoneTiles)
            allMapTiles.Add(entry.Tile);

        // �� �ܺο� ����� �� ������ ã�´�.
        // �� ���� �� ��踸 �׷� ���� �����ѷ����� �� ������ ���� �����Ѵ�.
        HashSet<Vector2Int> exteriorEmptyTiles =
            FindExteriorEmptyTiles(allMapTiles);

        NetworkZoneProgression networkProgression =
            NetworkZoneProgression.Instance;

        // 금지 예정·활성 타일을 그린다.
        if (networkProgression != null && LegsMinimapArt.Atlas == null)
        {
            foreach (MapZoneTile entry in zoneTiles)
            {
                if (!MapZoneDefinition.IsBanEligible(entry.Zone))
                    continue;

                bool isActive = networkProgression.IsZoneActive(entry.Zone);
                bool isPreview = networkProgression.IsZonePreview(entry.Zone);

                Color tileColor;

                if (isActive)
                {
                    tileColor = new Color(
                        1f, 0.08f, 0.08f, 0.68f);
                }
                else if (isPreview)
                {
                    tileColor = new Color(
                        1f, 0.72f, 0.08f, 0.62f);
                }
                else
                {
                    continue;
                }

                Vector2[] corners =
                    GetTileLocalCorners(entry.Tile, rect);

                AddQuad(vertexHelper, corners, tileColor);
            }
        }

        // �� �ܺο� ����� �� ������ ���� �ܰ� ��踸 �׸���.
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

    private void DrawZoneTiles(VertexHelper mesh, Rect mapRect, IReadOnlyList<MapZoneTile> tiles)
    {
        var progression = NetworkZoneProgression.Instance;
        if (progression == null || LegsMinimapArt.Atlas == null)
            return;

        Rect preview = LegsMinimapArt.Uv(LegsMinimapArt.Preview);
        Rect active = LegsMinimapArt.Uv(LegsMinimapArt.Active);
        foreach (MapZoneTile tile in tiles)
        {
            if (!MapZoneDefinition.IsBanEligible(tile.Zone))
                continue;

            bool isActive = progression.IsZoneActive(tile.Zone);
            if (!isActive && !progression.IsZonePreview(tile.Zone))
                continue;

            AddQuad(mesh, GetTileLocalCorners(tile.Tile, mapRect),
                new Color(1f, 1f, 1f, isActive ? 0.62f : 0.36f), isActive ? active : preview);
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

        // ��ü �ʺ��� �� ĭ ���� �˻� ������ ����� �ٱ����� flood fill�Ѵ�.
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
            if (coordinateSpace != null)
            {
                // Use the same Background rect as MinimapTools' icon anchors,
                // then convert into this graphic's local space.
                Rect source = coordinateSpace.rect;
                Vector2 point = source.min + Vector2.Scale(normalized, source.size);
                localCorners[i] = rectTransform.InverseTransformPoint(coordinateSpace.TransformPoint(point));
            }
            else
            {
                localCorners[i] = new Vector2(
                    rect.xMin + normalized.x * rect.width,
                    rect.yMin + normalized.y * rect.height);
            }
        }

        return localCorners;
    }

    private static void AddQuad(
        VertexHelper vertexHelper,
        Vector2[] corners,
        Color quadColor, Rect? textureUv = null)
    {
        int firstVertex = vertexHelper.currentVertCount;

        Rect uv = textureUv ?? new Rect(0, 0, 1, 1);
        vertexHelper.AddVert(corners[0], quadColor, uv.min);
        vertexHelper.AddVert(corners[1], quadColor, new Vector2(uv.xMin, uv.yMax));
        vertexHelper.AddVert(corners[2], quadColor, uv.max);
        vertexHelper.AddVert(corners[3], quadColor, new Vector2(uv.xMax, uv.yMin));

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
