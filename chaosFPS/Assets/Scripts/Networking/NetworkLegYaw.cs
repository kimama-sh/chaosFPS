using Mirror;
using UnityEngine;

[RequireComponent(typeof(LegMovement))]
[DisallowMultipleComponent]
[DefaultExecutionOrder(300)]
public sealed class NetworkLegYaw : NetworkBehaviour
{
    [SyncVar]
    private float synchronizedLegYaw;

    private LegMovement legMovement;

    private void Awake()
    {
        legMovement = GetComponent<LegMovement>();
    }

    public override void OnStartServer()
    {
        synchronizedLegYaw = legMovement.LegYaw;
    }

    public override void OnStartClient()
    {
        if (!isServer)
        {
            legMovement.ApplyNetworkYaw(
                synchronizedLegYaw
            );
        }
    }

    private void LateUpdate()
    {
        // 서버에서 현재 하체 각도 전달
        if (isServer)
        {
            synchronizedLegYaw = legMovement.LegYaw;
        }
        // 클라이언트에서 전달받은 회전 적용
        else if (isClient)
        {
            legMovement.ApplyNetworkYaw(
                synchronizedLegYaw
            );
        }
    }
}