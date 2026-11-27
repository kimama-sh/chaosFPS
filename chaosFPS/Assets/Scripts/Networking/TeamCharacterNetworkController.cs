using Mirror;
using UnityEngine;
using ChaosFPS.Body;

namespace ChaosFPS.Networking
{
    public sealed class TeamCharacterNetworkController : NetworkBehaviour
    {
        [Header("Local Head View")]
        [SerializeField]
        private Camera headCamera;

        private Camera previousMainCamera;
        private AudioListener previousMainAudioListener;
        private RoleCameraController integrationView;
        private GameObject partDirectionHud;

        private bool previousMainCameraWasEnabled;
        private bool previousMainAudioListenerWasEnabled;

        [Header("Server setup")]
        [SerializeField]
        private ChaosTeam configuredTeam = ChaosTeam.Unassigned;

        [SyncVar]
        private ChaosTeam synchronizedTeam = ChaosTeam.Unassigned;

        [Header("Head settings")]
        [SerializeField, Min(0f)]
        private float headYawSpeed = 120f;

        [Header("Character references")]
        [SerializeField]
        private PartRotationController partRotation;

        [SerializeField]
        private LegMovement legMovement;

        [SerializeField]
        private BodyAim bodyAim;

        [SerializeField]
        private BodyMapFireOrigin fireOrigin;

        [SerializeField]
        private CharacterHealth health;

        [SyncVar(hook = nameof(OnSynchronizedHeadYawChanged))]
        private float synchronizedHeadYaw;

        // 유효한 몸통 각도는 0 이상이다. -1은 아직 각도를 받기 전이다.
        [SyncVar]
        private float synchronizedBodyYaw = -1f;

        [SyncVar(hook = nameof(OnSynchronizedHeadPitchChanged))]
        private float synchronizedHeadPitch;

        [Server]
        public void ServerApplyBodyYawInput(float input, float deltaTime)
        {
            if (bodyAim != null)
                bodyAim.Turn(input, deltaTime);
        }

