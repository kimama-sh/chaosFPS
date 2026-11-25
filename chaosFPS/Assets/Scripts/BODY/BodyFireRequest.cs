using Mirror;
using UnityEngine;

public sealed class BodyFireRequest : NetworkBehaviour
{
    private void Update()
    {
        if (isLocalPlayer && Input.GetKeyDown(KeyCode.F))
            CmdRequestFire();
    }

    [Command]
    private void CmdRequestFire()
    {
        Debug.Log($"[Body] Host received fire request from player {netId}");
    }
}