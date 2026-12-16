using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [DisallowMultipleComponent]
    public sealed class TeamGrenadeState : NetworkBehaviour
    {
        public const int Capacity = 2;
        [SerializeField] private GrenadeProjectile grenadePrefab;
        [SyncVar] private int remaining = Capacity;
        private double nextThrowTime;
        public int Remaining => remaining;
        public GrenadeProjectile Prefab => grenadePrefab;
        public bool CanThrow => remaining > 0 && NetworkTime.time >= nextThrowTime;

        public override void OnStartServer() => ServerResetGrenades();

        public override void OnStartClient()
        {
            // Also supports the temporary test manager, which has no spawn list.
            var identity = grenadePrefab != null ? grenadePrefab.GetComponent<NetworkIdentity>() : null;
            if (identity != null && identity.assetId != 0 &&
                !NetworkClient.prefabs.ContainsKey(identity.assetId))
                NetworkClient.RegisterPrefab(grenadePrefab.gameObject);
        }

        [Server]
        public bool ServerTryConsume()
        {
            if (!CanThrow) return false;
            remaining--;
            nextThrowTime = NetworkTime.time + 0.35;
            return true;
        }

        [Server]
        public void ServerResetGrenades()
        {
            remaining = Capacity;
            nextThrowTime = 0;
        }
    }
}
