using UnityEngine;

public enum MapZoneId
{
    NorthWestSpawn,
    NorthEastSpawn,
    SouthWestSpawn,
    SouthEastSpawn,

    NorthT,
    WestT,
    EastT,
    SouthT,

    Center
}

public static class MapZoneDefinition
{
    public const float DefaultTileSize = 4f;

    private static readonly MapZoneId[] allZones =
    {
        MapZoneId.NorthWestSpawn,
        MapZoneId.NorthEastSpawn,
        MapZoneId.SouthWestSpawn,
        MapZoneId.SouthEastSpawn,
        MapZoneId.NorthT,
        MapZoneId.WestT,
        MapZoneId.EastT,
        MapZoneId.SouthT,
        MapZoneId.Center
    };

    public static MapZoneId[] AllZones => (MapZoneId[])allZones.Clone();

    public static bool TryGetZoneId(Vector2Int tile, out MapZoneId zone)
    {
        // 중앙 전투 구역
        if (IsInside(tile, -2, 2, -2, 2))
        {
            zone = MapZoneId.Center;
            return true;
        }

        // 스폰 방은 통로보다 먼저 판정함.
        if (IsInside(tile, -6, -4, 4, 5))
        {
            zone = MapZoneId.NorthWestSpawn;
            return true;
        }

        if (IsInside(tile, 4, 6, 4, 5))
        {
            zone = MapZoneId.NorthEastSpawn;
            return true;
        }

        if (IsInside(tile, -6, -4, -5, -4))
        {
            zone = MapZoneId.SouthWestSpawn;
            return true;
        }

        if (IsInside(tile, 4, 6, -5, -4))
        {
            zone = MapZoneId.SouthEastSpawn;
            return true;
        }

        // 북쪽 T: 상단 가로 통로 + 중앙으로 내려오는 세로 가지.
        if ((tile.y == 5 && tile.x >= -3 && tile.x <= 3) ||
            (tile.x == 0 && tile.y >= 3 && tile.y <= 4))
        {
            zone = MapZoneId.NorthT;
            return true;
        }

        // 서쪽 T: 왼쪽 세로 통로 + 중앙으로 들어가는 가로 가지.
        if ((tile.x == -5 && tile.y >= -3 && tile.y <= 3) ||
            (tile.y == 0 && tile.x >= -4 && tile.x <= -3))
        {
            zone = MapZoneId.WestT;
            return true;
        }

        // 동쪽 T: 오른쪽 세로 통로 + 중앙으로 들어가는 가로 가지.
        if ((tile.x == 5 && tile.y >= -3 && tile.y <= 3) ||
            (tile.y == 0 && tile.x >= 3 && tile.x <= 4))
        {
            zone = MapZoneId.EastT;
            return true;
        }

        // 남쪽 T: 하단 가로 통로 + 중앙에서 내려오는 세로 가지.
        if ((tile.y == -5 && tile.x >= -3 && tile.x <= 3) ||
            (tile.x == 0 && tile.y >= -4 && tile.y <= -3))
        {
            zone = MapZoneId.SouthT;
            return true;
        }

        zone = default;
        return false;
    }

    public static bool IsSpawnZone(MapZoneId zone)
    {
        return zone == MapZoneId.NorthWestSpawn ||
               zone == MapZoneId.NorthEastSpawn ||
               zone == MapZoneId.SouthWestSpawn ||
               zone == MapZoneId.SouthEastSpawn;
    }

    public static bool IsBanEligible(MapZoneId zone)
    {
        return zone != MapZoneId.Center;
    }

    public static Color GetColor(MapZoneId zone)
    {
        switch (zone)
        {
            case MapZoneId.NorthWestSpawn:
                return new Color32(80, 235, 180, 255);

            case MapZoneId.NorthEastSpawn:
                return new Color32(80, 190, 255, 255);

            case MapZoneId.SouthWestSpawn:
                return new Color32(255, 205, 90, 255);

            case MapZoneId.SouthEastSpawn:
                return new Color32(255, 125, 125, 255);

            case MapZoneId.NorthT:
                return new Color32(70, 135, 255, 255);

            case MapZoneId.WestT:
                return new Color32(235, 75, 75, 255);

            case MapZoneId.EastT:
                return new Color32(255, 220, 70, 255);

            case MapZoneId.SouthT:
                return new Color32(80, 205, 90, 255);

            default:
                return new Color32(225, 235, 255, 255);
        }
    }

    public static string GetDisplayName(MapZoneId zone)
    {
        switch (zone)
        {
            case MapZoneId.NorthWestSpawn: return "북서 스폰 방";
            case MapZoneId.NorthEastSpawn: return "북동 스폰 방";
            case MapZoneId.SouthWestSpawn: return "남서 스폰 방";
            case MapZoneId.SouthEastSpawn: return "남동 스폰 방";
            case MapZoneId.NorthT: return "북쪽 T 통로";
            case MapZoneId.WestT: return "서쪽 T 통로";
            case MapZoneId.EastT: return "동쪽 T 통로";
            case MapZoneId.SouthT: return "남쪽 T 통로";
            default: return "중앙 전투 구역";
        }
    }

    private static bool IsInside(
        Vector2Int tile,
        int minX,
        int maxX,
        int minZ,
        int maxZ)
    {
        return tile.x >= minX &&
               tile.x <= maxX &&
               tile.y >= minZ &&
               tile.y <= maxZ;
    }
}
