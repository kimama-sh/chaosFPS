using UnityEngine;

[DisallowMultipleComponent]
public sealed class PartDirectionHudController : MonoBehaviour
{
    [SerializeField] private RoleCameraController roleCameraController;

    private PartRotationController currentRotation;
    private GameObject hudRoot;

    private void Awake()
    {
        ResolveRoleCameraController();
    }

    private void LateUpdate()
    {
        ResolveRoleCameraController();

        PartRotationController requestedRotation = null;

        if (roleCameraController != null &&
            roleCameraController.CurrentView ==
            RoleCameraController.ViewRole.Head)
        {
            requestedRotation =
                roleCameraController.GetHeadHudRotationTarget();
        }

        if (requestedRotation == currentRotation)
            return;

        DestroyHud();

        currentRotation = requestedRotation;

        if (currentRotation != null)
            hudRoot = PartDirectionHud.Create(currentRotation);
    }

    private void ResolveRoleCameraController()
    {
        if (roleCameraController == null)
            roleCameraController = GetComponent<RoleCameraController>();
    }

    private void DestroyHud()
    {
        if (hudRoot == null)
        {
            currentRotation = null;
            return;
        }

        if (Application.isPlaying)
            Destroy(hudRoot);
        else
            DestroyImmediate(hudRoot);

        hudRoot = null;
        currentRotation = null;
    }

    private void OnDisable()
    {
        DestroyHud();
    }

    private void OnDestroy()
    {
        DestroyHud();
    }
}
