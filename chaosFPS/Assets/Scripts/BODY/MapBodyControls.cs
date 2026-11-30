
using UnityEngine;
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
        [SerializeField, Min(1)] private int shotDamage = 25;
        [SerializeField] private bool offlineHandTest;
        [SerializeField] private BodyHandInput offlineHandInput;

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
                (Input.GetKey(KeyCode.L) ? 1f : 0f)
                - (Input.GetKey(KeyCode.J) ? 1f : 0f);

            aim.Turn(turn, Time.deltaTime);
            if (!Application.isFocused)
                return;

            if (offlineHandTest && !NetworkClient.active && !NetworkServer.active &&
                offlineHandInput != null && offlineHandInput.TryReadAim(out var handAim))
            {
                aim.SetAim(handAim);
            }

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

        private void Fire()
        {
            shotResult = "Fired";

            if (NetworkClient.active || NetworkServer.active)
            {
                var localPlayer = NetworkClient.localPlayer;
                if (localPlayer != null &&
                    localPlayer.TryGetComponent<BodyFireRequest>(out var fireRequest))
                {
                    fireRequest.RequestFire(aim.GetAimRay().direction);
                }

                return;
            }
            RaycastHit nearest = default;
            float nearestDistance = float.PositiveInfinity;

            foreach (RaycastHit hit in Physics.RaycastAll(
                aim.GetAimRay(),
                shotRange,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)
                    || hit.distance >= nearestDistance)
                {
                    continue;
                }

                nearest = hit;
                nearestDistance = hit.distance;
            }

            // Console에는 실제 사격 결과 표시
            if (nearest.collider == null)
            {
                Debug.Log("[Body] Miss", this);
                return;
            }

            CharacterHealth health =
                nearest.collider
                .GetComponentInParent<CharacterHealth>();

            if (health != null)
            {
                int previousHealth = health.CurrentHealth;

                health.TakeDamage(shotDamage);
                ShowHit(health.HealthBarAnchor, previousHealth, health.CurrentHealth, health.MaxHealth);

                Debug.Log(
                    $"[Body] Hit: {health.gameObject.name} | " +
                    $"HP: {previousHealth} -> " +
                    $"{health.CurrentHealth}/{health.MaxHealth}",
                    this
                );
            }
            else
            {
                Debug.Log(
                    $"[Body] Blocked by {nearest.collider.name}",
                    this
                );
            }
        }

        private void OnGUI()
        {
            if (!bodyView)
                return;

            bool showHandTestHint = offlineHandTest && !NetworkClient.active && !NetworkServer.active;
            GUI.Label(new Rect(12, 12, 540, 24), showHandTestHint
                ? "J / L: Turn   Index: Aim   Click / Space: Fire"
                : "J / L: Turn   Click / Space: Fire");
            GUI.Label(new Rect(12, 36, 540, 24), shotResult ?? "Ready");

            DrawAimReticle(aim);
        }

        public static void DrawAimReticle(BodyAim bodyAim)
        {
            if (Event.current.type != EventType.Repaint ||
                bodyAim == null ||
                bodyAim.ViewCamera == null ||
                !bodyAim.ViewCamera.isActiveAndEnabled)
                return;

            Vector3 point = bodyAim.ViewCamera.ViewportToScreenPoint(bodyAim.AimViewport);
            float x = point.x;
            float y = Screen.height - point.y;

            Color previousColor = GUI.color;

            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 10, y - 2, 20, 4), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 2, y - 10, 4, 20), Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 9, y - 1, 18, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 9, 2, 18), Texture2D.whiteTexture);

            GUI.color = previousColor;
        }

        public void ShowHit(Transform anchor, int previousHp, int currentHp, int maxHp)
        {
            if (hitHealthBar != null)
                hitHealthBar.ShowHit(anchor, previousHp, currentHp, maxHp);
        }
    }
}
