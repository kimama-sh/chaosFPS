using System.Collections.Generic;
using Mirror;
using UnityEngine;
using ChaosFPS.Body;
using ChaosFPS.Networking;

public sealed class BodyFireRequest : NetworkBehaviour
{
    private void Update()
    {
        if (!isLocalPlayer ||
            !Application.isFocused ||
            NetworkLobbyPanel.IsTyping)
        {
            return;
        }

        if (!BodyControlModePanel.UsesHand &&
            BodyControlModePanel.Selected == BodyControlModePanel.Equipment.Gun &&
            Input.GetKeyDown(KeyCode.R))
            RequestReload();
    }

    private bool CanRequestWeaponAction()
    {
        return isLocalPlayer &&
               !MatchRoundHud.ExitMenuOpen &&
               TryGetComponent<NetworkPlayerRoleState>(out var player) &&
               player.Role == PlayerRole.Body &&
               player.IsMatchStarted &&
               MatchRoundController.LocalRoundActive;
    }

    public void RequestHeldEquipment(BodyControlModePanel.Equipment selected)
    {
        if (CanRequestWeaponAction())
            CmdSetHeldEquipment(selected);
    }

    [Command]
    private void CmdSetHeldEquipment(BodyControlModePanel.Equipment selected)
    {
        if (!System.Enum.IsDefined(typeof(BodyControlModePanel.Equipment), selected))
            return;

        if (TryGetServerWeapon(out _, out var shooter, out _))
            shooter.ServerSetHeldEquipment(selected);
    }

    public void RequestFire(Vector3 direction)
    {
        if (CanRequestWeaponAction())
            CmdRequestFire(direction);
    }

    public void RequestReload()
    {
        if (CanRequestWeaponAction())
            CmdRequestReload();
    }

    public void RequestScope()
    {
        if (CanRequestWeaponAction())
            CmdRequestScope();
    }

    [Command]
    private void CmdRequestScope()
    {
        if (TryGetServerWeapon(out _, out var shooter, out _))
            shooter.ServerActivateScope();
    }
    public void RequestGrenade(Vector3 direction, bool tearGas = false)
    {
        if (CanRequestWeaponAction()) CmdRequestGrenade(direction, tearGas);
    }

    [Command]
    private void CmdRequestGrenade(Vector3 direction, bool tearGas)
    {
        if (!TryGetServerWeapon(out _, out var shooter, out var weapon) || weapon.IsReloading)
        {
            TargetGrenadeResult(connectionToClient, false, "Cannot throw now");
            return;
        }
        var origin = shooter.FireOrigin != null ? shooter.FireOrigin.ShotOrigin : null;
        if (origin == null || !(direction.sqrMagnitude > 0.99f && direction.sqrMagnitude < 1.01f) ||
            Vector3.Dot(origin.forward, direction) <= 0f)
        {
            TargetGrenadeResult(connectionToClient, false, "Invalid throw direction");
            return;
        }
        if (!shooter.TryGetComponent<TeamGrenadeState>(out var stock))
            return;

        var prefab = tearGas ? stock.TearGasPrefab : stock.Prefab;
        if (prefab == null || prefab.GetComponent<NetworkIdentity>().assetId == 0)
        {
            TargetGrenadeResult(connectionToClient, false, "Throwable prefab is not configured");
            return;
        }

        float spawnRadius = prefab.GetComponent<SphereCollider>().radius *
            Mathf.Abs(prefab.transform.localScale.x);
        foreach (var obstacle in Physics.OverlapSphere(origin.position, spawnRadius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!obstacle.transform.IsChildOf(shooter.transform))
            {
                TargetGrenadeResult(connectionToClient, false, "Throw origin is blocked");
                return;
            }
        }
        bool consumed = tearGas ? stock.ServerTryConsumeTearGas() : stock.ServerTryConsume();
        if (!consumed)
        {
            TargetGrenadeResult(connectionToClient, false, "No stock / wait briefly");
            return;
        }

        var projectile = Instantiate(prefab, origin.position, Quaternion.LookRotation(direction));
        projectile.ServerInitialize(direction, shooter, this);
        NetworkServer.Spawn(projectile.gameObject);
        shooter.RpcPlayGrenadeThrow();
        TargetGrenadeResult(connectionToClient, true, tearGas ? "Tear gas thrown" : "Grenade thrown");
    }

