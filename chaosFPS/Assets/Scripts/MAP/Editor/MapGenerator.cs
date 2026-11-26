
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public static class MapGenerator
{
    private const string AssetPath =
        "Assets/ThirdParty/Quaternius/FBX (Unity)";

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

    private static Dictionary<string, GameObject> models =
        new Dictionary<string, GameObject>();

    private static HashSet<Vector2Int> tiles =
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

        foreach (string name in required)
        {
            if (!models.ContainsKey(name))
            {
                Debug.LogError("Missing model: " + name);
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
                "Cancel"
            );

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
        BuildFloors();
        BuildWalls();
        BuildCoverWalls();
        BuildRooms();
        BuildCenter();
        BuildSafeZone();

        EditorSceneManager.MarkSceneDirty(
            root.gameObject.scene
        );

        Undo.CollapseUndoOperations(undoGroup);

        Selection.activeGameObject = root.gameObject;

        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.FrameSelected();

        Debug.Log(
            "FPS map generated!\n" +
            "Floor tiles: " + tiles.Count + "\n" +
            "Spawn points: 4\n" +
            "Warp portals: 5"
        );
    }

    // ========================================
    // Load FBX models
    // ========================================

    private static void LoadModels()
    {
        models.Clear();

        string[] guids = AssetDatabase.FindAssets(
            "t:Model",
            new[] { AssetPath }
        );

        foreach (string guid in guids)
        {
            string path =
                AssetDatabase.GUIDToAssetPath(guid);

            GameObject model =
                AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (model != null)
                models[model.name] = model;
        }
    }

    // ========================================
    // Map layout
    // ========================================

    private static void BuildLayout()
    {
        tiles.Clear();

        // Four corner rooms: 3 x 2 tiles
        AddRoom(-5, -5,1,0,1);
        AddRoom(5, -5,1,0,1);
        AddRoom(-5, 5,1,1,0);
        AddRoom(5, 5,1,1,0);

        // Central room: 5 x 5 tiles
        AddRoom(0, 0,2,2,2);

        // Outer corridors and central connections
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

    private static void AddRoom(int cx, int cz, int halfWidth, int south, int north)
    {
        for (int x = cx - halfWidth; x <= cx + halfWidth; x++)
        {
            for (int z = cz - south; z <= cz + north; z++)
            {
                tiles.Add(new Vector2Int(x, z));
            }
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
        return new Vector3(
            tile.x * TileSize,
            0,
            tile.y * TileSize
        );
    }

    // ========================================
    // Floors
    // ========================================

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
                0,
                Vector3.one
            );

            AddWorldBox(
                floor.transform,
                position + Vector3.down * 0.1f,
                new Vector3(4f, 0.2f, 4f)
            );
        }
    }

    // ========================================
    // Boundary walls
    // ========================================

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

                Vector3 normal =
                    new Vector3(dir.x, 0, dir.y);

                Vector3 position =
                    TilePosition(tile) + normal * 2f;

                float rotation = 0f;

                if (dir == Vector2Int.right)
                    rotation = 0f;
                else if (dir == Vector2Int.left)
                    rotation = 180f;
                else if (dir == Vector2Int.up)
                    rotation = -90f;
                else
                    rotation = 90f;

                CreateWall(
                    position,
                    rotation,
                    4f,
                    walls
                );
            }
        }
    }


    private static void CreateWall(
        Vector3 position,
        float rotation,
        float length,
        Transform parent)
    {
        Quaternion rot = Quaternion.Euler(
            0, rotation, 0
        );

        // Wall root
        Transform wallRoot = CreateGroup(
            "SolidWall",
            parent
        );

        wallRoot.position = position;
        wallRoot.rotation = rot;

        float coreThickness = WallThickness * 0.66f;

        float panelThickness =
            (WallThickness - coreThickness) / 2f + 0.01f;

        float panelOffset =
            WallThickness / 2f - panelThickness / 2f;

        // Extend normal walls to close corner gaps.
        // Keep cover walls at their original length.
        float extraLength =
            parent == walls ? coreThickness : 0f;

        float coreLength = length + extraLength;

        // =====================================
        // 1. Solid wall core
        // =====================================

        GameObject core = GameObject.CreatePrimitive(
            PrimitiveType.Cube
        );

        Undo.RegisterCreatedObjectUndo(
            core,
            "Create Wall Core"
        );

        core.name = "WallCore";

        core.transform.SetParent(wallRoot, false);

        core.transform.localPosition =
            new Vector3(0, 1.5f, 0);

        core.transform.localRotation =
            Quaternion.identity;

        core.transform.localScale = new Vector3(
            coreThickness,
            3f,
            coreLength
        );

        // Replace the primitive collider with
        // a full-width collider on the wall root.
        BoxCollider oldCollider =
            core.GetComponent<BoxCollider>();

        if (oldCollider != null)
            Undo.DestroyObjectImmediate(oldCollider);

        // =====================================
        // 2. Front decorative panel
        // =====================================

        Vector3 normal = rot * Vector3.right;

        Vector3 panelScale = new Vector3(
            panelThickness / OriginalWallThickness,
            1f,
            length / 4f
        );

        GameObject front = PlaceModel(
            "WallBand_Straight",
            wallRoot,
            position - normal * panelOffset,
            rotation,
            panelScale
        );

        front.name = "FrontPanel";

        // =====================================
        // 3. Back decorative panel
        // =====================================

        GameObject back = PlaceModel(
            "WallBand_Straight",
            wallRoot,
            position + normal * panelOffset,
            rotation + 180f,
            panelScale
        );

        back.name = "BackPanel";

        // =====================================
        // 4. Solid collision
        // =====================================

        BoxCollider box =
            Undo.AddComponent<BoxCollider>(
                wallRoot.gameObject
            );

        box.center = new Vector3(
            0, 1.5f, 0
        );

        box.size = new Vector3(
            WallThickness,
            3f,
            coreLength
        );
    }


    // ========================================
    // Corridor cover walls
    // ========================================


    private static void BuildCoverWalls()
    {
        int[] offsets = { -3, -2, 2, 3 };

        foreach (int i in offsets)
        {
            float distance = i * TileSize;

            float side =
                Mathf.Abs(i) % 2 == 0 ? 1f : -1f;

            if (i < 0)
                side *= -1f;

            // 기존 외곽 가로 통로
            CreateWall(
                new Vector3(distance, 0, 20f + side * 1.25f),
                0f, 1.5f, covers
            );

            CreateWall(
                new Vector3(-distance, 0, -20f - side * 1.25f),
                180f, 1.5f, covers
            );

            // 기존 외곽 세로 통로
            CreateWall(
                new Vector3(20f + side * 1.25f, 0, distance),
                90f, 1.5f, covers
            );

            CreateWall(
                new Vector3(-20f - side * 1.25f, 0, -distance),
                -90f, 1.5f, covers
            );
            if (Mathf.Abs(i) <= 2)
                continue;
                
            // 추가: 중앙 가로 연결 통로
            CreateWall(
                new Vector3(distance, 0, side * 1.25f),
                0f, 1.5f, covers
            );

            // 추가: 중앙 세로 연결 통로
            CreateWall(
                new Vector3(side * 1.25f, 0, distance),
                90f, 1.5f, covers
            );
        }
    }


    // ========================================
    // Four outer rooms
    // ========================================

    private static void BuildRooms()
    {
        Vector3[] centers =
        {
            new Vector3(-20, 0, 20),
            new Vector3(20, 0, 20),
            new Vector3(-20, 0, -20),
            new Vector3(20, 0, -20)
        };

        for (int i = 0; i < centers.Length; i++)
        {
            Vector3 center = centers[i];
            float sign = Mathf.Sign(center.z);

            Transform room = CreateGroup(
                "Room_" + (i + 1),
                props
            );

            // Two obstacles per room
            CreateObstacle(
                "Prop_Crate4",
                center + new Vector3(-3f * sign, 0, 0f),
                0,
                Vector3.one * 1.5f,
                room
            );

            CreateObstacle(
                "Prop_Computer",
                center + new Vector3(3f * sign, 0, -1.5f * sign),
                sign > 0 ? 0 : 180,
                Vector3.one,
                room
            );

            // Round start spawn marker
            Transform spawn = CreateGroup(
                "Spawn_" + (i + 1),
                spawns
            );

            spawn.position = center +
                new Vector3(0, 0.1f, 0.5f * sign);

            spawn.rotation = Quaternion.LookRotation(
                new Vector3(0, 0, -sign)
            );

            // Portal platform
            CreatePortal(
                "Portal_" + (i + 1),
                center + new Vector3(0, 0.01f, -3.2f * sign)
            );
        }
    }

    // ========================================
    // Central battle room
    // ========================================

    private static void BuildCenter()
    {
        Transform center = CreateGroup(
            "CenterRoom",
            props
        );

        // Main full-height obstacle
        CreateObstacle(
            "Prop_Crate3",
            Vector3.zero,
            0,
            new Vector3(2.5f, 2.5f, 2.5f),
            center
        );

        // Four smaller cover objects
        Vector3[] positions =
        {
            new Vector3(-3.5f, 0, -2.5f),
            new Vector3(3.5f, 0, -2.5f),
            new Vector3(-3.5f, 0, 2.5f),
            new Vector3(3.5f, 0, 2.5f)
        };

        foreach (Vector3 position in positions)
        {
            CreateObstacle(
                "Prop_Crate4",
                position,
                0,
                Vector3.one * 1.25f,
                center
            );
        }

        CreatePortal(
            "Portal_Center",
            new Vector3(0, 0.01f, -3.8f)
        );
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
            scale
        );

        Bounds bounds = GetBounds(obj);

        Vector3 size = bounds.size;

        size.x = Mathf.Max(size.x, 0.05f);
        size.y = Mathf.Max(size.y, 0.05f);
        size.z = Mathf.Max(size.z, 0.05f);

        AddWorldBox(
            obj.transform,
            bounds.center,
            size
        );
    }

    // ========================================
    // Portal platforms
    // ========================================

    private static void CreatePortal(
        string portalName,
        Vector3 position)
    {
        Transform portal = CreateGroup(
            portalName,
            portals
        );

        portal.position = position;

        PlaceModel(
            "Platform_Round1",
            portal,
            position,
            0,
            Vector3.one * 0.4f
        );

        Transform arrival = CreateGroup(
            "ArrivalPoint",
            portal
        );

        arrival.localPosition =
            new Vector3(0, 0.1f, 0);
    }

    // ========================================
    // Central safe zone marker
    // ========================================

    private static void BuildSafeZone()
    {
        Transform zone = CreateGroup(
            "CentralSafeZone",
            root
        );

        zone.position = new Vector3(0, 1.5f, 0);

        BoxCollider trigger =
            Undo.AddComponent<BoxCollider>(
                zone.gameObject
            );

        trigger.size = new Vector3(12, 3, 12);
        trigger.isTrigger = true;
    }

    // ========================================
    // Model placement and pivot correction
    // ========================================

    private static GameObject PlaceModel(
        string modelName,
        Transform parent,
        Vector3 position,
        float rotation,
        Vector3 scale)
    {
        GameObject asset = models[modelName];

        GameObject obj = (GameObject)
            PrefabUtility.InstantiatePrefab(asset);

        Undo.RegisterCreatedObjectUndo(
            obj,
            "Create " + modelName
        );

        obj.transform.SetParent(parent, false);

        obj.transform.position = Vector3.zero;

        obj.transform.rotation =
            Quaternion.Euler(0, rotation, 0);

        obj.transform.localScale = scale;

        Bounds bounds = GetBounds(obj);

        // Align horizontal center and bottom surface.
        Vector3 offset = new Vector3(
            bounds.center.x,
            bounds.min.y,
            bounds.center.z
        );

        obj.transform.position = position - offset;

        return obj;
    }

    private static Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length == 0)
            return new Bounds(
                obj.transform.position,
                Vector3.zero
            );

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    // ========================================
    // Collider creation
    // ========================================

    private static void AddWorldBox(
        Transform parent,
        Vector3 center,
        Vector3 size)
    {
        GameObject colliderObject =
            new GameObject("Collision");

        Undo.RegisterCreatedObjectUndo(
            colliderObject,
            "Create Collider"
        );

        // Create collider under an unscaled map root
        // to avoid non-uniform parent scale distortion.
        colliderObject.transform.SetParent(root, false);
        colliderObject.transform.position = center;
        colliderObject.transform.rotation =
            Quaternion.identity;

        BoxCollider box =
            colliderObject.AddComponent<BoxCollider>();

        box.size = size;

        colliderObject.name =
            parent.name + "_Collision";

        colliderObject.transform.SetParent(parent, true);
    }

    private static Transform CreateGroup(
        string groupName,
        Transform parent)
    {
        GameObject group = new GameObject(groupName);

        Undo.RegisterCreatedObjectUndo(
            group,
            "Create " + groupName
        );

        if (parent != null)
            group.transform.SetParent(parent, false);

        return group.transform;
    }
}
