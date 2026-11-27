using Mirror;
using ChaosFPS.Networking;
using UnityEngine;

[DefaultExecutionOrder(50)]
public class PartRotationTestInput : MonoBehaviour
{
    public PartRotationController rotationController;
    public RoleCameraController roleCameraController;

    public float bodyRotationSpeed = 120f;
    public float headRotationSpeed = 120f;

    private void Awake()
    {
        if (rotationController == null)
        {
            rotationController =
                GetComponent<PartRotationController>();
        }

        if (roleCameraController == null)
        {
            roleCameraController =
                GetComponent<RoleCameraController>();
        }
    }

    private void Update()
    {
        if (rotationController == null ||
            roleCameraController == null)
            return;

        if (!NetworkPlayerRoleState.LocalMatchStarted)
            return;


        var role = roleCameraController.CurrentView;

        bool canRotateHead =
            role == RoleCameraController.ViewRole.Head ||
            role == RoleCameraController.ViewRole.Debug;

        bool canRotateBody =
            role == RoleCameraController.ViewRole.Head ||
            role == RoleCameraController.ViewRole.Debug;

        // 머리 회전
        if (canRotateHead)
        {
            float headInput = 0f;

            if (Input.GetKey(KeyCode.LeftArrow))
                headInput -= 1f;

            if (Input.GetKey(KeyCode.RightArrow))
                headInput += 1f;

            rotationController.RotateHead(
                headInput
                * headRotationSpeed
                * Time.deltaTime,
                0f
            );
        }

        // 몸통 회전 (개발용 시점)
        if (canRotateBody)
        {
            float bodyInput = 0f;

            if (Input.GetKey(KeyCode.J))
                bodyInput -= 1f;

            if (Input.GetKey(KeyCode.L))
                bodyInput += 1f;

            rotationController.RotateBody(
                bodyInput
                * bodyRotationSpeed
                * Time.deltaTime
            );
        }
        //11/26에 추가한부분~
        if (role == RoleCameraController.ViewRole.Head &&
            rotationController.legMovement != null)
        {
            float turn = 0f;

            if (Input.GetKey(KeyCode.Q))
                turn -= 1f;

            if (Input.GetKey(KeyCode.E))
                turn += 1f;

            if (turn != 0f)
                rotationController.legMovement.RotateLegs(turn, Time.deltaTime);
        }//~11/26에 추가한부분

        // 개발용 시점에서만 방향 초기화
        if (role == RoleCameraController.ViewRole.Debug &&
            Input.GetKeyDown(KeyCode.R))
        {
            rotationController.AlignAllParts(
                rotationController.LegYaw
            );
        }
    }
}
