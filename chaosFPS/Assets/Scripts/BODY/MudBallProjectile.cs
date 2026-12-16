using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [RequireComponent(typeof(NetworkIdentity), typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class MudBallProjectile : NetworkBehaviour
    {
        // The mannequin's head starts above the shoulders, near 1.55 m on its 1.8 m capsule.
        private const float HeadHitHeightFraction = 0.86f;
        private const float FloorNormalThreshold = 0.6f;

        [SerializeField, Min(1f)] private float speed = 14f;
        [SerializeField, Min(0.1f)] private float maximumFlightSeconds = 5f;
        [SyncVar] private Vector3 serverPosition;
        [SyncVar] private Quaternion serverRotation;
        private Rigidbody body;
        private ThrownMudZone zonePrefab;
        private TeamCharacterNetworkController owner;
        private Vector3 previousPosition;
        private Vector3 launchDirection;
        private double endAt;
        private bool resolved;
        private void Awake() => body = GetComponent<Rigidbody>();
        [Server]
        public void ServerInitialize(Vector3 direction, TeamCharacterNetworkController shooter, ThrownMudZone zone)
        {
            owner = shooter;
            zonePrefab = zone;
            body.isKinematic = false;
            // Straight flight for the first version: makes aimed body-part tests repeatable.
            body.useGravity = false;
            body.drag = 0f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (var collider in shooter.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(GetComponent<SphereCollider>(), collider, true);
            launchDirection = direction.normalized;
            body.velocity = launchDirection * speed;
            previousPosition = serverPosition = transform.position;
            serverRotation = transform.rotation;
            endAt = NetworkTime.time + maximumFlightSeconds;
        }
        public override void OnStartClient()
        {
            if (isServer) return;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        private void Update()
        {
            if (isServer)
            {
                if (!MatchRoundController.ServerRoundActive || NetworkTime.time >= endAt)
                    NetworkServer.Destroy(gameObject);
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, serverPosition,
                    1f - Mathf.Exp(-25f * Time.deltaTime));
                transform.rotation = serverRotation;
            }
        }
        private void FixedUpdate()
        {
            if (!isServer || resolved) return;
            // Sweep catches thin surfaces if the physics step crossed one.
            Vector3 travel = transform.position - previousPosition;
            if (travel.sqrMagnitude > 0.000001f)
            {
                float r = GetComponent<SphereCollider>().radius * Mathf.Abs(transform.lossyScale.x);
                RaycastHit nearest = default;
                float distance = float.PositiveInfinity;
                foreach (var hit in Physics.SphereCastAll(previousPosition, r, travel.normalized,
                    travel.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (Ignore(hit.collider) || hit.distance >= distance) continue;
                    nearest = hit;
                    distance = hit.distance;
                }
                if (nearest.collider != null)
                {
                    ServerImpact(nearest.collider, nearest.point, nearest.normal);
                    return;
                }
            }
            previousPosition = serverPosition = transform.position;
            serverRotation = transform.rotation;
        }
        private bool Ignore(Collider collider)
        {
            return collider.transform.IsChildOf(transform) ||
                (owner != null && collider.transform.IsChildOf(owner.transform));
        }
        private void OnCollisionEnter(Collision collision)
        {
            if (!isServer || resolved || Ignore(collision.collider) || collision.contactCount == 0) return;
            var contact = collision.GetContact(0);
            ServerImpact(collision.collider, contact.point, contact.normal);
        }
        [Server]
        private void ServerImpact(Collider collider, Vector3 point, Vector3 normal)
        {
            if (resolved) return;
            resolved = true;
            if (!MatchRoundController.ServerRoundActive)
            {
                NetworkServer.Destroy(gameObject);
                return;
            }
            var target = collider.GetComponentInParent<TeamCharacterNetworkController>();
            if (target != null && target.Health != null && !target.Health.IsDead)
            {
                var characterCollider = target.GetComponent<CharacterController>();
                Bounds bounds = characterCollider != null ? characterCollider.bounds : collider.bounds;
                float height = Mathf.InverseLerp(bounds.min.y, bounds.max.y, point.y);
                if (height >= HeadHitHeightFraction)
                {
                    if (target.TryGetComponent<TeamMudState>(out var state))
                    {
                        state.ServerBlind();
                        Debug.Log($"[Mud] {target.name}: HEAD / vision blocked", this);
                    }
                    else Debug.LogWarning($"[Mud] {target.name}: TeamMudState is missing", target);
                }
                else if (height <= 0.36f)
                {
                    if (PlaceBelow(point))
                        Debug.Log($"[Mud] {target.name}: LEGS / mud zone", this);
                }
                else
                {
                    if (target.TryGetComponent<TeamMudState>(out var state))
                    {
                        state.ServerJam();
                        Debug.Log($"[Mud] {target.name}: BODY / shotgun blocked", this);
                    }
                    else Debug.LogWarning($"[Mud] {target.name}: TeamMudState is missing", target);
                }
            }
            else if (target == null && normal.y >= FloorNormalThreshold)
            {
                SpawnZone(point, normal);
                Debug.Log("[Mud] FLOOR / mud zone", this);
            }
            else if (target == null)
            {
                bool placed = PlaceInFrontOfObstacle(point, normal);
                Debug.Log(placed
                    ? $"[Mud] {collider.name}: mud zone on clear floor in front of impact"
                    : $"[Mud] {collider.name}: no clear floor in front of impact", this);
            }
            NetworkServer.Destroy(gameObject);
        }

        private bool PlaceInFrontOfObstacle(Vector3 point, Vector3 normal)
        {
            Vector3 outward = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            if (outward == Vector3.zero)
                outward = -Vector3.ProjectOnPlane(launchDirection, Vector3.up).normalized;

            // Start on the impact side, then back off until the center clears the prop.
            for (int step = 1; step <= 4; step++)
            {
                if (PlaceBelow(point + outward * (step * 0.2f), requireClearFloor: true))
                    return true;
            }

            return false;
        }

        [Server]
        private bool PlaceBelow(Vector3 point, bool requireClearFloor = false)
        {
            RaycastHit best = default;
            float nearest = float.PositiveInfinity;
            Vector3 start = point + Vector3.up * 0.2f;
            foreach (var hit in Physics.RaycastAll(start, Vector3.down, 5f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<TeamCharacterNetworkController>() != null ||
                    hit.collider.GetComponentInParent<MudBallProjectile>() != null ||
                    hit.collider.GetComponentInParent<GrenadeProjectile>() != null ||
                    hit.normal.y < FloorNormalThreshold ||
                    hit.distance >= nearest) continue;
                nearest = hit.distance;
                best = hit;
            }
            if (best.collider == null ||
                (requireClearFloor && Physics.CheckSphere(best.point + Vector3.up * 0.26f, 0.22f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                return false;
            SpawnZone(best.point, best.normal);
            return true;
        }

        [Server]
        private void SpawnZone(Vector3 point, Vector3 normal)
        {
            if (zonePrefab == null) return;
            var zone = Instantiate(zonePrefab, point + normal * 0.025f, Quaternion.identity);
            zone.ServerInitialize(normal);
            NetworkServer.Spawn(zone.gameObject);
            Debug.Log($"[Mud] Zone center: {zone.transform.position:F2}", zone);
        }
    }
}
