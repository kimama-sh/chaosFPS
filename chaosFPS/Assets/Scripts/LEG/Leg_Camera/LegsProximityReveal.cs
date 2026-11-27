using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public sealed class LegsProximityReveal : MonoBehaviour
{
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Shader proximityShader;
    [SerializeField] private LayerMask environmentLayers = 1;
    [SerializeField, Min(0.1f)] private float revealDistance = 1.8f;
    [SerializeField] private float centerHeight = 0.9f;
    [SerializeField, Range(0f, 1f)] private float surfaceBrightness = 0.22f;

    private static readonly int OriginAndRadius = Shader.PropertyToID("_LegsRevealOriginRadius");
    private static readonly int Brightness = Shader.PropertyToID("_LegsRevealBrightness");

    private Camera silhouetteCamera;
    private Camera environmentCamera;
    private CameraClearFlags originalClearFlags;

    private void OnEnable()
    {
        silhouetteCamera = GetComponent<Camera>();
        if (GraphicsSettings.currentRenderPipeline != null || playerRoot == null ||
            proximityShader == null || silhouetteCamera.targetTexture == null)
        {
            Debug.LogWarning("LegsProximityReveal needs Built-in rendering, Player Root, " +
                             "Proximity Shader, and a camera Target Texture.", this);
            enabled = false;
            return;
        }

        originalClearFlags = silhouetteCamera.clearFlags;
        environmentCamera = new GameObject("Legs Environment Camera").AddComponent<Camera>();
        environmentCamera.transform.SetParent(transform, false);
        Camera.onPreCull += SetRevealParameters;
        SyncEnvironmentCamera();
    }

    private void LateUpdate()
    {
        SyncEnvironmentCamera();
    }

    private void SyncEnvironmentCamera()
    {
        if (environmentCamera == null)
            return;

        if (playerRoot == null || proximityShader == null || silhouetteCamera.targetTexture == null)
        {
            enabled = false;
            return;
        }

        environmentCamera.CopyFrom(silhouetteCamera);
        environmentCamera.depth = silhouetteCamera.depth - 1f;
        environmentCamera.renderingPath = RenderingPath.Forward;
        environmentCamera.clearFlags = CameraClearFlags.SolidColor;
        environmentCamera.backgroundColor = Color.black;
        environmentCamera.cullingMask = environmentLayers.value & ~silhouetteCamera.cullingMask;
        environmentCamera.SetReplacementShader(proximityShader, string.Empty);

        environmentCamera.enabled = silhouetteCamera.enabled;
        silhouetteCamera.clearFlags = environmentCamera.enabled
            ? CameraClearFlags.Depth
            : originalClearFlags;
    }

    private void SetRevealParameters(Camera camera)
    {
        if (camera != environmentCamera || playerRoot == null)
            return;

        Vector3 center = playerRoot.position + Vector3.up * centerHeight;
        Shader.SetGlobalVector(OriginAndRadius,
            new Vector4(center.x, center.y, center.z, Mathf.Max(0.1f, revealDistance)));
        float brightness = QualitySettings.activeColorSpace == ColorSpace.Linear
            ? Mathf.GammaToLinearSpace(surfaceBrightness)
            : surfaceBrightness;
        Shader.SetGlobalFloat(Brightness, brightness);
    }

    private void OnDisable()
    {
        Camera.onPreCull -= SetRevealParameters;
        if (environmentCamera == null)
            return;

        silhouetteCamera.clearFlags = originalClearFlags;
        environmentCamera.enabled = false;
        Destroy(environmentCamera.gameObject);
        environmentCamera = null;
    }
}