    [TargetRpc]
    private void TargetGrenadeResult(NetworkConnectionToClient recipient, bool accepted, string message)
    {
        BodyControlModePanel.GrenadeResult(accepted, message);
    }

    [Server]
    public void ServerGrenadeFeedback(ChaosTeam team, uint targetNetId,
        int previousHp, int currentHp, int maxHp)
    {
        SendHeadFeedback(team, targetNetId, previousHp, currentHp, maxHp);
    }

    public void RequestMudBall(Vector3 direction)
    {
        if (CanRequestWeaponAction()) CmdRequestMudBall(direction);
    }
    [Command]
    private void CmdRequestMudBall(Vector3 direction)
    {
        if (!TryGetServerWeapon(out _, out var shooter, out var weapon) || weapon.IsReloading)
        {
            TargetMudResult(connectionToClient, "Cannot throw now");
            return;
        }
        var origin = shooter.FireOrigin != null ? shooter.FireOrigin.ShotOrigin : null;
        if (origin == null || !(direction.sqrMagnitude > 0.99f && direction.sqrMagnitude < 1.01f) ||
            Vector3.Dot(origin.forward, direction) <= 0f) return;
        if (!shooter.TryGetComponent<TeamMudState>(out var stock) || stock.BallPrefab == null ||
            stock.ZonePrefab == null || stock.BallPrefab.GetComponent<NetworkIdentity>().assetId == 0 ||
            stock.ZonePrefab.GetComponent<NetworkIdentity>().assetId == 0)
        {
            TargetMudResult(connectionToClient, "Mud prefabs are not configured");
            return;
        }
        if (!stock.CanThrow)
        {
            TargetMudResult(connectionToClient, "No mud balls / wait briefly");
            return;
        }
        float radius = stock.BallPrefab.GetComponent<SphereCollider>().radius *
            Mathf.Abs(stock.BallPrefab.transform.localScale.x);
        foreach (var obstacle in Physics.OverlapSphere(origin.position, radius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!obstacle.transform.IsChildOf(shooter.transform))
            {
                TargetMudResult(connectionToClient, "Throw origin is blocked");
                return;
            }
        }
        var ball = Instantiate(stock.BallPrefab, origin.position, Quaternion.LookRotation(direction));
        ball.ServerInitialize(direction, shooter, stock.ZonePrefab);
        NetworkServer.Spawn(ball.gameObject);
        stock.ServerConsume();
        shooter.RpcPlayGrenadeThrow();
        Debug.Log($"[Mud] Thrown by {shooter.Team}; remaining {stock.Remaining}/2", this);
        TargetMudResult(connectionToClient, "Mud ball thrown");
    }
    [TargetRpc]
    private void TargetMudResult(NetworkConnectionToClient recipient, string message)
    {
        BodyControlModePanel.MudResult(message);
    }

    // Commandを受け取ったプレイヤーの役割とチームをサーバーで再確認。
    // 요청한 플레이어의 역할과 팀을 서버에서 다시 확인.
    private bool TryGetServerWeapon(
        out NetworkPlayerRoleState player,
        out TeamCharacterNetworkController shooter,
        out TeamShotgunState weapon)
    {
        shooter = null;
        weapon = null;

        if (!TryGetComponent(out player) ||
            player.Role != PlayerRole.Body ||
            !player.IsMatchStarted ||
            !MatchRoundController.ServerRoundActive ||
            (player.Team != ChaosTeam.TeamA &&
             player.Team != ChaosTeam.TeamB))
        {
            return false;
        }

        shooter = TeamCharacterNetworkController.FindServerTeam(player.Team);

        return shooter != null &&
               shooter.Health != null &&
               !shooter.Health.IsDead &&
               shooter.TryGetComponent(out weapon);
    }

    [Command]
    private void CmdRequestReload()
    {
        if (!TryGetServerWeapon(out _, out var shooter, out var weapon) ||
            !weapon.ServerTryStartReload())
            return;

        shooter.RpcPlayShotgunReload();
    }

