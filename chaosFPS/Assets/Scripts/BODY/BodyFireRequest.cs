using Mirror;
using UnityEngine;
using ChaosFPS.Body;
using ChaosFPS.Networking;

public sealed class BodyFireRequest : NetworkBehaviour
{
    private const float ShotRange = 50f;
    private const int ShotDamage = 10;
    private const double ShotInterval = 0.35;

    private double nextShotTime;

    public void RequestFire(Vector3 direction)
    {
        if (!isLocalPlayer ||
            !TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Body ||
            !player.IsMatchStarted ||
            !MatchRoundController.LocalRoundActive)
        {
            return;
        }

        CmdRequestFire(direction);
    }

    [Command]
    private void CmdRequestFire(Vector3 direction)
    {
        if (!TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Body ||
            (player.Team != ChaosTeam.TeamA && player.Team != ChaosTeam.TeamB) ||
            !player.IsMatchStarted ||
            !MatchRoundController.ServerRoundActive ||
            NetworkTime.time < nextShotTime)
        {
            return;
        }

        var shooter = TeamCharacterNetworkController.FindServerTeam(player.Team);
        if (shooter == null || shooter.Health == null || shooter.Health.IsDead)
            return;

        Transform origin = shooter.FireOrigin != null
            ? shooter.FireOrigin.ShotOrigin
            : null;

        float lengthSquared = direction.sqrMagnitude;
        if (origin == null ||
            !(lengthSquared > 0.99f && lengthSquared < 1.01f) ||
            Vector3.Dot(origin.forward, direction) <= 0f)
        {
            return;
        }

        nextShotTime = NetworkTime.time + ShotInterval;

        RaycastHit nearest = default;
        float nearestDistance = float.PositiveInfinity;

        foreach (RaycastHit hit in Physics.RaycastAll(
                     origin.position, direction, ShotRange,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearestDistance ||
                hit.collider.transform.IsChildOf(shooter.transform))
            {
                continue;
            }

            nearest = hit;
            nearestDistance = hit.distance;
        }

        if (nearest.collider == null)
        {
            Debug.Log("[Body] Miss");
            return;
        }

        var target = nearest.collider.GetComponentInParent<TeamCharacterNetworkController>();
        if (target == null || target.Team == player.Team || target.Health == null)
        {
            Debug.Log($"[Body] Blocked by {nearest.collider.name}");
            return;
        }

        var health = target.Health;
        int previousHp = health.CurrentHealth;
        health.TakeDamage(ShotDamage);

        if (health.CurrentHealth >= previousHp)
            return;

        Debug.Log($"[Body] Target hit ¡¤ HP {health.CurrentHealth}/{health.MaxHealth}");

        foreach (var identity in NetworkServer.spawned.Values)
        {
            if (identity == null ||
                !identity.TryGetComponent<NetworkPlayerRoleState>(out var teammate) ||
                teammate.Team != player.Team ||
                teammate.Role != PlayerRole.Head ||
                teammate.connectionToClient == null ||
                !identity.TryGetComponent<BodyFireRequest>(out var headFeedback))
            {
                continue;
            }

            headFeedback.TargetShowHit(
                teammate.connectionToClient, target.netId,
                previousHp, health.CurrentHealth, health.MaxHealth);
            break;
        }
    }

    [TargetRpc]
    private void TargetShowHit(NetworkConnectionToClient recipient,
        uint targetNetId, int previousHp, int currentHp, int maxHp)
    {
        if (!NetworkClient.spawned.TryGetValue(targetNetId, out var target) ||
            !target.TryGetComponent<CharacterHealth>(out var health))
        {
            return;
        }

        var controls = FindObjectOfType<MapBodyControls>();
        if (controls != null)
            controls.ShowHit(health.HealthBarAnchor, previousHp, currentHp, maxHp);
    }
}