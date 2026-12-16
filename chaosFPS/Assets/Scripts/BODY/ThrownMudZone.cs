using ChaosFPS.Networking;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    // Network lifetime/visuals only. Slowdown is delegated to the teammate's MudZone.
    [RequireComponent(typeof(NetworkIdentity), typeof(global::MudZone))]
    public sealed class ThrownMudZone : NetworkBehaviour
    {
        [SerializeField, Min(0.1f)] private float radius = 2f;
        [SerializeField, Min(0.1f)] private float lifetime = 5f;
        [SerializeField, Range(0f, 1f)] private float speedMultiplier = 0.5f;
        [SerializeField] private Material mudMaterial;
        [SyncVar] private Vector3 surfaceNormal = Vector3.up;
        [SyncVar] private double expiresAt;
        private Material ownedMaterial;

        [Server]
        public void ServerInitialize(Vector3 normal)
        {
            surfaceNormal = normal.normalized;
            expiresAt = NetworkTime.time + lifetime;
            ConfigureArea();
        }
        private void ConfigureArea()
        {
            GetComponent<global::MudZone>().ConfigureThrownArea(speedMultiplier, radius, surfaceNormal);
        }
        public override void OnStartClient()
        {
            ConfigureArea();
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Thrown Mud Surface";
            disc.transform.SetParent(transform, false);
            disc.transform.localRotation = Quaternion.FromToRotation(Vector3.up, surfaceNormal);
            disc.transform.localScale = new Vector3(radius * 2f, 0.015f, radius * 2f);
            var collider = disc.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            if (mudMaterial != null)
                disc.GetComponent<Renderer>().sharedMaterial = mudMaterial;
            else
            {
                Shader shader = Shader.Find("Standard");
                if (shader != null)
                {
                    ownedMaterial = new Material(shader);
                    ownedMaterial.color = new Color(0.24f, 0.12f, 0.045f);
                    disc.GetComponent<Renderer>().sharedMaterial = ownedMaterial;
                }
            }
        }
        private void Update()
        {
            if (isServer && (!MatchRoundController.ServerRoundActive || NetworkTime.time >= expiresAt))
                NetworkServer.Destroy(gameObject);
        }
        private void OnDestroy()
        {
            if (ownedMaterial != null) Destroy(ownedMaterial);
        }
    }
}
