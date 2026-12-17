using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Rendering;
using ChaosFPS.Networking;
using Equipment = BodyControlModePanel.Equipment;

namespace ChaosFPS.Body
{
    public sealed class BodyAim : MonoBehaviour
    {
        private const float GrenadeThrowDuration = 0.45f;
        private const float ScopeRaiseDuration = 0.25f;
        private static readonly Vector3 FirstPersonItemPosition = new Vector3(0.23f, -0.18f, 0.48f);
        private static readonly Quaternion ScopeForwardRotation =
            Quaternion.FromToRotation(Vector3.left, Vector3.forward);

        [SerializeField] private PartRotationController partRotation;
        [SerializeField] private Camera bodyCamera;
        [SerializeField] private GameObject weaponViewRoot;
        [SerializeField] private GameObject weaponWorldRoot;
        [SerializeField] private GameObject heldGrenade;
        [SerializeField] private GameObject heldMudBall;
        [SerializeField] private GameObject heldTearGas;
        [SerializeField] private GameObject heldScope;
        [SerializeField] private Transform characterModel;
        [SerializeField] private TwoBoneIKConstraint leftArmIK;
        [SerializeField] private Transform rightHandTarget;
        [SerializeField] private Transform leftHandTarget;
        [SerializeField] private Transform leftHandReloadTarget;
        [SerializeField, Min(0f)] private float turnSpeed = 90f;

        private TeamShotgunState shotgun;
        private TeamCharacterNetworkController teamCharacter;
        private TeamGrenadeState grenades;
        private bool localWeaponView;
        private Equipment heldEquipment = Equipment.Gun;
        private TeamMudState mudStock;
        private Transform firstPersonMudBall;
        private Transform firstPersonTearGas;
        private Transform firstPersonScope;
        private Renderer[] worldWeaponRenderers;
        private Renderer[] characterRenderers;
        private ShadowCastingMode[] savedShadowModes;
        private bool characterHiddenForCamera;
        private Transform firstPersonGrenade;
        private Vector3 rightHandGripPosition;
        private Transform scopeModel;
        private Quaternion scopeRestRotation;
        private float leftArmGripWeight;
        private float grenadeThrowEndsAt;
        private Vector3 leftHandGripPosition;
        private Quaternion leftHandGripRotation;

        public Vector2 AimViewport { get; private set; } = new Vector2(0.5f, 0.5f);
        public Camera ViewCamera => bodyCamera;

        private void Awake()
        {
            ConfigureEquipmentLayers();
            shotgun = GetComponentInParent<TeamShotgunState>();
            teamCharacter = GetComponentInParent<TeamCharacterNetworkController>();
            grenades = GetComponentInParent<TeamGrenadeState>();
            mudStock = GetComponentInParent<TeamMudState>();
            if (weaponWorldRoot != null)
                worldWeaponRenderers = weaponWorldRoot.GetComponentsInChildren<Renderer>(true);
            if (characterModel != null)
            {
                characterRenderers = characterModel.GetComponentsInChildren<Renderer>(true);
                savedShadowModes = new ShadowCastingMode[characterRenderers.Length];
            }
            if (rightHandTarget != null)
                rightHandGripPosition = rightHandTarget.localPosition;
            if (heldScope != null && heldScope.transform.childCount > 0)
            {
                scopeModel = heldScope.transform.GetChild(0);
                scopeRestRotation = scopeModel.localRotation;
            }
            if (leftArmIK != null)
                leftArmGripWeight = leftArmIK.weight;
            if (leftHandTarget == null) return;

            leftHandGripPosition = leftHandTarget.localPosition;
            leftHandGripRotation = leftHandTarget.localRotation;
        }

        private void ConfigureEquipmentLayers()
        {
            // BODY cameras exclude RemoteCharacter; HEAD and debug cameras include it.
            // Equipment has separate model roots, so it does not inherit the mannequin's layer.
            int worldLayer = LayerMask.NameToLayer("RemoteCharacter");
            if (worldLayer >= 0)
            {
                SetVisualLayer(weaponWorldRoot, worldLayer);
                SetVisualLayer(heldGrenade, worldLayer);
                SetVisualLayer(heldMudBall, worldLayer);
                SetVisualLayer(heldTearGas, worldLayer);
                SetVisualLayer(heldScope, worldLayer);
            }
            SetVisualLayer(weaponViewRoot, 0);
        }

        private static void SetVisualLayer(GameObject root, int layer)
        {
            if (root == null) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                renderer.gameObject.layer = layer;
        }

