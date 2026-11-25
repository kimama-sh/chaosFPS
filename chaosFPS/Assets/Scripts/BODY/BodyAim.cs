using UnityEngine;

namespace ChaosFPS.Body
{
    public sealed class BodyAim : MonoBehaviour
    {
        [SerializeField] private PartRotationController partRotation;
        [SerializeField] private Camera bodyCamera;
        [SerializeField, Min(0f)] private float turnSpeed = 90f;

        public Vector2 AimViewport { get; private set; } = new Vector2(0.5f, 0.5f);
        public Camera ViewCamera => bodyCamera;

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
