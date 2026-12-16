

using UnityEngine;

using System.Collections.Generic;

using Mirror;

using ChaosFPS.Networking;



namespace ChaosFPS.Body

{

    [DefaultExecutionOrder(75)]

    public sealed class MapBodyControls : MonoBehaviour

    {

        [SerializeField] private BodyAim aim;

        [SerializeField] private LegInputSource legInput;

        [SerializeField] private Camera mapCamera;

        [SerializeField] private Transform characterModel;

        [SerializeField] private EnemyHitHealthBar hitHealthBar;

        [SerializeField, Min(0f)] private float shotRange = 50f;

        [SerializeField, Range(0f, 30f)] private float pelletSpreadAngle = 5f;

        [SerializeField] private bool offlineHandTest;

        [SerializeField] private BodyHandInput offlineHandInput;



        private const int MagazineCapacity = 2;

        private const int PelletsPerShot = 6;

        private const int DamagePerPellet = 7;

        private const float ReloadDuration = 1.25f;



        private int roundsInMagazine = MagazineCapacity;

        private float reloadEndsAt;



        private bool bodyView;

        private bool legInputWasEnabled;

        private bool mapCameraWasEnabled;

        private Renderer[] playerRenderers;

        private bool[] rendererWasHidden;

        private bool fireRequested;

        private string shotResult;



        private void Awake()

        {

            playerRenderers =

                characterModel.GetComponentsInChildren<Renderer>(true);



            rendererWasHidden =

                new bool[playerRenderers.Length];

        }



        private void Update()

        {

            if (!bodyView ||

                NetworkLobbyPanel.IsTyping ||

                !NetworkPlayerRoleState.LocalMatchStarted)

            {

                return;

            }





            float turn =

                (Input.GetKey(KeyCode.E) ? 1f : 0f)

                - (Input.GetKey(KeyCode.Q) ? 1f : 0f);



            aim.Turn(turn, Time.deltaTime);

            if (!Application.isFocused)

                return;



            if (BodyControlModePanel.UsesHand && offlineHandTest && !NetworkClient.active && !NetworkServer.active &&

                offlineHandInput != null && offlineHandInput.TryReadAim(out var handAim))

            {

                aim.SetAim(handAim);

            }



            if (!NetworkClient.active && !NetworkServer.active)

                UpdateOfflineReload();



            Vector2 mouse = Input.mousePosition;

            if (NetworkLobbyPanel.BlocksAim(mouse) || !aim.ViewCamera.pixelRect.Contains(mouse))

                return;



            fireRequested = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);

        }



        private void LateUpdate()

        {

            if (!fireRequested)

                return;



            fireRequested = false;

            Fire();

        }



        private void OnDisable()

        {

            if (bodyView)

                SetBodyView(false);

        }



        public void SetBodyView(bool enabled)

        {

            if (bodyView == enabled)

                return;



            bodyView = enabled;

            fireRequested = false;

            shotResult = null;



            if (enabled)

            {

                legInputWasEnabled = legInput.enabled;

                mapCameraWasEnabled = mapCamera.enabled;



                aim.AlignToBody();

                aim.SetAim(new Vector2(0.5f, 0.5f));



                for (int i = 0; i < playerRenderers.Length; i++)

                {

                    rendererWasHidden[i] =

                        playerRenderers[i].forceRenderingOff;



                    playerRenderers[i].forceRenderingOff = true;

                }

            }

            else

            {

                if (offlineHandTest && !NetworkClient.active && !NetworkServer.active)

                    offlineHandInput?.StopTracking();

                for (int i = 0; i < playerRenderers.Length; i++)

                {

                    playerRenderers[i].forceRenderingOff =

                        rendererWasHidden[i];

                }

            }



            legInput.enabled =

                !enabled && legInputWasEnabled;



            mapCamera.enabled =

                !enabled && mapCameraWasEnabled;



            aim.ViewCamera.enabled = enabled;

        }



        private void UpdateOfflineReload()

        {

            if (reloadEndsAt > 0f && Time.time >= reloadEndsAt)

            {

                roundsInMagazine = MagazineCapacity;

                reloadEndsAt = 0f;

                shotResult = "Reloaded";

            }



            if (Input.GetKeyDown(KeyCode.R))

                RequestReload();

        }



        public void RequestReload()

        {

            if (!bodyView ||

                NetworkClient.active || NetworkServer.active ||

                reloadEndsAt > 0f ||

                roundsInMagazine >= MagazineCapacity)

            {

                return;

            }



            reloadEndsAt = Time.time + ReloadDuration;

            shotResult = "Reloading";

        }



        private void Fire()