    [Command]
    private void CmdRequestFire(Vector3 direction)
    {
        if (!TryGetServerWeapon(
                out var player, out var shooter, out var weapon))
        {
            return;
        }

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

        if (shooter.TryGetComponent<TeamMudState>(out var mud) && mud.IsJammed)
        {
            TargetMudResult(connectionToClient, "Muzzle blocked by mud");
            return;
        }

        // 탄약, 장전 상태, 발사 간격은 팀 무기에서 확인.
        if (!weapon.ServerTryConsumeShot())
            return;

        shooter.RpcPlayShotgunFire();

        direction.Normalize();

        Quaternion spreadRotation = Quaternion.LookRotation(direction);
        float spreadRadius = Mathf.Tan(
            TeamShotgunState.SpreadAngle * Mathf.Deg2Rad);

        var hitsByTarget =
            new Dictionary<TeamCharacterNetworkController, int>();

        int blockedPellets = 0;
        int missedPellets = 0;

        // 모든 산탄 판정을 먼저 끝내고 피해를 적용.
        for (int i = 0; i < TeamShotgunState.PelletsPerShot; i++)
        {
            Vector2 spread = Random.insideUnitCircle * spreadRadius;

            Vector3 pelletDirection = spreadRotation *
                new Vector3(spread.x, spread.y, 1f).normalized;

            RaycastHit nearest = default;
            float nearestDistance = float.PositiveInfinity;

            foreach (RaycastHit hit in Physics.RaycastAll(
                         origin.position,
                         pelletDirection,
                         TeamShotgunState.ShotRange,
                         Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Ignore))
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
                missedPellets++;
                continue;
            }

            var target = nearest.collider
                .GetComponentInParent<TeamCharacterNetworkController>();

            if (target == null ||
                target.Team == player.Team ||
                target.Health == null ||
                target.Health.IsDead)
            {
                blockedPellets++;

                Debug.Log(
                    $"[Shotgun] Blocked by {nearest.collider.name}",
                    nearest.collider);

                continue;
            }

            hitsByTarget.TryGetValue(target, out int count);
            hitsByTarget[target] = count + 1;
        }

        int totalHits = 0;

        foreach (var entry in hitsByTarget)
        {
            var target = entry.Key;
            var health = target.Health;

            uint targetNetId = target.netId;
            int previousHp = health.CurrentHealth;
            int maxHp = health.MaxHealth;
            int damage = entry.Value * TeamShotgunState.DamagePerPellet;

            health.TakeDamage(damage);

            int currentHp = health.CurrentHealth;
            totalHits += entry.Value;

            Debug.Log(
                $"[Shotgun] {target.name}: " +
                $"{entry.Value}/{TeamShotgunState.PelletsPerShot} pellets, " +
                $"HP {previousHp} -> {currentHp}/{maxHp}",
                this);

            if (currentHp < previousHp && targetNetId != 0)
            {
                SendHeadFeedback(
                    player.Team, targetNetId,
                    previousHp, currentHp, maxHp);
            }
        }

        Debug.Log(
            $"[Shotgun] Pellets hit: {totalHits}/" +
            $"{TeamShotgunState.PelletsPerShot}  " +
            $"Blocked: {blockedPellets}  Missed: {missedPellets}",
            this);
    }

    [Server]
    private void SendHeadFeedback(
        ChaosTeam team, uint targetNetId,
        int previousHp, int currentHp, int maxHp)
    {
        foreach (var identity in NetworkServer.spawned.Values)
        {
            if (identity == null ||
                !identity.TryGetComponent<NetworkPlayerRoleState>(
                    out var teammate) ||
                teammate.Team != team ||
                teammate.Role != PlayerRole.Head ||
                !teammate.IsMatchStarted ||
                teammate.connectionToClient == null ||
                !identity.TryGetComponent<BodyFireRequest>(
                    out var headFeedback))
            {
                continue;
            }

            headFeedback.TargetShowHit(
                teammate.connectionToClient,
                targetNetId, previousHp, currentHp, maxHp);

            break;
        }
    }

    [TargetRpc]
    private void TargetShowHit(
        NetworkConnectionToClient recipient,
        uint targetNetId, int previousHp, int currentHp, int maxHp)
    {
        // 역할이 변경됐으면 체력바를 표시하지 않음.
        if (!TryGetComponent<NetworkPlayerRoleState>(out var player) ||
            player.Role != PlayerRole.Head ||
            !player.IsMatchStarted)
        {
            return;
        }

        if (!NetworkClient.spawned.TryGetValue(targetNetId, out var target) ||
            !target.TryGetComponent<TeamCharacterNetworkController>(
                out var character) ||
            character.Health == null)
        {
            return;
        }

        var healthBar = FindObjectOfType<EnemyHitHealthBar>();

        if (healthBar != null)
        {
            healthBar.ShowHit(
                character.Health.HealthBarAnchor,
                previousHp, currentHp, maxHp);
        }
    }
}
