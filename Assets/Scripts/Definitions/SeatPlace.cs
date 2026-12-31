using System;
using UnityEngine;

// A seat somebody can drive a machine from, and what the keys do there. On the definition of the building.
[Serializable]
public class SeatPlace
{
    [Tooltip("The name of the seat on the model. Empty = there is none.")]
    public string Part = "";
    public string Label = "Driver's seat";
    [Tooltip("Where your eyes are when you sit, from the middle of the building. They move along with the seat.")]
    public Vector3 Eyes;
    [Tooltip("Where your feet are when you get up, the same way.")]
    public Vector3 Stand;
    [Tooltip("The names of the stick for the keys to walk, and of the one for the keys to jump (towards you) and crouch (away).")]
    public string MoveStick = "", LiftStick = "";
    [Tooltip("The button for a click that isn't on anything.")]
    public string ClickButton = "";
    [Tooltip("What the sign says about the keys.")]
    public string Keys = "";
    [Tooltip("The reading that is 1 when you can get out.")]
    public string CanLeave = "";

    public bool IsSet => Part != "";
}
