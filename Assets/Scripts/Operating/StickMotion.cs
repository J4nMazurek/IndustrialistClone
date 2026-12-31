using System;
using UnityEngine;

// A joystick: leans to all sides and springs back to the middle when nobody holds it. Its two ways are two controls on the
// ControlBoard, like Travel_Ahead and Travel_Side, with 0.5 as their middle. Buttons on top of it lean along.
public class StickMotion
{
    private const float SpringTime = 0.15f, LeanTime = 0.12f;   // seconds from the edge to the middle, and from the middle to the edge
    private const float Middle = 0.02f;   // less than this counts as nothing

    private readonly Transform part;
    private readonly Quaternion rest;
    private readonly Vector3 up;                     // of the stick, in the space of its parent like the other two
    private readonly Vector3 side, ahead;            // where its top goes at the edge
    private readonly ControlBoard.Control sideControl, aheadControl;
    private Vector2 wanted, shown;
    private bool isMine;   // the hand moved it last, so it has to put it back in the middle too

    public bool IsHeld { get; set; }
    public bool HasSide => sideControl != null;
    public Vector2 Value => shown;   // from -1 to 1

    public StickMotion(ModelPart info, Transform model, ControlBoard board)
    {
        part = info.Part;
        rest = part.localRotation;
        Vector3 ToParent(Vector3 point) => part.parent.InverseTransformVector(model.TransformPoint(point) - part.position);
        up = ToParent(info.Tip).normalized;
        side = ToParent(info.End).normalized;
        ahead = ToParent(info.Forward).normalized;
        board.TryGetControl(info.Name + "_Side", out sideControl);
        board.TryGetControl(info.Name + "_Ahead", out aheadControl);
    }

    public static bool TryGetControl(ControlBoard board, string name, out ControlBoard.Control control) =>
        board.TryGetControl(name + "_Ahead", out control) || board.TryGetControl(name + "_Side", out control);

    // Along with the mouse, 1 = to the edge
    public void Drag(Vector2 move) => LeanTo(wanted + move);

    public void LeanTo(Vector2 value)
    {
        if (sideControl == null) value.x = 0f;
        if (aheadControl == null) value.y = 0f;
        wanted = Vector2.ClampMagnitude(value, 1f);
    }

    public void Update(float deltaTime)
    {
        if (IsHeld)
        {
            shown = Vector2.MoveTowards(shown, wanted, deltaTime / LeanTime);
            Send(sideControl, shown.x);
            Send(aheadControl, shown.y);
        }
        else
        {
            wanted = Vector2.zero;
            if (isMine)
            {
                shown = Vector2.MoveTowards(shown, Vector2.zero, deltaTime / SpringTime);
                Send(sideControl, shown.x);
                Send(aheadControl, shown.y);
                isMine = shown != Vector2.zero;
            }
            // The automatic or logic can move it too
            else shown = Vector2.MoveTowards(shown, new Vector2(Read(sideControl), Read(aheadControl)), deltaTime / SpringTime);
        }
        part.localRotation = Quaternion.FromToRotation(up, GetTop()) * rest;
    }

    private Vector3 GetTop() => up + Lean(side, shown.x) + Lean(ahead, shown.y);

    // Straight away from upright, so it leans as far to the left as to the right
    private Vector3 Lean(Vector3 edge, float amount) => Vector3.ProjectOnPlane(edge, up) / Mathf.Max(0.1f, Vector3.Dot(edge, up)) * amount;

    private static float Read(ControlBoard.Control control) => control == null ? 0f : control.Get() * 2f - 1f;

    private void Send(ControlBoard.Control control, float value)
    {
        isMine = true;
        if (control == null || control.Lock != null) return;
        value = Mathf.Abs(value) < Middle ? 0.5f : value * 0.5f + 0.5f;
        if (!Mathf.Approximately(control.Get(), value)) control.SetByHand(value);
    }
}
