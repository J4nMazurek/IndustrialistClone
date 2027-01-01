using System;
using UnityEngine;

// The buttons and switches that the player drew on a circuit board, for the hand in operate mode: finds the one you look
// at on the face of the board, and presses it. Only those on the board itself, not in its chips.
public class BoardHand
{
    private const float InFront = 0.012f;   // metres from the face to the light over a button, or they flicker

    private static readonly int[] onTheBoard = Array.Empty<int>();

    private BoardTask board;
    private int part;
    private Vector3 middle;      // of that part, in the world
    private Quaternion facing;
    private Vector2 size;        // metres

    public bool IsHeld { get; private set; }
    public Gate Gate => board?.FindGate(onTheBoard, part);

    // False = the player looks at something else, and nothing is pressed any more
    public bool TryAim(OperatedModel model, Transform eye, float reach)
    {
        BoardTask oldBoard = board;
        int oldPart = part;
        bool hasFound = TryFind(model, eye, reach, out BoardTask newBoard, out int newPart);
        if (IsHeld && (!hasFound || newBoard != oldBoard || newPart != oldPart)) LetGo();
        (board, part) = (newBoard, newPart);
        return hasFound;
    }

    private bool TryFind(OperatedModel model, Transform eye, float reach, out BoardTask found, out int foundPart)
    {
        found = null;
        foundPart = 0;
        if (model?.Build.Task is not BoardTask task) return false;
        ModelPart face = Array.Find(model.Parts.Parts, one => one.Kind == PartKind.Screen && one.Name == "Board");
        if (face?.Part == null || !face.Part.TryGetComponent(out Renderer renderer)) return false;

        // The front of a model is along its z
        Vector3 front = model.Model.forward, up = model.Model.up, right = Vector3.Cross(up, -front), center = renderer.bounds.center;
        if (!new Plane(front, center).Raycast(new Ray(eye.position, eye.forward), out float distance) || distance > reach) return false;
        if (Vector3.Dot(eye.forward, front) >= 0f) return false;   // from behind
        Vector3 from = eye.position + eye.forward * distance - center;
        float unit = 2f * face.Reach.x / task.Design.Units;
        Vector2 corner = -face.Reach;   // the bottom left one, from the middle
        Vector2 place = (new Vector2(Vector3.Dot(from, right), Vector3.Dot(from, up)) - corner) / unit;

        foreach (CircuitPart one in task.Design.Parts)
        {
            if (one.IsChip || !GateTypes.TryFind(one.Type, out GateType type) || !GateTypes.IsPressable(type)) continue;
            Vector2 area = PartShape.Of(one, task.Design).Size;
            if (!new Rect(one.Position, area).Contains(place)) continue;
            Vector2 offset = corner + (one.Position + area / 2f) * unit;
            middle = center + right * offset.x + up * offset.y + front * InFront;
            facing = Quaternion.LookRotation(-front, up);
            size = area * unit;
            found = task;
            foundPart = one.Id;
            return true;
        }
        return false;
    }

    public void Press()
    {
        board.Press(onTheBoard, part);
        IsHeld = true;
    }

    public void LetGo()
    {
        if (!IsHeld) return;
        IsHeld = false;
        board.LetGo(onTheBoard, part);
    }

    public void LightUp(Mesh square, Material light) =>
        Graphics.RenderMesh(new RenderParams(light), square, 0, Matrix4x4.TRS(middle, facing, new Vector3(size.x, size.y, 1f)));
}
