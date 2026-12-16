using System.Collections;
using System.Collections.Generic;
using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [RequireComponent(typeof(NetworkIdentity), typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class GrenadeProjectile : NetworkBehaviour
    {
        // Authored reach: emitter radius, particle travel, and billboard half-width.
        private const float ExplosionEffectReferenceRadius = 0.65f;

        [SerializeField] private bool isTearGas;
        [SerializeField] private ParticleSystem explosionEffect;
        [SerializeField, Min(0.1f)] private float fuseSeconds = 2.5f;
        [SerializeField, Min(0.1f)] private float blastRadius = 5f;
        [SerializeField, Min(1)] private int maximumDamage = 60;
        [SerializeField, Min(1)] private int edgeDamage = 10;
        [SerializeField, Min(0.1f)] private float throwSpeed = 12f;
        [SerializeField] private float upwardBoost = 2f;
        [SyncVar] private Vector3 serverPosition;
        [SyncVar] private Quaternion serverRotation;
        private Rigidbody physicsBody;
        private ChaosTeam sourceTeam;
        private TeamGrenadeState sourceGrenades;
        private BodyFireRequest sourcePlayer;
        private double explodeAt;
        private bool exploded;

        private void Awake() => physicsBody = GetComponent<Rigidbody>();

        [Server]
        public void ServerInitialize(Vector3 direction, TeamCharacterNetworkController owner,
            BodyFireRequest player)
        {
            sourceTeam = owner.Team;
            sourceGrenades = owner.GetComponent<TeamGrenadeState>();
            sourcePlayer = player;
            physicsBody.isKinematic = false;
            physicsBody.useGravity = true;
            physicsBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            foreach (var ownCollider in owner.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(GetComponent<SphereCollider>(), ownCollider, true);
            physicsBody.velocity = direction.normalized * throwSpeed + Vector3.up * upwardBoost;
            physicsBody.angularVelocity = new Vector3(4f, 2f, 1f);
            explodeAt = NetworkTime.time + fuseSeconds;
            serverPosition = transform.position;
            serverRotation = transform.rotation;
        }

        public override void OnStartClient()
        {
            if (isServer) return;
            physicsBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            physicsBody.isKinematic = true;
            physicsBody.detectCollisions = false;
        }

        private void FixedUpdate()
        {
            if (!isServer) return;
            serverPosition = transform.position;
            serverRotation = transform.rotation;
        }

        private void Update()
        {
            if (!isServer)
            {
                transform.position = Vector3.Lerp(transform.position, serverPosition,
                    1f - Mathf.Exp(-25f * Time.deltaTime));
                transform.rotation = Quaternion.Slerp(transform.rotation, serverRotation,
                    1f - Mathf.Exp(-25f * Time.deltaTime));
                return;
            }
            if (!MatchRoundController.ServerRoundActive)
            {
                NetworkServer.Destroy(gameObject);
                return;
            }
            if (!exploded && NetworkTime.time >= explodeAt) ServerExplode();
        }

        [Server]
        private void ServerExplode()
        {
            exploded = true;
            Vector3 center = transform.position;
            var damages = new Dictionary<TeamCharacterNetworkController, int>();
            foreach (var hit in Physics.OverlapSphere(center, blastRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var target = hit.GetComponentInParent<TeamCharacterNetworkController>();
                if (target == null || target.Health == null || target.Health.IsDead) continue;
                float distance = Vector3.Distance(center, hit.ClosestPoint(center));
                if (!Visible(center, hit.bounds.center, target)) continue;
                int damage = Mathf.RoundToInt(Mathf.Lerp(maximumDamage, edgeDamage,
                    Mathf.Clamp01(distance / blastRadius)));
                if (!damages.TryGetValue(target, out int previous) || damage > previous)
                    damages[target] = damage;
            }
            // Each team character takes damage once, even with many body colliders.
            foreach (var entry in damages)
            {
                var target = entry.Key;
                if (isTearGas)
                {
                    if (target.Team != sourceTeam)
                        target.ServerApplyTearGas();

                    continue;
                }
                var health = target.Health;
                uint targetId = target.netId;
                int previousHp = health.CurrentHealth;
                int maxHp = health.MaxHealth;
                health.TakeDamage(entry.Value);
                int currentHp = health.CurrentHealth;
                Debug.Log($"[Grenade] {target.name}: damage {previousHp - currentHp}, HP {previousHp} -> {currentHp}/{maxHp}", this);
                if (target.Team != sourceTeam && sourcePlayer != null && currentHp < previousHp)
                    sourcePlayer.ServerGrenadeFeedback(sourceTeam, targetId, previousHp, currentHp, maxHp);
            }
            Debug.Log($"[Grenade] Exploded; damaged characters: {damages.Count}", this);
            if (sourceGrenades != null)
                sourceGrenades.RpcPlayExplosion(center, blastRadius, isTearGas);
            NetworkServer.Destroy(gameObject);
        }

        private bool Visible(Vector3 origin, Vector3 endpoint, TeamCharacterNetworkController target)
        {
            Vector3 delta = endpoint - origin;
            float length = delta.magnitude;
            if (length < 0.001f) return true;
            RaycastHit nearest = default;
            float nearestDistance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin, delta / length, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearestDistance) continue;
                nearest = hit;
                nearestDistance = hit.distance;
            }
            return nearest.collider == null ||
                nearest.collider.GetComponentInParent<TeamCharacterNetworkController>() == target;
        }

        internal void PlayExplosionEffect(Vector3 center, float radius)
        {
            if (explosionEffect != null)
            {
                Vector3 effectCenter = center + Vector3.up * 0.15f;
                var effect = Instantiate(explosionEffect, effectCenter, explosionEffect.transform.rotation);
                effect.transform.localScale *= radius / ExplosionEffectReferenceRadius;
                effect.Play();
                Debug.Log($"[Grenade VFX] {effect.name} at {effectCenter}", effect);
                return;
            }

            // Use a separate helper: this network projectile is destroyed immediately.
            var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Grenade Explosion Preview";
            visual.transform.position = center;
            var collider = visual.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            Shader shader = Shader.Find("Sprites/Default");
            Material material = shader != null ? new Material(shader) : null;
            if (material != null)
            {
                material.color = new Color(1f, 0.65f, 0.15f, 0.18f);
                visual.GetComponent<Renderer>().material = material;
            }
            visual.AddComponent<GrenadeExplosionPreview>().Begin(radius, material);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, blastRadius);
        }
    }

    public sealed class GrenadeExplosionPreview : MonoBehaviour
    {
        private Material ownedMaterial;
        public void Begin(float radius, Material material)
        {
            ownedMaterial = material;
            StartCoroutine(Animate(radius));
        }
        private IEnumerator Animate(float radius)
        {
            float elapsed = 0f;
            while (elapsed < 0.3f)
            {
                elapsed += Time.deltaTime;
                transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 2f, elapsed / 0.3f);
                yield return null;
            }
            Destroy(gameObject);
        }
        private void OnDestroy()
        {
            if (ownedMaterial != null) Destroy(ownedMaterial);
        }
    }
}
