using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public static class MapGenerator
{
    private const string AssetPath = "Assets/ThirdParty/Quaternius/FBX (Unity)";
    private const float TileSize = 4f;
    private const float WallThickness = 0.6f;
    private const float OriginalWallThickness = 0.208f;

    private static Transform root;
    private static Transform floors;
    private static Transform walls;
    private static Transform covers;
    private static Transform props;
    private static Transform spawns;
    private static Transform portals;

    private static readonly Dictionary<string, GameObject> models =
        new Dictionary<string, GameObject>();

    private static readonly HashSet<Vector2Int> tiles =
        new HashSet<Vector2Int>();

    [MenuItem("FPS Tools/Generate FPS Map")]
    public static void GenerateMap()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Exit Play Mode first.");
            return;
        }

        LoadModels();

        string[] required =
        {
            "Platform_Metal",
            "Platform_3Plates",
            "Platform_X",
            "WallBand_Straight",
            "Prop_Crate3",
            "Prop_Crate4",
            "Prop_Computer",
            "Platform_Round1"
        };

        foreach (string modelName in required)
        {
            if (!models.ContainsKey(modelName))
            {
                Debug.LogError("Missing model: " + modelName);
                return;
            }
        }

        GameObject oldMap = GameObject.Find("GeneratedMap");
        if (oldMap != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Generate Map",
                "Replace the existing GeneratedMap?",
                "Replace",
                "Cancel");

            if (!replace)
                return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate FPS Map");

        if (oldMap != null)
            Undo.DestroyObjectImmediate(oldMap);

        root = CreateGroup("GeneratedMap", null);
        floors = CreateGroup("Floors", root);
        walls = CreateGroup("Walls", root);
        covers = CreateGroup("CoverWalls", root);
        props = CreateGroup("Obstacles", root);
        spawns = CreateGroup("SpawnPoints", root);
        portals = CreateGroup("WarpPortals", root);

        BuildLayout();
        BuildZoneMapData();
        BuildFloors();
        BuildWalls();
        BuildCoverWalls();
        BuildRooms();
        BuildCenter();
        BuildSafeZone();
        BuildZoneBoundaries();

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);

        Selection.activeGameObject = root.gameObject;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.FrameSelected();

        Debug.Log(
            "FPS map generated!\n" +
            "Floor tiles: " + tiles.Count + "\n" +
            "Spawn points: 4\n" +
            "Warp portals: 5\n" +
            "Shared zones: 9");
    }

    private static void LoadModels()
    {
        models.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { AssetPath });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model != null)
                models[model.name] = model;
        }
    }

    private static void BuildLayout()
    {
        tiles.Clear();

        // Four corner spawn rooms: each 3 x 2 tiles.
        AddRoom(-5, -5, 1, 0, 1);
        AddRoom(5, -5, 1, 0, 1);
        AddRoom(-5, 5, 1, 1, 0);
        AddRoom(5, 5, 1, 1, 0);

        // Central room: 5 x 5 tiles.
        AddRoom(0, 0, 2, 2, 2);

        // Outer corridors and central connections.
        for (int i = -5; i <= 5; i++)
        {
            tiles.Add(new Vector2Int(i, -5));
            tiles.Add(new Vector2Int(i, 5));
            tiles.Add(new Vector2Int(-5, i));
            tiles.Add(new Vector2Int(5, i));
            tiles.Add(new Vector2Int(i, 0));
            tiles.Add(new Vector2Int(0, i));
        }
    }

    private static void BuildZoneMapData()
    {
        List<MapZoneTile> zoneTiles = new List<MapZoneTile>();

        foreach (Vector2Int tile in tiles)
        {
            if (!MapZoneDefinition.TryGetZoneId(tile, out MapZoneId zone))
            {
                Debug.LogError(
                    $"Map tile {tile} has no MapZoneId. " +
                    "Update MapZoneDefinition to cover every generated tile.");
                continue;
            }

            zoneTiles.Add(new MapZoneTile(tile, zone));
        }

        MapZoneMapData mapData =
            Undo.AddComponent<MapZoneMapData>(root.gameObject);

        mapData.SetData(TileSize, zoneTiles);
        EditorUtility.SetDirty(mapData);
    }

    private static void AddRoom(
        int cx,
        int cz,
        int halfWidth,
        int south,
        int north)
    {
        for (int x = cx - halfWidth; x <= cx + halfWidth; x++)
        {
            for (int z = cz - south; z <= cz + north; z++)
                tiles.Add(new Vector2Int(x, z));
        }
    }

    private static bool IsCenterRoom(Vector2Int tile)
    {
        return Mathf.Abs(tile.x) <= 2 &&
               Mathf.Abs(tile.y) <= 2;
    }

    private static bool IsOuterRoom(Vector2Int tile)
    {
        return Mathf.Abs(tile.x) >= 4 &&
               Mathf.Abs(tile.y) >= 4;
    }

    private static Vector3 TilePosition(Vector2Int tile)
    {
        return new Vector3(tile.x * TileSize, 0f, tile.y * TileSize);
    }

    private static void BuildFloors()
    {
        foreach (Vector2Int tile in tiles)
        {
            string modelName = "Platform_Metal";

            if (IsCenterRoom(tile))
                modelName = "Platform_X";
            else if (IsOuterRoom(tile))
                modelName = "Platform_3Plates";

            Vector3 position = TilePosition(tile);
            GameObject floor = PlaceModel(
                modelName,
                floors,
                position,
                0f,
                Vector3.one);

            AddWorldBox(
                floor.transform,
                position + Vector3.down * 0.1f,
                new Vector3(TileSize, 0.2f, TileSize));
        }
    }

    private static void BuildWalls()
    {
        Vector2Int[] directions =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        foreach (Vector2Int tile in tiles)
        {
            foreach (Vector2Int dir in directions)
            {
                if (tiles.Contains(tile + dir))
                    continue;

                Vector3 normal = new Vector3(dir.x, 0f, dir.y);
                Vector3 position =
                    TilePosition(tile) + normal * (TileSize * 0.5f);

                float rotation =
                    dir == Vector2Int.right ? 0f :
                    dir == Vector2Int.left ? 180f :
                    dir == Vector2Int.up ? -90f : 90f;

                CreateWall(position, rotation, TileSize, walls);
            }
        }
    }

    private static void CreateWall(
        Vector3 position,
        float rotation,
        float length,
        Transform parent)
    {
        Quaternion rot = Quaternion.Euler(0f, rotation, 0f);
        Transform wallRoot = CreateGroup("SolidWall", parent);
        wallRoot.position = position;
        wallRoot.rotation = rot;

        float coreThickness = WallThickness * 0.66f;
        float panelThickness =
            (WallThickness - coreThickness) / 2f + 0.01f;
        float panelOffset =
            WallThickness / 2f - panelThickness / 2f;
        float extraLength = parent == walls ? coreThickness : 0f;
        float coreLength = length + extraLength;

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(core, "Create Wall Core");
        core.name = "WallCore";
        core.transform.SetParent(wallRoot, false);
        core.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        core.transform.localRotation = Quaternion.identity;
        core.transform.localScale =
            new Vector3(coreThickness, 3f, coreLength);

        BoxCollider oldCollider = core.GetComponent<BoxCollider>();
        if (oldCollider != null)
            Undo.DestroyObjectImmediate(oldCollider);

        Vector3 normal = rot * Vector3.right;
        Vector3 panelScale = new Vector3(
            panelThickness / OriginalWallThickness,
            1f,
            length / 4f);

        GameObject front = PlaceModel(
            "WallBand_Straight",
            wallRoot,
            position - normal * panelOffset,
            rotation,
            panelScale);
        front.name = "FrontPanel";

        GameObject back = PlaceModel(
            "WallBand_Straight",
            wallRoot,
            position + normal * panelOffset,
            rotation + 180f,
            panelScale);
        back.name = "BackPanel";

        BoxCollider box =
            Undo.AddComponent<BoxCollider>(wallRoot.gameObject);
        box.center = new Vector3(0f, 1.5f, 0f);
        box.size = new Vector3(WallThickness, 3f, coreLength);
    }

    private static void BuildCoverWalls()
    {
        int[] offsets = { -3, -2, 2, 3 };

        foreach (int i in offsets)
        {
            float distance = i * TileSize;
            float side = Mathf.Abs(i) % 2 == 0 ? 1f : -1f;

            if (i < 0)
                side *= -1f;

            CreateWall(
                new Vector3(distance, 0f, 20f + side * 1.25f),
                0f,
                1.5f,
                covers);

            CreateWall(
                new Vector3(-distance, 0f, -20f - side * 1.25f),
                180f,
                1.5f,
                covers);

            CreateWall(
                new Vector3(20f + side * 1.25f, 0f, distance),
                90f,
                1.5f,
                covers);

            CreateWall(
                new Vector3(-20f - side * 1.25f, 0f, -distance),
                -90f,
                1.5f,
                covers);

            if (Mathf.Abs(i) <= 2)
                continue;

            CreateWall(
                new Vector3(distance, 0f, side * 1.25f),
                0f,
                1.5f,
                covers);

            CreateWall(
                new Vector3(side * 1.25f, 0f, distance),
                90f,
                1.5f,
                covers);
        }
    }

    private static void BuildRooms()
    {
        Vector3[] centers =
        {
            new Vector3(-20f, 0f, 20f),
            new Vector3(20f, 0f, 20f),
            new Vector3(-20f, 0f, -20f),
            new Vector3(20f, 0f, -20f)
        };

        for (int i = 0; i < centers.Length; i++)
        {
            Vector3 center = centers[i];
            float sign = Mathf.Sign(center.z);
            Transform room = CreateGroup("Room_" + (i + 1), props);

            CreateObstacle(
                "Prop_Crate4",
                center + new Vector3(-3f * sign, 0f, 0f),
                0f,
                Vector3.one * 1.5f,
                room);

            CreateObstacle(
                "Prop_Computer",
                center + new Vector3(3f * sign, 0f, -1.5f * sign),
                sign > 0f ? 0f : 180f,
                Vector3.one,
                room);

            Transform spawn = CreateGroup("Spawn_" + (i + 1), spawns);
            spawn.position =
                center + new Vector3(0f, 0.1f, 0.5f * sign);
            spawn.rotation =
                Quaternion.LookRotation(new Vector3(0f, 0f, -sign));

            CreatePortal(
                "Portal_" + (i + 1),
                center + new Vector3(0f, 0.01f, -3.2f * sign));
        }
    }

    private static void BuildCenter()
    {
        Transform center = CreateGroup("CenterRoom", props);

        CreateObstacle(
            "Prop_Crate3",
            Vector3.zero,
            0f,
            new Vector3(2.5f, 2.5f, 2.5f),
            center);

        Vector3[] positions =
        {
            new Vector3(-3.5f, 0f, -2.5f),
            new Vector3(3.5f, 0f, -2.5f),
            new Vector3(-3.5f, 0f, 2.5f),
            new Vector3(3.5f, 0f, 2.5f)
        };

        foreach (Vector3 position in positions)
        {
            CreateObstacle(
                "Prop_Crate4",
                position,
                0f,
                Vector3.one * 1.25f,
                center);
        }

        CreatePortal("Portal_Center", new Vector3(0f, 0.01f, -3.8f));
    }

    private static void CreateObstacle(
        string modelName,
        Vector3 position,
        float rotation,
        Vector3 scale,
        Transform parent)
    {
        GameObject obj = PlaceModel(
            modelName,
            parent,
            position,
            rotation,
            scale);

        Bounds bounds = GetBounds(obj);
        Vector3 size = bounds.size;
        size.x = Mathf.Max(size.x, 0.05f);
        size.y = Mathf.Max(size.y, 0.05f);
        size.z = Mathf.Max(size.z, 0.05f);

        AddWorldBox(obj.transform, bounds.center, size);
    }

    private static void CreatePortal(string portalName, Vector3 position)
    {
        Transform portal = CreateGroup(portalName, portals);
        portal.position = position;

        PlaceModel(
            "Platform_Round1",
            portal,
            position,
            0f,
            Vector3.one * 0.4f);

        Transform arrival = CreateGroup("ArrivalPoint", portal);
        arrival.localPosition = new Vector3(0f, 0.1f, 0f);
    }

    private static void BuildSafeZone()
    {
        Transform zone = CreateGroup("CentralSafeZone", root);
        zone.position = new Vector3(0f, 1.5f, 0f);

        BoxCollider trigger =
            Undo.AddComponent<BoxCollider>(zone.gameObject);
        trigger.size = new Vector3(12f, 3f, 12f);
        trigger.isTrigger = true;
    }

    private static void BuildZoneBoundaries()
    {
        Dictionary<Vector2Int, MapZoneId> zoneByTile =
            new Dictionary<Vector2Int, MapZoneId>();

        Dictionary<MapZoneId, List<Vector2Int>> tilesByZone =
            new Dictionary<MapZoneId, List<Vector2Int>>();

        foreach (MapZoneId zone in MapZoneDefinition.AllZones)
            tilesByZone.Add(zone, new List<Vector2Int>());

        foreach (Vector2Int tile in tiles)
        {
            if (!MapZoneDefinition.TryGetZoneId(tile, out MapZoneId zone))
                continue;

            zoneByTile.Add(tile, zone);
            tilesByZone[zone].Add(tile);
        }

        List<MapZoneBoundaryPreview.Segment> segments =
            new List<MapZoneBoundaryPreview.Segment>();

        Vector2Int[] forwardNeighbors =
        {
            Vector2Int.right,
            Vector2Int.up
        };

        foreach (KeyValuePair<Vector2Int, MapZoneId> entry in zoneByTile)
        {
            Vector2Int tile = entry.Key;
            MapZoneId zone = entry.Value;
            Vector3 center = TilePosition(tile);

            foreach (Vector2Int direction in forwardNeighbors)
            {
                Vector2Int neighborTile = tile + direction;

                if (!zoneByTile.TryGetValue(
                        neighborTile,
                        out MapZoneId neighborZone) ||
                    neighborZone == zone)
                {
                    continue;
                }

                Color boundaryColor = Color.Lerp(
                    MapZoneDefinition.GetColor(zone),
                    MapZoneDefinition.GetColor(neighborZone),
                    0.5f);

                Vector3 start;
                Vector3 end;

                if (direction == Vector2Int.right)
                {
                    float x = center.x + TileSize * 0.5f;
                    start = new Vector3(
                        x,
                        0.04f,
                        center.z - TileSize * 0.5f);
                    end = new Vector3(
                        x,
                        0.04f,
                        center.z + TileSize * 0.5f);
                }
                else
                {
                    float z = center.z + TileSize * 0.5f;
                    start = new Vector3(
                        center.x - TileSize * 0.5f,
                        0.04f,
                        z);
                    end = new Vector3(
                        center.x + TileSize * 0.5f,
                        0.04f,
                        z);
                }

                segments.Add(
                    new MapZoneBoundaryPreview.Segment(
                        start,
                        end,
                        boundaryColor));
            }
        }

        List<MapZoneBoundaryPreview.ZoneLabel> labels =
            new List<MapZoneBoundaryPreview.ZoneLabel>();

        foreach (KeyValuePair<MapZoneId, List<Vector2Int>> entry in tilesByZone)
        {
            List<Vector2Int> zoneTiles = entry.Value;
            if (zoneTiles.Count == 0)
                continue;

            Vector3 center = Vector3.zero;

            foreach (Vector2Int tile in zoneTiles)
                center += TilePosition(tile);

            center /= zoneTiles.Count;
            center.y = 0.18f;

            labels.Add(
                new MapZoneBoundaryPreview.ZoneLabel(
                    MapZoneDefinition.GetDisplayName(entry.Key),
                    center,
                    MapZoneDefinition.GetColor(entry.Key)));
        }

        Transform previewRoot =
            CreateGroup("ZoneBoundaryPreview", root);

        MapZoneBoundaryPreview preview =
            Undo.AddComponent<MapZoneBoundaryPreview>(
                previewRoot.gameObject);

        preview.SetData(segments, labels);
        EditorUtility.SetDirty(preview);
    }

    private static GameObject PlaceModel(
        string modelName,
        Transform parent,
        Vector3 position,
        float rotation,
        Vector3 scale)
    {
        GameObject asset = models[modelName];

        GameObject obj =
            (GameObject)PrefabUtility.InstantiatePrefab(asset);

        Undo.RegisterCreatedObjectUndo(obj, "Create " + modelName);
        obj.transform.SetParent(parent, false);
        obj.transform.position = Vector3.zero;
        obj.transform.rotation = Quaternion.Euler(0f, rotation, 0f);
        obj.transform.localScale = scale;

        Bounds bounds = GetBounds(obj);
        Vector3 offset =
            new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        obj.transform.position = position - offset;
        return obj;
    }

    private static Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length == 0)
            return new Bounds(obj.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    private static void AddWorldBox(
        Transform parent,
        Vector3 center,
        Vector3 size)
    {
        GameObject colliderObject =
            new GameObject(parent.name + "_Collision");

        colliderObject.transform.SetParent(root, false);
        colliderObject.transform.SetPositionAndRotation(
            center,
            Quaternion.identity);

        BoxCollider box = colliderObject.AddComponent<BoxCollider>();
        box.size = size;

        Undo.RegisterCreatedObjectUndo(
            colliderObject,
            "Create Map Collider");
    }

    private static Transform CreateGroup(
        string groupName,
        Transform parent)
    {
        GameObject group = new GameObject(groupName);
        Undo.RegisterCreatedObjectUndo(group, "Create " + groupName);

        if (parent != null)
            group.transform.SetParent(parent, false);

        return group.transform;
    }
}
