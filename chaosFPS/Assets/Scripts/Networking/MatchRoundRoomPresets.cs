using System.Collections.Generic;
using UnityEngine;

namespace ChaosFPS.Networking
{
    public sealed partial class MatchRoundController
    {
        [SerializeField] private Transform generatedMap;
        [SerializeField] private GameObject[] smallRoomPresets;
        [SerializeField] private GameObject[] bigRoomPresets;

        [Mirror.SyncVar(hook = nameof(OnRoomLayoutChanged))]
        private int roomLayout;

        private static readonly Vector3[] RoomCenters =
        {
            new Vector3(-20f, 0f, 18f),
            new Vector3(20f, 0f, 18f),
            new Vector3(-20f, 0f, -18f),
            new Vector3(20f, 0f, -18f),
            Vector3.zero
        };

        private readonly GameObject[] roomInstances = new GameObject[5];
        private float nextLayoutAttempt;
        private bool legacyRoomsHidden;
        private readonly Dictionary<GameObject, bool> hiddenRoomObjects = new Dictionary<GameObject, bool>();

        private bool UsesRoomPresets => generatedMap != null &&
            smallRoomPresets != null && smallRoomPresets.Length >= 4 &&
            bigRoomPresets != null && bigRoomPresets.Length > 0;

        public override void OnStartClient()
        {
            base.OnStartClient();

            if (isServer)
                return;

            if (roomLayout != 0)
                ApplyRoomLayout(roomLayout);
            else
                RestoreRoomLayout();

            ApplyNetworkTerrainSeed(terrainSeed);
        }

        private void OnRoomLayoutChanged(int previous, int current)
        {
            if (!isServer && current != 0)
                ApplyRoomLayout(current);
        }

        private int PickRoomLayout()
        {
            int[] choices = new int[smallRoomPresets.Length];
            for (int i = 0; i < choices.Length; i++)
                choices[i] = i + 1;

            int layout = (Random.Range(0, bigRoomPresets.Length) + 1) << 16;
            for (int i = 0; i < 4; i++)
            {
                int pick = Random.Range(i, choices.Length);
                (choices[i], choices[pick]) = (choices[pick], choices[i]);
                layout |= choices[i] << (i * 4);
            }
            return layout;
        }

        private void ApplyRoomLayout(int layout)
        {
            if (!legacyRoomsHidden)
            {
                foreach (Transform child in generatedMap)
                {
                    if (child.name == "Obstacles" || child.name == "WarpPortals" ||
                        child.name == "Prop_Computer_Collision" ||
                        child.name == "Prop_Crate3_Collision" ||
                        child.name == "Prop_Crate4_Collision")
                        HideForRoomLayout(child.gameObject);
                }

                foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                {
                    if (System.Array.Exists(smallRoomPresets, prefab => prefab.name == root.name) ||
                        System.Array.Exists(bigRoomPresets, prefab => prefab.name == root.name))
                        HideForRoomLayout(root);
                }
                legacyRoomsHidden = true;
            }

            for (int i = 0; i < roomInstances.Length; i++)
            {
                if (roomInstances[i] != null)
                {
                    roomInstances[i].SetActive(false);
                    Destroy(roomInstances[i]);
                }

                int index = ((layout >> (i * 4)) & 15) - 1;
                GameObject prefab = i == 4 ? bigRoomPresets[index] : smallRoomPresets[index];
                roomInstances[i] = Instantiate(prefab, RoomCenters[i], Quaternion.identity, generatedMap);
            }
        }

        public bool TryStartSoloMap(LegMovement player)
        {
            if (Mirror.NetworkServer.active || Mirror.NetworkClient.active ||
                !UsesRoomPresets || player == null ||
                !player.TryGetComponent(out CharacterController controller))
                return false;

            int firstRoom = Random.Range(0, 4);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                ApplyRoomLayout(PickRoomLayout());
                Physics.SyncTransforms();
                for (int offset = 0; offset < 4; offset++)
                {
                    int room = (firstRoom + offset) % 4;
                    if (!TryFindRoomSpawn(room, controller, out Pose spawn))
                        continue;

                    player.Teleport(spawn.position, spawn.rotation.eulerAngles.y);
                    player.SetNetworkInputDriven(false);
                    player.enabled = true;
                    Debug.Log($"[Solo Map Test] Room {room + 1}, spawn {spawn.position}", player);
                    return true;
                }
            }

            RestoreRoomLayout();
            return false;
        }

        private void HideForRoomLayout(GameObject obj)
        {
            hiddenRoomObjects.Add(obj, obj.activeSelf);
            obj.SetActive(false);
        }

        private void RestoreRoomLayout()
        {
            foreach (GameObject instance in roomInstances)
            {
                if (instance == null)
                    continue;
                instance.SetActive(false);
                Destroy(instance);
            }

            System.Array.Clear(roomInstances, 0, roomInstances.Length);
            foreach (var entry in hiddenRoomObjects)
            {
                if (entry.Key != null)
                    entry.Key.SetActive(entry.Value);
            }
            hiddenRoomObjects.Clear();
            legacyRoomsHidden = false;
        }

