
using UnityEngine;

public class KeyboardLegInput : LegInputSource
{
    [Header("Movement Keys")]
    public KeyCode forwardKey = KeyCode.W;
    public KeyCode backwardKey = KeyCode.S;
    public KeyCode leftKey = KeyCode.A;
    public KeyCode rightKey = KeyCode.D;

    [Header("Rotation Keys")]
    public KeyCode turnLeftKey = KeyCode.Q;
    public KeyCode turnRightKey = KeyCode.E;

    [Header("Action Keys")]
    public KeyCode jumpKey = KeyCode.Space;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public KeyCode interactKey = KeyCode.F;
    public KeyCode toggleMapKey = KeyCode.M;

    public override LegInputData ReadInput()
    {
        if (!isActiveAndEnabled)
            return default;

        LegInputData input = new LegInputData();

        float x = 0f;
        float y = 0f;

        if (Input.GetKey(forwardKey))
            y += 1f;

        if (Input.GetKey(backwardKey))
            y -= 1f;

        if (Input.GetKey(leftKey))
            x -= 1f;

        if (Input.GetKey(rightKey))
            x += 1f;

        input.move = Vector2.ClampMagnitude(
            new Vector2(x, y), 1f
        );

        if (Input.GetKey(turnLeftKey))
            input.turn -= 1f;

        if (Input.GetKey(turnRightKey))
            input.turn += 1f;

        input.jump = Input.GetKeyDown(jumpKey);

        input.sprint = Input.GetKey(sprintKey);

        input.interact = Input.GetKeyDown(interactKey);

        input.toggleMap = Input.GetKeyDown(toggleMapKey);

        return input;
    }
}
