using Mirror;
using UnityEngine;

namespace ChaosFPS.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkIdentity))]
    public sealed class NetworkPlayerPersistence : NetworkBehaviour
    {
        public override void OnStartServer()
        {
            DontDestroyOnLoad(gameObject);

            Debug.Log($"[Persistence] Server: {gameObject.name}");
        }

        public override void OnStartClient()
        {
            DontDestroyOnLoad(gameObject);

            Debug.Log($"[Persistence] Client: {gameObject.name}");
        }
    }
}