        private bool TryPrepareRooms(out Pose spawnA, out Pose spawnB)
        {
            spawnA = default;
            spawnB = default;
            if (Time.unscaledTime < nextLayoutAttempt)
                return false;

            int layout = PickRoomLayout();
            ApplyRoomLayout(layout);
            Physics.SyncTransforms();

            var validSpawnsA = new List<Pose>(4);
            var validSpawnsB = new List<Pose>(4);
            var validPairs = new List<(Pose TeamA, Pose TeamB)>(12);
            var roomsA = new List<int>(4);
            var roomsB = new List<int>(4);
            CharacterController controllerA = teamACharacter.GetComponent<CharacterController>();
            CharacterController controllerB = teamBCharacter.GetComponent<CharacterController>();

            for (int room = 0; room < 4; room++)
            {
                if (TryFindRoomSpawn(room, controllerA, out Pose candidateA))
                {
                    roomsA.Add(room);
                    validSpawnsA.Add(candidateA);
                }
                if (TryFindRoomSpawn(room, controllerB, out Pose candidateB))
                {
                    roomsB.Add(room);
                    validSpawnsB.Add(candidateB);
                }
            }

            for (int a = 0; a < roomsA.Count; a++)
            for (int b = 0; b < roomsB.Count; b++)
            {
                if (roomsA[a] != roomsB[b])
                    validPairs.Add((validSpawnsA[a], validSpawnsB[b]));
            }

            if (validPairs.Count > 0)
            {
                var pair = validPairs[Random.Range(0, validPairs.Count)];
                spawnA = pair.TeamA;
                spawnB = pair.TeamB;
                roomLayout = layout;
                return true;
            }

            nextLayoutAttempt = Time.unscaledTime + 1f;
            Debug.LogWarning("[Match] No safe spawn pair. Retrying room selection.", this);
            return false;
        }

        private bool TryFindRoomSpawn(int room, CharacterController controller, out Pose spawn)
        {
            spawn = default;
            if (controller == null)
                return false;

            Vector3 center = RoomCenters[room];
            Vector3 scale = controller.transform.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float halfSegment = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * .5f - radius);
            float centerY = controller.center.y * scale.y;
            float spawnY = halfSegment + radius - centerY + .03f;
            float clearance = radius + .15f;
            const int width = 21;
            const int depth = 13;
            const float step = .5f;
            Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            bool[,] clear = new bool[width, depth];
            bool[,] visited = new bool[width, depth];
            Vector2Int[,] towardExit = new Vector2Int[width, depth];
            var pending = new Queue<Vector2Int>();
            var seen = new List<Vector2Int>();

            Vector3 Position(Vector2Int cell) =>
                center + new Vector3((cell.x - 10) * step, spawnY, (cell.y - 6) * step);

            bool Blocks(Collider collider)
            {
                if (collider.transform.IsChildOf(controller.transform) ||
                    (teamACharacter != null && collider.transform.IsChildOf(teamACharacter.transform)) ||
                    (teamBCharacter != null && collider.transform.IsChildOf(teamBCharacter.transform)))
                    return false;
                return !collider.isTrigger ||
                    collider.transform.IsChildOf(roomInstances[room].transform);
            }

            void Capsule(Vector3 position, out Vector3 lower, out Vector3 upper)
            {
                Vector3 middle = position + Vector3.up * (centerY + .16f);
                lower = middle - Vector3.up * halfSegment;
                upper = middle + Vector3.up * halfSegment;
            }

            bool PathClear(Vector3 from, Vector3 to)
            {
                Capsule(from, out Vector3 lower, out Vector3 upper);
                Vector3 delta = to - from;
                foreach (RaycastHit hit in Physics.CapsuleCastAll(lower, upper, clearance,
                    delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Collide))
                {
                    if (Blocks(hit.collider))
                        return false;
                }
                return true;
            }

            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
            {
                var cell = new Vector2Int(x, z);
                Capsule(Position(cell), out Vector3 lower, out Vector3 upper);
                bool blocked = false;
                foreach (Collider hit in Physics.OverlapCapsule(lower, upper, clearance,
                    ~0, QueryTriggerInteraction.Collide))
                {
                    if (!Blocks(hit))
                        continue;
                    blocked = true;
                    break;
                }
                clear[x, z] = !blocked;
            }

            // Check the opening on each of the room's two corridor edges.
            Vector2Int side = new Vector2Int(center.x < 0f ? 20 : 0, center.z > 0f ? 10 : 2);
            Vector2Int inner = new Vector2Int(10, center.z > 0f ? 0 : 12);
            void AddExit(Vector2Int cell, Vector2Int direction)
            {
                Vector3 from = Position(cell);
                Vector3 to = from + new Vector3(direction.x, 0f, direction.y) * 1.5f;
                if (!clear[cell.x, cell.y] || !PathClear(from, to))
                    return;
                visited[cell.x, cell.y] = true;
                towardExit[cell.x, cell.y] = direction;
                pending.Enqueue(cell);
            }

            for (int offset = -2; offset <= 2; offset++)
            {
                AddExit(side + new Vector2Int(0, offset), center.x < 0f ? Vector2Int.right : Vector2Int.left);
                AddExit(inner + new Vector2Int(offset, 0), center.z > 0f ? Vector2Int.down : Vector2Int.up);
            }

            while (pending.Count > 0)
            {
                Vector2Int cell = pending.Dequeue();
                seen.Add(cell);
                foreach (Vector2Int direction in directions)
                {
                    Vector2Int next = cell + direction;
                    if (next.x < 0 || next.x >= width || next.y < 0 || next.y >= depth ||
                        visited[next.x, next.y] || !clear[next.x, next.y] ||
                        !PathClear(Position(next), Position(cell)))
                        continue;
                    visited[next.x, next.y] = true;
                    towardExit[next.x, next.y] = -direction;
                    pending.Enqueue(next);
                }
            }

            if (seen.Count == 0)
                return false;

            Vector2Int selected = seen[Random.Range(0, seen.Count)];
            Vector2Int forward = towardExit[selected.x, selected.y];
            spawn = new Pose(Position(selected), Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.y)));
            return true;
        }
    }
}
