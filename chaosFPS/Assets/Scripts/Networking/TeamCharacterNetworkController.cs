using Mirror;
using UnityEngine;
using ChaosFPS.Body;

namespace ChaosFPS.Networking
{
    public sealed class TeamCharacterNetworkController : NetworkBehaviour
    {
        [Header("Local Head View")]
        [SerializeField] private Camera headCamera;
        private Camera previousMainCamera;
        private AudioListener previousMainAudioListener;
        private RoleCameraController integrationView;
        private bool previousMainCameraWasEnabled;
        private bool previousMainAudioListenerWasEnabled;

        [Header("Server setup")]
        [SerializeField] private ChaosTeam configuredTeam = ChaosTeam.Unassigned;
        [SyncVar] private ChaosTeam synchronizedTeam = ChaosTeam.Unassigned;

        [Header("Head settings")]
        [SerializeField, Min(0f)] private float headYawSpeed = 120f;

        [Header("Character references")]
        [SerializeField] private PartRotationController partRotation;
        [SerializeField] private LegMovement legMovement;
        [SerializeField] private BodyAim bodyAim;
        [SerializeField] private BodyMapFireOrigin fireOrigin;
        [SerializeField] private CharacterHealth health;

        [SyncVar(hook = nameof(OnSynchronizedHeadYawChanged))]
        private float synchronizedHeadYaw;
        [SyncVar] private float synchronizedBodyYaw = -1f;
        [SyncVar(hook = nameof(OnSynchronizedHeadPitchChanged))]
        private float synchronizedHeadPitch;
        [SyncVar]
        private BodyControlModePanel.Equipment heldEquipment = BodyControlModePanel.Equipment.Gun;

        [Server]
        public void ServerSetHeldEquipment(BodyControlModePanel.Equipment selected)
        {
            heldEquipment = selected;
        }

        [ClientRpc]
        public void RpcPlayGrenadeThrow()
        {
            if (bodyAim != null)
                bodyAim.PlayGrenadeThrow();
        }

        [ClientRpc]
        public void RpcPlayShotgunFire()
        {
            if (bodyAim != null)
                bodyAim.PlayShotgunAnimation("Base Layer.Fire");
        }

        [ClientRpc]
        public void RpcPlayShotgunReload()
        {
            if (bodyAim != null)
                bodyAim.PlayShotgunAnimation("Base Layer.Reload");
        }
        public ChaosTeam Team => synchronizedTeam;
        public PartRotationController PartRotation => partRotation;
        public LegMovement LegMovement => legMovement;
        public Camera HeadCamera => headCamera;
        public BodyAim BodyAim => bodyAim;
        public BodyMapFireOrigin FireOrigin => fireOrigin;
        public CharacterHealth Health => health;

        private double legControlsReversedUntil;

        public bool AreLegControlsReversed => NetworkTime.time < legControlsReversedUntil;

        [Server]
        public void ServerApplyTearGas()
        {
            legControlsReversedUntil = NetworkTime.time + 3.0;
        }
        public const int ScopeCapacity = 2;
        public const float ScopeDuration = 3f;
        [SyncVar] private int scopeRemaining = ScopeCapacity;

        public int ScopeRemaining => scopeRemaining;

        [SyncVar] private double scopeActiveUntil;

        public bool IsScopeActive => NetworkTime.time < scopeActiveUntil;
        public float ScopeTimeRemaining => Mathf.Max(0f, (float)(scopeActiveUntil - NetworkTime.time));

        [Server]
        public void ServerActivateScope()
        {
            if (IsScopeActive || scopeRemaining <= 0)
                return;

            scopeRemaining--;
            scopeActiveUntil = NetworkTime.time + ScopeDuration;
        }

        private void Awake()
        {
            if (partRotation == null) partRotation = GetComponent<PartRotationController>();
            if (legMovement == null) legMovement = GetComponent<LegMovement>();
            if (bodyAim == null) bodyAim = GetComponentInChildren<BodyAim>(true);
            if (fireOrigin == null) fireOrigin = GetComponent<BodyMapFireOrigin>();
            if (health == null) health = GetComponent<CharacterHealth>();
        }

        private void Update()
        {
            if (isClient && !isServer && partRotation != null && synchronizedBodyYaw >= 0f)
                partRotation.SetBodyYaw(synchronizedBodyYaw);
            if (isClient && bodyAim != null)
                bodyAim.SetHeldEquipmentView(heldEquipment);
        }

        private void LateUpdate()
        {
            if (partRotation == null || bodyAim == null)
                return;
            if (isServer)
                synchronizedBodyYaw = partRotation.BodyYaw;
            if (isServer || isClient)
                bodyAim.AlignToBody();
        }

