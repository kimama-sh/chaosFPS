using UnityEngine;

namespace ChaosFPS.Torso
{
    public sealed class TorsoAim : MonoBehaviour
    {
        [SerializeField] private Transform bodyRotation;
        [SerializeField] private Camera torsoCamera;
        [SerializeField, Min(0f)] private float turnSpeed = 90f;

        public Vector2 AimViewport { get; private set; } = new Vector2(0.5f, 0.5f);
        public Camera ViewCamera => torsoCamera;

        public void Turn(float input, float deltaTime)
        {
            float degrees = Mathf.Clamp(input, -1f, 1f) * turnSpeed * deltaTime;
            transform.Rotate(Vector3.up, degrees, Space.World);
            bodyRotation.rotation = transform.rotation;
        }

        // Mouse input and hand tracking both supply bottom-left-origin viewport coordinates.
        public void SetAim(Vector2 viewportPosition)
        {
            AimViewport = new Vector2(
                Mathf.Clamp01(viewportPosition.x), Mathf.Clamp01(viewportPosition.y));
        }

        public Ray GetAimRay()
        {
            Vector3 direction = torsoCamera.ViewportPointToRay(AimViewport).direction;
            return new Ray(torsoCamera.transform.position, direction);
        }

        public void AlignToBody()
        {
            transform.rotation = Quaternion.Euler(0f, bodyRotation.eulerAngles.y, 0f);
        }
    }
}