        private void Update()
        {
            if (isClient &&
                !isServer &&
                partRotation != null &&
                synchronizedBodyYaw >= 0f)
            {
                partRotation.SetBodyYaw(synchronizedBodyYaw);
            }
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

        public ChaosTeam Team => synchronizedTeam;
        public PartRotationController PartRotation => partRotation;
        public LegMovement LegMovement => legMovement;
        public BodyAim BodyAim => bodyAim;
        public BodyMapFireOrigin FireOrigin => fireOrigin;
        public CharacterHealth Health => health;

        private void Awake()
        {
            if (partRotation == null)
                partRotation = GetComponent<PartRotationController>();

            if (legMovement == null)
                legMovement = GetComponent<LegMovement>();

            if (bodyAim == null)
                bodyAim = GetComponentInChildren<BodyAim>(true);

            if (fireOrigin == null)
                fireOrigin = GetComponent<BodyMapFireOrigin>();

            if (health == null)
                health = GetComponent<CharacterHealth>();
        }

        public void SetLocalHeadView(bool active)
        {
            if (headCamera == null)
            {
                SetDirectionHudActive(false);

                if (active)
                {
                    Debug.LogError(
                        $"[{name}] Head Camera reference is missing.",
                        this
                    );
                }

                return;
            }

            SetDirectionHudActive(active);

            AudioListener headListener =
                headCamera.GetComponent<AudioListener>();

            if (active)
            {
                foreach (var controller
                         in FindObjectsOfType<RoleCameraController>())
                {
                    if (!controller.isActiveAndEnabled ||
                        controller.gameObject.scene != gameObject.scene)
                    {
                        continue;
                    }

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

                    if (currentMainCamera != null &&
                        currentMainCamera != headCamera)
                    {
                        previousMainCamera = currentMainCamera;
                        previousMainCameraWasEnabled =
                            currentMainCamera.enabled;

                        previousMainAudioListener =
                            currentMainCamera.GetComponent<AudioListener>();

                        previousMainAudioListenerWasEnabled =
                            previousMainAudioListener != null &&
                            previousMainAudioListener.enabled;

                        currentMainCamera.enabled = false;

                        if (previousMainAudioListener != null)
                        {
                            previousMainAudioListener.enabled = false;
                        }
                    }
                }

                headCamera.enabled = true;

                if (headListener != null)
                    headListener.enabled = true;

                return;
            }

            headCamera.enabled = false;

            if (headListener != null)
                headListener.enabled = false;

            if (previousMainCamera != null)
            {
                previousMainCamera.enabled =
                    previousMainCameraWasEnabled;

                if (previousMainAudioListener != null)
                {
                    previousMainAudioListener.enabled =
                        previousMainAudioListenerWasEnabled;
                }
            }

            previousMainCamera = null;
            previousMainAudioListener = null;
        }

        private void SetDirectionHudActive(bool active)
        {
            if (!active)
            {
                if (partDirectionHud != null)
                    partDirectionHud.SetActive(false);

                return;
            }

            if (partDirectionHud == null && partRotation != null)
                partDirectionHud = PartDirectionHud.Create(partRotation);

            if (partDirectionHud != null)
                partDirectionHud.SetActive(true);
        }

        private void OnDestroy()
        {
            if (partDirectionHud != null)
                Destroy(partDirectionHud);
        }

        public static TeamCharacterNetworkController FindClientTeam(
            ChaosTeam requestedTeam)
        {
            if (!NetworkClient.active)
                return null;

            foreach (NetworkIdentity identity in
                     NetworkClient.spawned.Values)
            {
                if (identity == null)
                    continue;

                TeamCharacterNetworkController character =
                    identity.GetComponent<TeamCharacterNetworkController>();

                if (character != null &&
                    character.Team == requestedTeam)
                {
                    return character;
                }
            }

            return null;
        }

        public override void OnStartServer()
        {
            if (configuredTeam != ChaosTeam.TeamA &&
                configuredTeam != ChaosTeam.TeamB)
            {
                Debug.LogError(
                    $"[{name}] Configured Team이 지정되지 않았습니다.",
                    this
                );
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
                Debug.LogError(
                    $"[{name}] PartRotationController가 없습니다.",
                    this
                );
            }

            Debug.Log(
                $"[Server] {name} registered as {Team}",
                this
            );
        }

        public override void OnStartClient()
        {
            ApplySynchronizedHeadRotation();

            Debug.Log(
                $"[Client] {name} received team: {Team}",
                this
            );
        }

        [Server]
        public void ServerApplyHeadYawInput(
            float input,
            float deltaTime)
        {
            if (partRotation == null)
                return;

            input = Mathf.Clamp(input, -1f, 1f);

            float yawDelta = input * headYawSpeed * deltaTime;

            partRotation.RotateHead(yawDelta, 0f);

            synchronizedHeadYaw = partRotation.HeadYaw;
            synchronizedHeadPitch = partRotation.HeadPitch;
        }

        private void OnSynchronizedHeadYawChanged(
            float previous,
            float current)
        {
            if (!isServer)
                ApplySynchronizedHeadRotation();
        }

        private void OnSynchronizedHeadPitchChanged(
            float previous,
            float current)
        {
            if (!isServer)
                ApplySynchronizedHeadRotation();
        }

        private void ApplySynchronizedHeadRotation()
        {
            if (partRotation == null)
                return;

            partRotation.SetHeadRotation(
                synchronizedHeadYaw,
                synchronizedHeadPitch
            );
        }

        public static TeamCharacterNetworkController FindServerTeam(
            ChaosTeam requestedTeam)
        {
            if (!NetworkServer.active)
                return null;

            foreach (NetworkIdentity identity in
                     NetworkServer.spawned.Values)
            {
                if (identity == null)
                    continue;

                TeamCharacterNetworkController character =
                    identity.GetComponent<TeamCharacterNetworkController>();

                if (character != null &&
                    character.Team == requestedTeam)
                {
                    return character;
                }
            }

            return null;
        }
    }
}
