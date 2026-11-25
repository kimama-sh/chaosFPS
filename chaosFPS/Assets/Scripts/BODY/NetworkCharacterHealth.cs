using System;
using Mirror;
using UnityEngine;

namespace ChaosFPS.Body
{
    [RequireComponent(typeof(CharacterHealth))]
    public sealed class NetworkCharacterHealth : NetworkBehaviour
    {
        [SyncVar(hook = nameof(OnHealthSynchronized))]
        private int serverHealth;

        private CharacterHealth health;
        private Renderer[] renderers;
        private Collider[] hitboxes;

        private void Awake()
        {
            health = GetComponent<CharacterHealth>();
            renderers = Array.FindAll(GetComponentsInChildren<Renderer>(true), item => item.enabled);
            hitboxes = Array.FindAll(GetComponentsInChildren<Collider>(true), item => item.enabled);
        }

        public override void OnStartServer()
        {
            health.HealthChanged += OnServerHealthChanged;
            OnServerHealthChanged(health.CurrentHealth, health.MaxHealth);
        }

        public override void OnStopServer()
        {
            health.HealthChanged -= OnServerHealthChanged;
        }

        public override void OnStartClient()
        {
            if (!isServer)
                ApplyHealth(serverHealth);
        }

        private void OnServerHealthChanged(int current, int max)
        {
            serverHealth = current;
            SetAlive(current > 0);
        }

        private void OnHealthSynchronized(int previous, int current)
        {
            if (!isServer)
                ApplyHealth(current);
        }

        private void ApplyHealth(int current)
        {
            health.ApplyNetworkHealth(current);
            SetAlive(current > 0);
        }

        private void SetAlive(bool alive)
        {
            foreach (Renderer item in renderers)
                item.enabled = alive;
            foreach (Collider item in hitboxes)
                item.enabled = alive;
        }
    }
}