        private void OnEnable()
        {
            Camera.onPreCull += HideCharacterForBodyCamera;
            Camera.onPostRender += RestoreCharacterAfterBodyCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= HideCharacterForBodyCamera;
            Camera.onPostRender -= RestoreCharacterAfterBodyCamera;
            RestoreCharacterAfterBodyCamera(bodyCamera);
        }

        private void HideCharacterForBodyCamera(Camera camera)
        {
            if (!localWeaponView || camera != bodyCamera ||
                characterRenderers == null || characterHiddenForCamera) return;

            characterHiddenForCamera = true;
            for (int i = 0; i < characterRenderers.Length; i++)
            {
                var renderer = characterRenderers[i];
                if (renderer == null) continue;
                savedShadowModes[i] = renderer.shadowCastingMode;
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        private void RestoreCharacterAfterBodyCamera(Camera camera)
        {
            if (camera != bodyCamera || !characterHiddenForCamera) return;

            characterHiddenForCamera = false;
            for (int i = 0; i < characterRenderers.Length; i++)
            {
                if (characterRenderers[i] != null)
                    characterRenderers[i].shadowCastingMode = savedShadowModes[i];
            }
        }

        private void Update()
        {
            UpdateWeaponViewVisibility();
            UpdateGrenadePose();
            if (shotgun == null || leftHandTarget == null || leftHandReloadTarget == null) return;

            float progress = shotgun.ReloadProgress;
            float reach = Mathf.InverseLerp(0.15f, 0.42f, progress);
            float returnToGrip = 1f - Mathf.InverseLerp(0.65f, 0.92f, progress);
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(reach, returnToGrip));

            // Both wrist poses are children of the animated shotgun Control bone.
            leftHandTarget.localPosition = Vector3.Lerp(
                leftHandGripPosition, leftHandReloadTarget.localPosition, weight);
            leftHandTarget.localRotation = Quaternion.Slerp(
                leftHandGripRotation, leftHandReloadTarget.localRotation, weight);
        }

        public void SetLocalWeaponView(bool firstPerson)
        {
            localWeaponView = firstPerson;
            UpdateWeaponViewVisibility();
            UpdateWorldWeaponVisibility();
        }

        public void SetHeldEquipmentView(Equipment selected)
        {
            if (heldEquipment == selected) return;

            heldEquipment = selected;
            UpdateWorldWeaponVisibility();
        }

        private void UpdateWorldWeaponVisibility()
        {
            if (weaponWorldRoot != null)
                weaponWorldRoot.SetActive(!localWeaponView);

            if (worldWeaponRenderers != null)
            {
                foreach (var renderer in worldWeaponRenderers)
                    renderer.forceRenderingOff = heldEquipment != Equipment.Gun;
            }

            UpdateGrenadePose();
        }

        public void PlayGrenadeThrow()
        {
            grenadeThrowEndsAt = Time.time + GrenadeThrowDuration;
            UpdateGrenadePose();
        }

        private void UpdateGrenadePose()
        {
            bool holdingThrowable = !localWeaponView &&
                (heldEquipment == Equipment.Grenade || heldEquipment == Equipment.MudBall ||
                 heldEquipment == Equipment.TearGas);
            bool holdingScope = !localWeaponView && heldEquipment == Equipment.Scope;
            bool holdingItem = holdingThrowable || holdingScope;

            float remaining = Mathf.Max(0f, grenadeThrowEndsAt - Time.time);
            bool showHeldItem = holdingThrowable && remaining == 0f;

            SetVisible(heldGrenade, showHeldItem && heldEquipment == Equipment.Grenade &&
                grenades != null && grenades.Remaining > 0);
            SetVisible(heldMudBall, showHeldItem && heldEquipment == Equipment.MudBall &&
                mudStock != null && mudStock.Remaining > 0);
            SetVisible(heldTearGas, showHeldItem && heldEquipment == Equipment.TearGas &&
                grenades != null && grenades.TearGasRemaining > 0);
            SetVisible(heldScope, holdingScope && CanShowScope);

            if (leftArmIK != null)
                leftArmIK.weight = holdingItem ? 0f : leftArmGripWeight;

            if (rightHandTarget == null) return;

            if (!holdingItem)
            {
                rightHandTarget.localPosition = rightHandGripPosition;
                return;
            }

            float followThrough = holdingThrowable
                ? Mathf.SmoothStep(0f, 1f, remaining / GrenadeThrowDuration)
                : 0f;
            Vector3 handPosition = new Vector3(0.31f, -0.56f, 0.29f) +
                new Vector3(-0.06f, 0.23f, 0.29f) * followThrough;
            if (holdingScope)
                handPosition = Vector3.Lerp(handPosition, new Vector3(0.15f, -0.12f, 0.27f),
                    ScopeRaiseWeight);
            rightHandTarget.position = transform.TransformPoint(handPosition);
        }

        private void LateUpdate()
        {
            if (scopeModel == null || !heldScope.activeInHierarchy) return;

            Quaternion forwardInHand = Quaternion.Inverse(scopeModel.parent.rotation) *
                transform.rotation * ScopeForwardRotation;
            scopeModel.localRotation = Quaternion.Slerp(scopeRestRotation, forwardInHand, ScopeRaiseWeight);
        }

        private bool CanShowScope => teamCharacter != null &&
            (teamCharacter.ScopeRemaining > 0 || teamCharacter.IsScopeActive);

        private float ScopeRaiseWeight
        {
            get
            {
                if (teamCharacter == null || !teamCharacter.IsScopeActive) return 0f;

                float remaining = teamCharacter.ScopeTimeRemaining;
                float elapsed = TeamCharacterNetworkController.ScopeDuration - remaining;
                return Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(Mathf.Min(elapsed, remaining) / ScopeRaiseDuration));
            }
        }

