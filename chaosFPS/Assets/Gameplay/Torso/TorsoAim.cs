using UnityEngine;

namespace ChaosFPS.Torso
{
    public sealed class TorsoAim : MonoBehaviour
    {
        [SerializeField] private Camera torsoCamera;
        [SerializeField, Min(0f)] private float turnSpeed = 90f;

        public Vector2 AimViewport { get; private set; } = new Vector2(0.5f, 0.5f);
        public float YawDegrees => transform.eulerAngles.y;

        public void Turn(float input, float deltaTime)
        {
            float degrees = Mathf.Clamp(input, -1f, 1f) * turnSpeed * deltaTime;
            transform.Rotate(Vector3.up, degrees, Space.World);
        }

        // Both the mouse and hand tracking can supply bottom-left-origin viewport coordinates.
        public void SetAim(Vector2 viewportPosition)
        {
            AimViewport = new Vector2(
                Mathf.Clamp01(viewportPosition.x), Mathf.Clamp01(viewportPosition.y));
        }

        public Ray GetAimRay()
        {
            Ray viewportRay = torsoCamera.ViewportPointToRay(AimViewport);
            return new Ray(torsoCamera.transform.position, viewportRay.direction);
        }
    }
}
