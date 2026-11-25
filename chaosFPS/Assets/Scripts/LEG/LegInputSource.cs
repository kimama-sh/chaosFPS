
using UnityEngine;

[System.Serializable]
public struct LegInputData
{
    public Vector2 move;
    public float turn;

    public bool jump;
    public bool sprint;

    public bool interact;
    public bool toggleMap;
}

public abstract class LegInputSource : MonoBehaviour
{
    public abstract LegInputData ReadInput();
}
