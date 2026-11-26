using UnityEngine;

namespace ChaosFPS.Body
{
    public sealed class BodyMapFireOrigin : MonoBehaviour
    {
        [SerializeField] private Transform shotOrigin;

        public Transform ShotOrigin => shotOrigin;
    }
}