using UnityEngine;

namespace ChaosFPS.Torso
{
    [RequireComponent(typeof(TorsoAim))]
    public sealed class TorsoTestInput : MonoBehaviour
    {
        [SerializeField] private Collider target;
        [SerializeField, Min(0f)] private float range = 50f;

        private TorsoAim aim;
        private string shotResult;

        private void Awake()
        {
            aim = GetComponent<TorsoAim>();
        }

        private void Update()
        {
            float turn = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
            aim.Turn(turn, Time.deltaTime);

            Vector3 mouse = Input.mousePosition;
            if (mouse.x < 0f || mouse.y < 0f || mouse.x >= Screen.width || mouse.y >= Screen.height)
                return;

            aim.SetAim(new Vector2(mouse.x / Screen.width, mouse.y / Screen.height));
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                Fire();
        }

        private void Fire()
        {
            if (Physics.Raycast(aim.GetAimRay(), out RaycastHit hit, range,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                shotResult = hit.collider == target ? "Target hit" : $"Blocked by {hit.collider.name}";
            }
            else
            {
                shotResult = "Miss";
            }

            Debug.Log($"[Torso Test] {shotResult}", this);
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(12, 12, 460, 24), "Q / E: turn   Mouse: aim   Space / Left click: fire");
            if (!string.IsNullOrEmpty(shotResult))
                GUI.Label(new Rect(12, 36, 460, 24), shotResult);

            if (Event.current.type != EventType.Repaint)
                return;

            float x = aim.AimViewport.x * Screen.width;
            float y = (1f - aim.AimViewport.y) * Screen.height;
            Color originalColor = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 10, y - 2, 20, 4), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 2, y - 10, 4, 20), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - 9, y - 1, 18, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1, y - 9, 2, 18), Texture2D.whiteTexture);
            GUI.color = originalColor;
        }
    }
}
