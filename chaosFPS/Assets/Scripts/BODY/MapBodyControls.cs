using UnityEngine;
using Mirror;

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

        private bool bodyView;
        private bool legInputWasEnabled;
        private bool mapCameraWasEnabled;
        private Renderer[] playerRenderers;
        private bool[] rendererWasHidden;
        private bool fireRequested;
        private string shotResult;

        private void Awake()
        {
            playerRenderers = characterModel.GetComponentsInChildren<Renderer>(true);
            rendererWasHidden = new bool[playerRenderers.Length];
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
                SetBodyView(!bodyView);

            if (!bodyView)
                return;

            float turn = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            aim.Turn(turn, Time.deltaTime);

            Vector3 mouse = Input.mousePosition;
            if (!aim.ViewCamera.pixelRect.Contains(new Vector2(mouse.x, mouse.y)))
                return;

            aim.SetAim(aim.ViewCamera.ScreenToViewportPoint(mouse));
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

        private void SetBodyView(bool enabled)
        {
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
                    rendererWasHidden[i] = playerRenderers[i].forceRenderingOff;
                    playerRenderers[i].forceRenderingOff = true;
                }
            }
            else
            {
                if (hitHealthBar != null)
                    hitHealthBar.Hide();
                for (int i = 0; i < playerRenderers.Length; i++)
                    playerRenderers[i].forceRenderingOff = rendererWasHidden[i];
            }

            legInput.enabled = !enabled && legInputWasEnabled;
            mapCamera.enabled = !enabled && mapCameraWasEnabled;
            aim.ViewCamera.enabled = enabled;
        }

        private void Fire()
        {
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
            foreach (RaycastHit hit in Physics.RaycastAll(aim.GetAimRay(), shotRange,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearestDistance)
                    continue;

                nearest = hit;
                nearestDistance = hit.distance;
            }

            if (nearest.collider == null)
            {
                shotResult = "Miss";
            }
            else
            {
                CharacterHealth health = nearest.collider.GetComponentInParent<CharacterHealth>();

                if (health != null)
                {
                    int previousHealth = health.CurrentHealth;
                    health.TakeDamage(shotDamage);
                    if (hitHealthBar != null)
                    {
                        hitHealthBar.ShowHit(
                            aim.ViewCamera, health.HealthBarAnchor,
                            previousHealth, health.CurrentHealth, health.MaxHealth);
                    }
                    shotResult = $"Target hit · HP {health.CurrentHealth}/{health.MaxHealth}";
                }
                else
                {
                    shotResult = $"Blocked by {nearest.collider.name}";
                }
            }

            Debug.Log($"[Body] {shotResult}", this);
        }

        private void OnGUI()
        {
            if (!bodyView)
            {
                GUI.Label(new Rect(12, 12, 300, 24), "Tab: Body view");
                return;
            }

            GUI.Label(new Rect(12, 12, 540, 24), "Q / E: Turn   Mouse: Aim   Click / Space: Fire   Tab: Map view");
            GUI.Label(new Rect(12, 36, 540, 24), shotResult ?? "Aim at the mannequin or its cover.");
            if (Event.current.type != EventType.Repaint)
                return;

            Vector3 screenAim = aim.ViewCamera.ViewportToScreenPoint(aim.AimViewport);
            float x = screenAim.x;
            float y = Screen.height - screenAim.y;
            Color color = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 10, y - 2, 20, 4), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 2, y - 10, 4, 20), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 9, y - 1, 18, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 9, 2, 18), Texture2D.whiteTexture);
            GUI.color = color;
        }

        public void ShowNetworkHit(Transform anchor, int previousHp, int currentHp, int maxHp)
        {
            if (!bodyView || hitHealthBar == null)
                return;

            hitHealthBar.ShowHit(aim.ViewCamera, anchor, previousHp, currentHp, maxHp);
            shotResult = $"Target hit · HP {currentHp}/{maxHp}";
        }
    }
}