        public void SetLocalHeadView(bool active)
        {
            if (headCamera == null)
            {
                if (active) Debug.LogError($"[{name}] Head Camera reference is missing.", this);
                return;
            }

            AudioListener headListener = headCamera.GetComponent<AudioListener>();
            if (active)
            {
                foreach (RoleCameraController controller in FindObjectsOfType<RoleCameraController>())
                {
                    if (!controller.isActiveAndEnabled || controller.gameObject.scene != gameObject.scene)
                        continue;
                    integrationView = controller;
                    integrationView.SetTeamHeadView(headCamera);
                    return;
                }
            }
            else if (integrationView != null)
            {
                integrationView.SetTeamHeadView(null);
                integrationView = null;
                return;
            }

            if (active)
            {
                if (previousMainCamera == null)
                {
                    Camera currentMainCamera = Camera.main;
                    if (currentMainCamera != null && currentMainCamera != headCamera)
                    {
                        previousMainCamera = currentMainCamera;
                        previousMainCameraWasEnabled = currentMainCamera.enabled;
                        previousMainAudioListener = currentMainCamera.GetComponent<AudioListener>();
                        previousMainAudioListenerWasEnabled =
                            previousMainAudioListener != null && previousMainAudioListener.enabled;
                        currentMainCamera.enabled = false;
                        if (previousMainAudioListener != null)
                            previousMainAudioListener.enabled = false;
                    }
                }
                headCamera.enabled = true;
                if (headListener != null) headListener.enabled = true;
                return;
            }

            headCamera.enabled = false;
            if (headListener != null) headListener.enabled = false;
            if (previousMainCamera != null)
                previousMainCamera.enabled = previousMainCameraWasEnabled;
            if (previousMainAudioListener != null)
                previousMainAudioListener.enabled = previousMainAudioListenerWasEnabled;
            previousMainCamera = null;
            previousMainAudioListener = null;
        }

        public static TeamCharacterNetworkController FindClientTeam(ChaosTeam requestedTeam)
        {
            if (!NetworkClient.active)
                return null;
            foreach (NetworkIdentity identity in NetworkClient.spawned.Values)
            {
                if (identity == null) continue;
                TeamCharacterNetworkController character = identity.GetComponent<TeamCharacterNetworkController>();
                if (character != null && character.Team == requestedTeam) return character;
            }
            return null;
        }

        public override void OnStartServer()
        {
            if (configuredTeam != ChaosTeam.TeamA && configuredTeam != ChaosTeam.TeamB)
            {
                Debug.LogError($"[{name}] Configured Team is not assigned.", this);
                return;
            }
            synchronizedTeam = configuredTeam;
            if (partRotation != null)
            {
                synchronizedHeadYaw = partRotation.HeadYaw;
                synchronizedHeadPitch = partRotation.HeadPitch;
            }
            else
            {
                Debug.LogError($"[{name}] PartRotationController is missing.", this);
            }
            Debug.Log($"[Server] {name} registered as {Team}", this);
        }

        public override void OnStartClient()
        {
            ApplySynchronizedHeadRotation();
            Debug.Log($"[Client] {name} received team: {Team}", this);
        }

        [Server]
        public void ServerApplyHeadYawInput(float input, float deltaTime)
        {
            if (partRotation == null) return;
            input = Mathf.Clamp(input, -1f, 1f);
            float yawDelta = input * headYawSpeed * deltaTime;
            partRotation.RotateHead(yawDelta, 0f);
            synchronizedHeadYaw = partRotation.HeadYaw;
            synchronizedHeadPitch = partRotation.HeadPitch;
        }

        [Server]
        public void ServerApplyBodyYawInput(float input, float deltaTime)
        {
            if (bodyAim != null)
                bodyAim.Turn(input, deltaTime);
        }

        [Server]
        public void ServerResetRoundState()
        {
            legControlsReversedUntil = 0;
            scopeActiveUntil = 0;
            scopeRemaining = ScopeCapacity;
            if (partRotation != null)
            {
                partRotation.SetHeadRotation(0f, 0f);
                partRotation.SetBodyYaw(0f);
                synchronizedHeadYaw = 0f;
                synchronizedHeadPitch = 0f;
                synchronizedBodyYaw = 0f;
            }
            if (health != null)
                health.ResetHealth();
            if (legMovement != null)
            {
                legMovement.SetNetworkInputDriven(true);
                legMovement.enabled = true;
            }
            if (bodyAim != null)
                bodyAim.AlignToBody();
            if (TryGetComponent<TeamShotgunState>(out var shotgun))
                shotgun.ServerResetWeapon();
            if (TryGetComponent<TeamGrenadeState>(out var grenades))
                grenades.ServerResetGrenades();
            if (TryGetComponent<TeamMudState>(out var mud))
                mud.ServerResetMud();
        }

        private void OnSynchronizedHeadYawChanged(float previous, float current)
        {
            if (!isServer) ApplySynchronizedHeadRotation();
        }

        private void OnSynchronizedHeadPitchChanged(float previous, float current)
        {
            if (!isServer) ApplySynchronizedHeadRotation();
        }

        private void ApplySynchronizedHeadRotation()
        {
            if (partRotation == null) return;
            partRotation.SetHeadRotation(synchronizedHeadYaw, synchronizedHeadPitch);
        }

        public static TeamCharacterNetworkController FindServerTeam(ChaosTeam requestedTeam)
        {
            if (!NetworkServer.active)
                return null;
            foreach (NetworkIdentity identity in NetworkServer.spawned.Values)
            {
                if (identity == null) continue;
                TeamCharacterNetworkController character = identity.GetComponent<TeamCharacterNetworkController>();
                if (character != null && character.Team == requestedTeam) return character;
            }
            return null;
        }
    }
}
