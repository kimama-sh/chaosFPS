using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct MapZoneTile
{
    [SerializeField] private Vector2Int tile;
    [SerializeField] private MapZoneId zone;

    public Vector2Int Tile => tile;
    public MapZoneId Zone => zone;

    public MapZoneTile(Vector2Int tile, MapZoneId zone)
    {
        this.tile = tile;
        this.zone = zone;
    }
}

[DisallowMultipleComponent]
public sealed class MapZoneMapData : MonoBehaviour
{
    [SerializeField, Min(0.01f)]
    private float tileSize = MapZoneDefinition.DefaultTileSize;

    [SerializeField]
    private List<MapZoneTile> zoneTiles = new List<MapZoneTile>();

    private Dictionary<Vector2Int, MapZoneId> zoneByTile;

    public float TileSize => tileSize;
    public IReadOnlyList<MapZoneTile> ZoneTiles => zoneTiles;

    private void Awake()
    {
        RebuildLookup();
    }

    private void OnValidate()
    {
        tileSize = Mathf.Max(0.01f, tileSize);
        RebuildLookup();
    }

    public void SetData(float newTileSize, List<MapZoneTile> newTiles)
    {
        tileSize = Mathf.Max(0.01f, newTileSize);
        zoneTiles = newTiles != null
            ? new List<MapZoneTile>(newTiles)
            : new List<MapZoneTile>();

        RebuildLookup();
    }

    public bool TryGetZoneAtTile(Vector2Int tile, out MapZoneId zone)
    {
        EnsureLookup();
        return zoneByTile.TryGetValue(tile, out zone);
    }

    public bool TryGetZoneAtWorldPosition(
        Vector3 worldPosition,
        out MapZoneId zone)
    {
        Vector3 localPosition = transform.InverseTransformPoint(worldPosition);

        Vector2Int tile = new Vector2Int(
            Mathf.FloorToInt(localPosition.x / tileSize + 0.5f),
            Mathf.FloorToInt(localPosition.z / tileSize + 0.5f));

        return TryGetZoneAtTile(tile, out zone);
    }

    public Vector3 GetTileLocalCenter(Vector2Int tile)
    {
        return new Vector3(tile.x * tileSize, 0f, tile.y * tileSize);
    }

    public Vector3[] GetTileWorldCorners(Vector2Int tile)
    {
        float half = tileSize * 0.5f;
        Vector3 center = GetTileLocalCenter(tile);

        return new[]
        {
            transform.TransformPoint(
                center + new Vector3(-half, 0f, -half)),
            transform.TransformPoint(
                center + new Vector3(-half, 0f, half)),
            transform.TransformPoint(
                center + new Vector3(half, 0f, half)),
            transform.TransformPoint(
                center + new Vector3(half, 0f, -half))
        };
    }

    private void EnsureLookup()
    {
        if (zoneByTile == null)
            RebuildLookup();
    }

    private void RebuildLookup()
    {
        zoneByTile = new Dictionary<Vector2Int, MapZoneId>();

        if (zoneTiles == null)
            return;

        foreach (MapZoneTile entry in zoneTiles)
            zoneByTile[entry.Tile] = entry.Zone;
    }
}