using UnityEngine;

public class KeyboardLegInput : LegInputSource
{
    [Header("Movement Keys")]
    public KeyCode forwardKey = KeyCode.W;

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

        input.move = Input.GetKey(forwardKey) ? Vector2.up : Vector2.zero;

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
