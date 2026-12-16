using Mirror;
using UnityEngine;
using ChaosFPS.Networking;

namespace ChaosFPS.Body
{
    [RequireComponent(typeof(TeamCharacterNetworkController))]
    public sealed class TeamShotgunState : NetworkBehaviour
    {
        public const int MagazineCapacity = 2;
        public const int PelletsPerShot = 6;
        public const int DamagePerPellet = 7;

        public const float ShotRange = 50f;
        public const float SpreadAngle = 5f;

        private const double ShotInterval = 0.35;
        private const double ReloadDuration = 1.25;

        [SyncVar] private int roundsInMagazine = MagazineCapacity;
        [SyncVar] private bool isReloading;
        [SyncVar] private double reloadEndsAt;

        private double nextShotTime;
        private TeamCharacterNetworkController character;

        public int RoundsInMagazine => roundsInMagazine;
        public bool IsReloading => isReloading;

        public double ReloadRemaining => isReloading
            ? System.Math.Max(0, reloadEndsAt - NetworkTime.time)
            : 0;

        public float ReloadProgress => Mathf.Clamp01(1f - (float)(ReloadRemaining / ReloadDuration));

        private void Awake()
        {
            character = GetComponent<TeamCharacterNetworkController>();
        }

        public override void OnStartServer()
        {
            ServerResetWeapon();
        }

        private void Update()
        {
            if (!isServer || !isReloading)
                return;

            // 사망하거나 라운드가 끝나면 진행 중인 장전을 취소.
            if (!ServerCanUseWeapon())
            {
                isReloading = false;
                reloadEndsAt = 0;
                return;
            }

            if (NetworkTime.time < reloadEndsAt)
                return;

            roundsInMagazine = MagazineCapacity;
            isReloading = false;
            reloadEndsAt = 0;

            Debug.Log($"[Shotgun] Reloaded: {roundsInMagazine}/2", this);
        }

        private bool ServerCanUseWeapon()
        {
            return character != null &&
                   character.Health != null &&
                   !character.Health.IsDead &&
                   MatchRoundController.ServerRoundActive;
        }

        [Server]
        public bool ServerTryConsumeShot()
        {
            if (!ServerCanUseWeapon() ||
                isReloading ||
                roundsInMagazine <= 0 ||
                NetworkTime.time < nextShotTime)
            {
                return false;
            }

            roundsInMagazine--;
            nextShotTime = NetworkTime.time + ShotInterval;

            Debug.Log($"[Shotgun] Ammo: {roundsInMagazine}/2", this);
            return true;
        }

        [Server]
        public bool ServerTryStartReload()
        {
            if (!ServerCanUseWeapon() ||
                isReloading ||
                roundsInMagazine >= MagazineCapacity)
            {
                return false;
            }

            isReloading = true;
            reloadEndsAt = NetworkTime.time + ReloadDuration;

            Debug.Log("[Shotgun] Reloading...", this);
            return true;
        }

        [Server]
        public void ServerResetWeapon()
        {
            roundsInMagazine = MagazineCapacity;
            isReloading = false;
            reloadEndsAt = 0;
            nextShotTime = 0;
        }
    }
}