        {

            if (NetworkClient.active || NetworkServer.active)

            {

                var localPlayer = NetworkClient.localPlayer;

                if (localPlayer != null &&

                    localPlayer.TryGetComponent<BodyFireRequest>(out var fireRequest))

                {

                    shotResult = "Fired";

                    fireRequest.RequestFire(aim.GetAimRay().direction);

                }



                return;

            }



            if (reloadEndsAt > 0f)

                return;



            if (roundsInMagazine == 0)

            {

                shotResult = "Empty - R to reload";

                return;

            }



            roundsInMagazine--;

            shotResult = "Fired";



            Ray aimRay = aim.GetAimRay();

            Quaternion spreadRotation = Quaternion.LookRotation(aimRay.direction);

            float spreadRadius = Mathf.Tan(pelletSpreadAngle * Mathf.Deg2Rad);

            var hitsByTarget = new Dictionary<CharacterHealth, int>();

            int blockedPellets = 0;



            for (int pellet = 0; pellet < PelletsPerShot; pellet++)

            {

                Vector2 spread = Random.insideUnitCircle * spreadRadius;

                Vector3 direction = spreadRotation *

                    new Vector3(spread.x, spread.y, 1f).normalized;



                RaycastHit nearest = default;

                float nearestDistance = float.PositiveInfinity;

                foreach (RaycastHit hit in Physics.RaycastAll(

                    aimRay.origin, direction, shotRange,

                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))

                {

                    if (hit.collider.transform.IsChildOf(transform) ||

                        hit.distance >= nearestDistance)

                    {

                        continue;

                    }



                    nearest = hit;

                    nearestDistance = hit.distance;

                }



                if (nearest.collider == null)

                    continue;



                CharacterHealth health =

                    nearest.collider.GetComponentInParent<CharacterHealth>();

                if (health == null)

                {

                    blockedPellets++;

                    Debug.Log($"[Body] Blocked by {nearest.collider.name}", nearest.collider);

                    continue;

                }



                hitsByTarget.TryGetValue(health, out int count);

                hitsByTarget[health] = count + 1;

            }



            // Resolve all six traces before applying damage or deactivating targets.

            int totalHits = 0;

            foreach (var entry in hitsByTarget)

            {

                CharacterHealth health = entry.Key;

                int previousHealth = health.CurrentHealth;

                health.TakeDamage(entry.Value * DamagePerPellet);

                totalHits += entry.Value;

                ShowHit(health.HealthBarAnchor, previousHealth,

                    health.CurrentHealth, health.MaxHealth);



                Debug.Log(

                    $"[Body] {health.name}: {entry.Value}/{PelletsPerShot} pellets, " +

                    $"HP {previousHealth} -> {health.CurrentHealth}/{health.MaxHealth}", this);

            }



            shotResult = $"Pellets hit: {totalHits}/{PelletsPerShot}  Blocked: {blockedPellets}";

            Debug.Log($"[Body] {shotResult}", this);

        }



        private void OnGUI()

        {
            GameUiFont.ApplyToGui();

            if (!bodyView)

                return;



            bool showHandTestHint = offlineHandTest && !NetworkClient.active && !NetworkServer.active;

            GUI.Label(new Rect(12, 12, 540, 24), showHandTestHint

                ? "Q / E: Turn   Index: Aim   Click / Space: Fire"

                : "Q / E: Turn   Click / Space: Fire");

            GUI.Label(new Rect(12, 36, 540, 24), shotResult ?? "Ready");



            if (!NetworkClient.active && !NetworkServer.active)

            {

                string status = reloadEndsAt > 0f ? "Reloading..." : "R: Reload";



                GUIStyle ammoStyle = new GUIStyle(GUI.skin.label);

                ammoStyle.fontSize = 28;

                ammoStyle.fontStyle = FontStyle.Bold;

                ammoStyle.normal.textColor = Color.white;



                GUI.Label(

                    new Rect(20, 90, 800, 50),

                    $"Ammo: {roundsInMagazine}/{MagazineCapacity}   {status}",

                    ammoStyle);

            }



            DrawAimReticle(aim);

        }



        private static Texture2D aimReticleTexture;



        public static void DrawAimReticle(BodyAim bodyAim)

        {

            if (Event.current.type != EventType.Repaint ||

                bodyAim == null ||

                bodyAim.ViewCamera == null ||

                !bodyAim.ViewCamera.isActiveAndEnabled)

                return;



            if (aimReticleTexture == null)

            {

                const int resolution = 128;



                aimReticleTexture = new Texture2D(

                    resolution, resolution, TextureFormat.RGBA32, false);

                aimReticleTexture.filterMode = FilterMode.Bilinear;

                aimReticleTexture.wrapMode = TextureWrapMode.Clamp;



                Color[] pixels = new Color[resolution * resolution];

                Color aimColor = new Color(0.2f, 1f, 0.85f);



                for (int py = 0; py < resolution; py++)

                {

                    for (int px = 0; px < resolution; px++)

                    {

                        float dx = px - (resolution - 1) * 0.5f;

                        float dy = py - (resolution - 1) * 0.5f;

                        float distance = Mathf.Sqrt(dx * dx + dy * dy);



                        // 바깥 원, 안쪽 원, 가운데 점

                        float outerRing = Mathf.Abs(distance - 49f);

                        float innerRing = Mathf.Abs(distance - 26f);



                        bool outline =

                            outerRing <= 5f ||

                            innerRing <= 4f ||

                            distance <= 7f;



                        bool colored =

                            outerRing <= 2.5f ||

                            innerRing <= 1.5f ||

                            distance <= 4f;



                        pixels[py * resolution + px] = colored

                            ? aimColor

                            : outline ? Color.black : Color.clear;

                    }

                }



                aimReticleTexture.SetPixels(pixels);

                aimReticleTexture.Apply(false, true);

            }



            Vector3 point = bodyAim.ViewCamera.ViewportToScreenPoint(

                bodyAim.AimViewport);



            float size = 80f; // 조준점 크기. 더 크게 하려면 100f

            float x = point.x;

            float y = Screen.height - point.y;



            Color previousColor = GUI.color;

            GUI.color = Color.white;



            GUI.DrawTexture(

                new Rect(x - size * 0.5f, y - size * 0.5f, size, size),

                aimReticleTexture);



            GUI.color = previousColor;

        }



        public void ShowHit(Transform anchor, int previousHp, int currentHp, int maxHp)

        {

            if (hitHealthBar != null)

                hitHealthBar.ShowHit(anchor, previousHp, currentHp, maxHp);

        }

    }

}

