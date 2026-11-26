using UnityEngine;

[RequireComponent(typeof(Camera))]
public class LegsSilhouetteCamera : MonoBehaviour
{
    [SerializeField] private Shader silhouetteShader;

    private Camera targetCamera;

    private void OnEnable()
    {
        targetCamera = GetComponent<Camera>();

        if (silhouetteShader != null)
            targetCamera.SetReplacementShader(silhouetteShader, "");
    }

    private void OnDisable()
    {
        if (targetCamera != null)
            targetCamera.ResetReplacementShader();
    }
}