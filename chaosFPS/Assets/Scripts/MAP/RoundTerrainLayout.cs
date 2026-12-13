using System.Collections.Generic;
using UnityEngine;

public enum RoundTerrainType
{
    Normal,
    Mud,
    Ice,
    Sand
}

public sealed class RoundTerrainLayout : MonoBehaviour
{
    [SerializeField] private MapZoneMapData mapData;
    [SerializeField] private Material mudMaterial;
    [SerializeField] private Material iceMaterial;
    [SerializeField] private Material sandMaterial;

    private readonly Dictionary<MapZoneId, RoundTerrainType> terrainByZone = new();

    private Transform terrainVisuals;

    public void RandomizeForOfflineRound()
    {
        ApplySeed(Random.Range(1, int.MaxValue));

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
            Debug.Log($"[Terrain] {zone}: {GetTerrain(zone)}", this);
    }

    public void ApplySeed(int seed)
    {
        var random = new System.Random(seed);
        terrainByZone.Clear();

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
            terrainByZone[zone] = (RoundTerrainType)random.Next(4);

        RefreshTerrainVisuals();
    }

    public RoundTerrainType GetTerrain(MapZoneId zone)
    {
        return terrainByZone.TryGetValue(zone, out var terrain)
            ? terrain
            : RoundTerrainType.Normal;
    }

    public RoundTerrainType GetTerrainAtPosition(Vector3 worldPosition)
    {
        if (mapData != null &&
            mapData.TryGetZoneAtWorldPosition(worldPosition, out MapZoneId zone))
        {
            return GetTerrain(zone);
        }

        return RoundTerrainType.Normal;
    }

    private void RefreshTerrainVisuals()
    {
        // 지난 라운드의 색 표시를 먼저 숨기고 제거해요.
        if (terrainVisuals != null)
        {
            terrainVisuals.gameObject.SetActive(false);
            Destroy(terrainVisuals.gameObject);
            terrainVisuals = null;
        }

        if (mapData == null)
            return;

        int visualLayer = LayerMask.NameToLayer("RemoteCharacter");
        if (visualLayer < 0)
        {
            Debug.LogWarning("[Terrain] RemoteCharacter 레이어를 찾을 수 없어요.", this);
            return;
        }

        terrainVisuals = new GameObject("Round Terrain Visuals").transform;
        terrainVisuals.SetParent(mapData.transform, false);

        foreach (MapZoneTile tile in mapData.ZoneTiles)
        {
            RoundTerrainType terrain = GetTerrain(tile.Zone);
            if (terrain == RoundTerrainType.Normal)
                continue;

            Material material = terrain switch
            {
                RoundTerrainType.Mud => mudMaterial,
                RoundTerrainType.Ice => iceMaterial,
                RoundTerrainType.Sand => sandMaterial,
                _ => null
            };

            if (material == null)
                continue;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"{tile.Zone} {terrain}";
            quad.layer = visualLayer;

            Collider collider = quad.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            Transform tileVisual = quad.transform;
            tileVisual.SetParent(terrainVisuals, false);
            tileVisual.localPosition =
                mapData.GetTileLocalCenter(tile.Tile) + Vector3.up * 0.01f;
            tileVisual.localRotation = Quaternion.Euler(90f, 0f, 0f);
            tileVisual.localScale = new Vector3(mapData.TileSize, mapData.TileSize, 1f);

            quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    private void OnDestroy()
    {
        if (terrainVisuals != null)
            Destroy(terrainVisuals.gameObject);
    }
}