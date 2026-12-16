
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class LegMovement : MonoBehaviour
{
    [SerializeField] private RoundTerrainLayout roundTerrain;

    [Header("Input Source")]
    public LegInputSource inputSource;

    [Header("Character Model")]
    public Transform characterModel;

    [Header("Movement Settings")]
    public float walkSpeed = 3.5f;
    public float runSpeed = 6f;
    public float rotationSpeed = 120f;

    [Header("Jump Settings")]
    public float jumpHeight = 1f;
    public float gravity = -20f;

    [Header("Terrain Settings")]
    public float TerrainSpeedMultiplier = 1f;
    public bool IsOnIce { get; set; }
    private Vector3 iceVelocity;

    [SerializeField] private float sandStartMultiplier = 0.5f;
    [SerializeField] private float sandAccelerationTime = 0.6f;
    private float sandMoveTime;

    private CharacterController controller;

    private bool networkInputDriven;


    private float verticalVelocity;
    private float legYaw;

    // Animation and network data
    public bool IsMoving { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsGrounded { get; private set; }

    public float LegYaw => legYaw;

    public float MoveAmount { get; private set; }
    public float CurrentSpeed { get; private set; }

    public LegInputData CurrentInput { get; private set; }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (roundTerrain == null)
            roundTerrain = FindObjectOfType<RoundTerrainLayout>();

        if (inputSource == null)
        {
            inputSource =
                GetComponent<LegInputSource>();
        }

        legYaw = characterModel != null
            ? characterModel.eulerAngles.y
            : transform.eulerAngles.y;
    }

    private void Update()
    {
        if (networkInputDriven)
            return;

        LegInputData input = new LegInputData();

        if (inputSource != null &&
            inputSource.isActiveAndEnabled)
        {
            input = inputSource.ReadInput();
        }

        Simulate(input, Time.deltaTime);
    }


    public void SetNetworkInputDriven(bool driven)
    {
        networkInputDriven = driven;
    }

    public void ApplyNetworkYaw(float yaw)
{
    legYaw = Mathf.Repeat(yaw, 360f);

    if (characterModel != null)
    {
        characterModel.rotation =
            Quaternion.Euler(0f, legYaw, 0f);
    }
}


    // Can also be called by a network controller.
    public void Simulate(
        LegInputData input,
        float deltaTime)
    {
        if (!controller.enabled)
            return;

        input.move = Vector2.ClampMagnitude(
            input.move, 1f
        );

        input.turn = Mathf.Clamp(
            input.turn, -1f, 1f
        );

        CurrentInput = input;

        HandleRotation(input, deltaTime);
        HandleMovement(input, deltaTime);
    }

    private void HandleRotation(LegInputData input, float deltaTime)
    {
        RotateLegs(input.turn, deltaTime);
    }
    public void RotateLegs(float turn, float deltaTime)
    {
        float rotationMultiplier = 1f;

        if (roundTerrain != null &&
            roundTerrain.GetTerrainAtPosition(transform.position) == RoundTerrainType.Mud)
        {
            rotationMultiplier = 0.5f;
        }

        legYaw = Mathf.Repeat(
            legYaw + turn * rotationSpeed * rotationMultiplier * deltaTime,
            360f
        );

        if (characterModel != null)
        {
            characterModel.rotation = Quaternion.Euler(0f, legYaw, 0f);
        }
    }

    private void HandleMovement(
        LegInputData input,
        float deltaTime)
    {
        bool isOnSand = false;

        if (roundTerrain != null)
        {
            RoundTerrainType terrain =
                roundTerrain.GetTerrainAtPosition(transform.position);

            TerrainSpeedMultiplier = terrain == RoundTerrainType.Mud ? 0.6f : 1f;
            IsOnIce = terrain == RoundTerrainType.Ice;
            isOnSand = terrain == RoundTerrainType.Sand;
        }

        MoveAmount = input.move.magnitude;

        bool wantsToMove = MoveAmount > 0.01f;
        bool wantsToRun = wantsToMove && input.sprint && !isOnSand;


        float speed = wantsToRun
            ? runSpeed
            : walkSpeed;

        float effectiveTerrainMultiplier = MudZone.GetEffectiveMultiplier(this, TerrainSpeedMultiplier);
        speed *= effectiveTerrainMultiplier;
        if (isOnSand && wantsToMove)
        {
            float progress = Mathf.Clamp01(
                sandMoveTime / Mathf.Max(sandAccelerationTime, 0.01f)
            );

            float sandMultiplier = Mathf.Lerp(
                sandStartMultiplier,
                1f,
                progress
            );

            speed *= sandMultiplier;

            sandMoveTime += deltaTime;
        }
        else
        {
            sandMoveTime = 0f;
        }

        Quaternion legRotation =
            Quaternion.Euler(0f, legYaw, 0f);

        Vector3 direction = new Vector3(
            input.move.x,
            0f,
            input.move.y
        );

        Vector3 moveDirection =
            legRotation * direction;

        IsGrounded = controller.isGrounded;

        if (IsGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        if (IsGrounded && input.jump)
        {
            verticalVelocity = Mathf.Sqrt(
                jumpHeight * -2f * gravity
            );
        }

        verticalVelocity += gravity * deltaTime;


        Vector3 velocity = moveDirection * speed;

        if (IsOnIce)
        {
            iceVelocity = wantsToMove
                ? velocity
                : Vector3.MoveTowards(iceVelocity, Vector3.zero, 5f * deltaTime);

            // A stronger mud area also caps momentum carried in from ice.
            if (effectiveTerrainMultiplier < Mathf.Max(0f, TerrainSpeedMultiplier))
                iceVelocity = Vector3.ClampMagnitude(iceVelocity, speed);

            velocity = iceVelocity;
        }
        else
        {
            iceVelocity = Vector3.zero;
        }

        velocity.y = verticalVelocity;

        Vector3 previousPosition =
            transform.position;

        CollisionFlags flags = controller.Move(
            velocity * deltaTime
        );

        if ((flags & CollisionFlags.Above) != 0
            && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        IsGrounded =
            (flags & CollisionFlags.Below) != 0;

        Vector3 actualMovement =
            transform.position - previousPosition;

        actualMovement.y = 0f;

        if (IsOnIce && deltaTime > 0f)
            iceVelocity = actualMovement / deltaTime;

        CurrentSpeed = actualMovement.magnitude
            / Mathf.Max(deltaTime, 0.0001f);

        IsMoving = CurrentSpeed > 0.05f;

        IsRunning = IsMoving && wantsToRun;
    }

    // Used when changing input devices.
    public void SetInputSource(
        LegInputSource newSource)
    {
        inputSource = newSource;
    }

    // Used by spawning and warp portals.
    public void Teleport(
        Vector3 position,
        float yaw)
    {
        bool wasEnabled = controller.enabled;

        controller.enabled = false;

        transform.position = position;

        legYaw = Mathf.Repeat(yaw, 360f);

        if (characterModel != null)
        {
            characterModel.rotation =
                Quaternion.Euler(0f, legYaw, 0f);
        }

        verticalVelocity = 0f;
        sandMoveTime = 0f;
        iceVelocity = Vector3.zero;
        CurrentSpeed = 0f;
        MoveAmount = 0f;

        IsMoving = false;
        IsRunning = false;
        IsGrounded = false;

        controller.enabled = wasEnabled;
    }
}
