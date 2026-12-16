using ChaosFPS.Networking;
using Mirror;
using System.Collections.Generic;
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
        private Mesh surfaceMesh;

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
            var disc = new GameObject("Thrown Mud Surface");
            disc.transform.SetParent(transform, false);
            surfaceMesh = CreateSurfaceMesh();
            disc.AddComponent<MeshFilter>().sharedMesh = surfaceMesh;
            var renderer = disc.AddComponent<MeshRenderer>();
            if (mudMaterial != null)
                renderer.sharedMaterial = mudMaterial;
            else
            {
                Shader shader = Shader.Find("Standard");
                if (shader != null)
                {
                    ownedMaterial = new Material(shader);
                    ownedMaterial.color = new Color(0.24f, 0.12f, 0.045f);
                    renderer.sharedMaterial = ownedMaterial;
                }
            }
        }
        private Mesh CreateSurfaceMesh()
        {
            const int resolution = 16;
            const int stride = resolution + 1;
            const float probeHeight = 0.35f;
            var vertices = new Vector3[stride * stride];
            var valid = new bool[vertices.Length];
            var triangles = new List<int>();

            for (int z = 0; z < stride; z++)
            for (int x = 0; x < stride; x++)
            {
                int index = z * stride + x;
                var offset = new Vector3((2f * x / resolution - 1f) * radius, 0f,
                    (2f * z / resolution - 1f) * radius);
                if (offset.sqrMagnitude > radius * radius)
                    continue;

                offset.y = -Vector3.Dot(offset, surfaceNormal) / Mathf.Max(0.6f, surfaceNormal.y);
                Vector3 start = transform.position + offset + Vector3.up * probeHeight;
                float closest = float.PositiveInfinity;
                foreach (var hit in Physics.RaycastAll(start, Vector3.down, probeHeight * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.normal.y < 0.6f || hit.distance >= closest ||
                        hit.collider.GetComponentInParent<TeamCharacterNetworkController>() != null ||
                        hit.collider.GetComponentInParent<MudBallProjectile>() != null ||
                        hit.collider.GetComponentInParent<GrenadeProjectile>() != null)
                        continue;

                    closest = hit.distance;
                    vertices[index] = transform.InverseTransformPoint(hit.point + hit.normal * 0.035f);
                    valid[index] = true;
                }
            }

            void AddTriangle(int a, int b, int c)
            {
                if (!valid[a] || !valid[b] || !valid[c])
                    return;
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                int a = z * stride + x;
                AddTriangle(a, a + stride, a + 1);
                AddTriangle(a + 1, a + stride, a + stride + 1);
            }

            var mesh = new Mesh { name = "Thrown Mud Ground Surface" };
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private void Update()
        {
            if (isServer && (!MatchRoundController.ServerRoundActive || NetworkTime.time >= expiresAt))
                NetworkServer.Destroy(gameObject);
        }
        private void OnDestroy()
        {
            if (ownedMaterial != null) Destroy(ownedMaterial);
            if (surfaceMesh != null) Destroy(surfaceMesh);
        }
    }
}