        private void UpdateWeaponViewVisibility()
        {
            var selected = BodyControlModePanel.Selected;
            SetVisible(weaponViewRoot, localWeaponView && selected == Equipment.Gun);

            bool showHeldItem = localWeaponView && Time.time >= grenadeThrowEndsAt;

            UpdateFirstPersonItem(ref firstPersonGrenade, heldGrenade,
                showHeldItem && selected == Equipment.Grenade &&
                grenades != null && grenades.Remaining > 0);

            UpdateFirstPersonItem(ref firstPersonMudBall, heldMudBall,
                showHeldItem && selected == Equipment.MudBall &&
                mudStock != null && mudStock.Remaining > 0);
            UpdateFirstPersonItem(ref firstPersonTearGas, heldTearGas,
                showHeldItem && selected == Equipment.TearGas &&
                grenades != null && grenades.TearGasRemaining > 0);
            UpdateFirstPersonItem(ref firstPersonScope, heldScope,
                localWeaponView && selected == Equipment.Scope && CanShowScope);
            if (firstPersonScope != null && firstPersonScope.gameObject.activeSelf)
            {
                float raiseWeight = ScopeRaiseWeight;
                firstPersonScope.localPosition = FirstPersonItemPosition +
                    new Vector3(-0.07f, 0.10f, 0f) * raiseWeight;
                firstPersonScope.localRotation = Quaternion.Slerp(
                    Quaternion.identity, ScopeForwardRotation, raiseWeight);
            }
        }

        private void UpdateFirstPersonItem(ref Transform visual, GameObject heldItem, bool show)
        {
            if (show && visual == null && heldItem != null &&
                heldItem.transform.childCount > 0 && bodyCamera != null)
            {
                var model = heldItem.transform.GetChild(0);
                visual = Instantiate(model, bodyCamera.transform);
                // The source is a world-held model on RemoteCharacter. The local copy
                // must remain visible to its owning BODY camera.
                SetVisualLayer(visual.gameObject, 0);
                visual.name = "FirstPerson" + heldItem.name;
                visual.localPosition = FirstPersonItemPosition;
                visual.localRotation = Quaternion.identity;
                visual.localScale = model.lossyScale;
            }

            if (visual != null)
                SetVisible(visual.gameObject, show);
        }

        private static void SetVisible(GameObject target, bool visible)
        {
            if (target != null && target.activeSelf != visible)
                target.SetActive(visible);
        }

        public void PlayShotgunAnimation(string state)
        {
            var root = localWeaponView ? weaponViewRoot : weaponWorldRoot;

            if (root == null || !root.activeInHierarchy)
                return;

            var animator = root.GetComponentInChildren<Animator>();
            int stateHash = Animator.StringToHash(state);
            if (animator != null && animator.HasState(0, stateHash))
                animator.Play(stateHash, 0, 0f);
        }

        public void Turn(float input, float deltaTime)
        {
            float degrees = Mathf.Clamp(input, -1f, 1f) * turnSpeed * deltaTime;
            partRotation.RotateBody(degrees);
            AlignToBody();
        }

        // Mouse input and hand tracking both supply bottom-left-origin viewport coordinates.
        public void SetAim(Vector2 viewportPosition)
        {
            AimViewport = new Vector2(
                Mathf.Clamp01(viewportPosition.x), Mathf.Clamp01(viewportPosition.y));
        }

        public Ray GetAimRay()
        {
            Vector3 direction = bodyCamera.ViewportPointToRay(AimViewport).direction;
            return new Ray(bodyCamera.transform.position, direction);
        }

        public void AlignToBody()
        {
            transform.rotation = Quaternion.Euler(0f, partRotation.BodyYaw, 0f);
        }
    }
}
