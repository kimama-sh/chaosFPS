using Mirror;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class BodyFireTestInput : MonoBehaviour
{
    private Camera view;

    private void Awake()
    {
        view = GetComponent<Camera>();
    }

    private void Update()
    {
        if (!Input.GetMouseButtonDown(0))
            return;

        Vector3 mouse = Input.mousePosition;
        var localPlayer = NetworkClient.localPlayer;

        if (!view.pixelRect.Contains((Vector2)mouse) ||
            localPlayer == null ||
            !localPlayer.TryGetComponent<BodyFireRequest>(out var fireRequest))
            return;

        fireRequest.RequestFire(view.ScreenPointToRay(mouse).direction);
    }
}