using Mirror;
using UnityEngine;

[RequireComponent(typeof(LegMovement))]
[DefaultExecutionOrder(300)]
public sealed class NetworkLegSpeed : NetworkBehaviour
{
    [SyncVar]
    private float synchronizedSpeed;

    private LegMovement legMovement;

    public float CurrentSpeed => synchronizedSpeed;

    private void Awake()
    {
        legMovement = GetComponent<LegMovement>();
    }

    private void LateUpdate()
    {
        if (!isServer || legMovement == null)
            return;

        synchronizedSpeed = legMovement.CurrentSpeed;
    }
}