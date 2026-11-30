using Mirror;
using UnityEngine;
using ChaosFPS.Body;
using ChaosFPS.Networking;


public sealed class BodyFireRequest : NetworkBehaviour
{

    public void RequestFire(Vector3 direction)
    {
        if (isLocalPlayer)
            CmdRequestFire(direction);
    }

    private BodyMapFireOrigin mapFireOrigin;

    public override void OnStartServer()
    {
        mapFireOrigin = FindObjectOfType<BodyMapFireOrigin>();
    }

    [Command]
    private void CmdRequestFire(Vector3 direction)
    {
        NetworkPlayerRoleState roleState = GetComponent<NetworkPlayerRoleState>();

        if (roleState == null ||
            !roleState.IsMatchStarted ||
            roleState.Team == ChaosTeam.Unassigned ||
            roleState.Role != PlayerRole.Body)
        {
            return;
        }


        Transform bodyOrigin = mapFireOrigin != null ? mapFireOrigin.ShotOrigin : null;

        if (mapFireOrigin != null &&
            (bodyOrigin == null || connectionToClient == NetworkServer.localConnection))
            return;

        Vector3 forward = bodyOrigin != null ? bodyOrigin.forward : transform.forward;
        float lengthSquared = direction.sqrMagnitude;

        if (!(lengthSquared > 0.99f && lengthSquared < 1.01f) ||
            Vector3.Dot(forward, direction) <= 0f)
            return;

        Vector3 origin = bodyOrigin != null
            ? bodyOrigin.position
            : transform.position + Vector3.up * 0.25f;

        if (!Physics.Raycast(origin, direction, out RaycastHit hit, 50f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Debug.Log("[Body] Miss");
            return;
        }

        CharacterHealth health = hit.collider.GetComponentInParent<CharacterHealth>();
        if (health == null)
        {
            Debug.Log($"[Body] Blocked by {hit.collider.name}");
            return;
        }

        int previousHp = health.CurrentHealth;
        health.TakeDamage(10);

        // In NetworkMapIntegration the host plays Head and a remote client fires as Body.
        NetworkConnectionToClient hitRecipient = mapFireOrigin != null
            ? NetworkServer.localConnection
            : connectionToClient;

        if (hitRecipient != null &&
            health.CurrentHealth < previousHp &&
            health.TryGetComponent<NetworkIdentity>(out var targetIdentity) &&
            targetIdentity.netId != 0)
        {
            TargetShowHit(hitRecipient, targetIdentity.netId,
                previousHp, health.CurrentHealth, health.MaxHealth);
        }

        Debug.Log($"[Body] Target hit · HP {health.CurrentHealth}/{health.MaxHealth}");
    } // CmdRequestFire 끝

    [TargetRpc]
    private void TargetShowHit(NetworkConnectionToClient recipient,
        uint targetNetId, int previousHp, int currentHp, int maxHp)
    {
        if (!NetworkClient.spawned.TryGetValue(targetNetId, out var target) ||
            !target.TryGetComponent<CharacterHealth>(out var health))
            return;

        var controls = FindObjectOfType<MapBodyControls>();
        if (controls != null)
            controls.ShowHit(health.HealthBarAnchor, previousHp, currentHp, maxHp);
    }
} // BodyFireRequest 클래스 끝