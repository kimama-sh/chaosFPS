using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [DisallowMultipleComponent]
    public sealed class TeamGrenadeState : NetworkBehaviour
    {
        [SyncVar] private int tearGasRemaining = Capacity;

        public int TearGasRemaining => tearGasRemaining;

        [Server]
        public bool ServerTryConsumeTearGas()
        {
            if (tearGasRemaining <= 0 || NetworkTime.time < nextThrowTime)
                return false;

            tearGasRemaining--;
            nextThrowTime = NetworkTime.time + 0.35;
            return true;
        }
        public const int Capacity = 2;
        [SerializeField] private GrenadeProjectile grenadePrefab;
        [SerializeField] private GrenadeProjectile tearGasPrefab;
        public GrenadeProjectile TearGasPrefab => tearGasPrefab;
        [SyncVar] private int remaining = Capacity;
        private double nextThrowTime;
        public int Remaining => remaining;
        public GrenadeProjectile Prefab => grenadePrefab;
        public bool CanThrow => remaining > 0 && NetworkTime.time >= nextThrowTime;

        public override void OnStartServer() => ServerResetGrenades();

        [ClientRpc]
        public void RpcPlayExplosion(Vector3 center, float radius, bool tearGas)
        {
            var prefab = tearGas ? tearGasPrefab : grenadePrefab;
            if (prefab != null)
                prefab.PlayExplosionEffect(center, radius);
        }

        public override void OnStartClient()
        {
            RegisterPrefab(grenadePrefab);
            RegisterPrefab(tearGasPrefab);
        }

        private static void RegisterPrefab(GrenadeProjectile prefab)
        {
            if (prefab == null) return;

            var identity = prefab.GetComponent<NetworkIdentity>();
            if (identity != null && identity.assetId != 0 &&
                !NetworkClient.prefabs.ContainsKey(identity.assetId))
            {
                NetworkClient.RegisterPrefab(prefab.gameObject);
            }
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
            tearGasRemaining = Capacity;
            nextThrowTime = 0;
        }
    }
}
