using UnityEngine;

// A button, switch, lever, slider, knob or manual in a machine, with what it does
public class ControlPart
{
    private const float PressTime = 0.12f;   // seconds a button stays in after a short press

    private readonly PartMover mover;
    private readonly Vector3 start;   // where a slider is at 0, from the middle of the building
    private float pressedUntil;       // in Time.time

    public Build Build { get; }
    public Transform Model { get; }          // of the whole building
    public ModelPart Info { get; }
    public ControlBoard.Control Control { get; }
    public MeshFilter[] Meshes { get; }      // to light it up
    public ManualDefinition Manual { get; }  // only for a manual
    public bool IsHeld { get; set; }
    public bool IsTaken { get; private set; }   // the player has it in their hands

    public bool IsButton => Info.Kind == PartKind.Button;
    public bool IsSwitch => Info.Kind == PartKind.Switch;
    public bool IsDragged => !IsButton && !IsSwitch && Manual == null;   // moves along with the mouse
    public float Radius => Mathf.Max(Info.Reach.x, 0.05f);

    // The place to look at. For a handle that is halfway up.
    public Vector3 Center
    {
        get
        {
            Vector3 origin = Info.Part.position;
            if (Info.Kind is not (PartKind.Lever or PartKind.Switch)) return origin;
            Vector3 handle = Vector3.Lerp(Model.TransformPoint(Info.Tip), Model.TransformPoint(Info.End), mover.Shown);
            return Vector3.Lerp(origin, handle, 0.6f);
        }
    }

    public ControlPart(Build build, Transform model, ModelPart info, ControlBoard.Control control, ManualDefinition manual = null)
    {
        Build = build;
        Model = model;
        Info = info;
        Control = control;
        Manual = manual;
        start = model.InverseTransformPoint(info.Part.position);
        mover = new PartMover(info, model);
        Meshes = info.Part.GetComponentsInChildren<MeshFilter>();
    }

    // From 0 to 1 in the world, so the mouse moves it the way it looks
    public void GetTravel(out Vector3 from, out Vector3 to)
    {
        from = Info.Kind == PartKind.Lever ? Model.TransformPoint(Info.Tip) : Model.TransformPoint(start);
        to = Model.TransformPoint(Info.End);
    }

    // Its place is empty as long as the player reads it
    public void Take(bool isTaken)
    {
        IsTaken = isTaken;
        foreach (MeshFilter mesh in Meshes)
            if (mesh != null && mesh.TryGetComponent(out Renderer renderer)) renderer.enabled = !isTaken;
    }

    public void ShowPressed() => pressedUntil = Time.time + PressTime;

    public void Update(float speed, float deltaTime)
    {
        float value = IsButton ? (IsHeld || Time.time < pressedUntil ? 1f : 0f) : Mathf.Clamp01(Control.Get());
        mover.MoveTo(value, speed, deltaTime);
    }
}
