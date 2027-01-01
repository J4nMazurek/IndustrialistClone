using UnityEngine;

// A button, switch, lever, slider, knob, hand wheel, chain, key, cover, selector, plunger or manual in a machine, with what it does
public class ControlPart
{
    private const float PressTime = 0.12f;   // seconds a button stays in after a short press
    private const float RefusedTime = 0.1f, RefusedTurn = 0.11f;   // a key that can't turn moves this far and springs back
    private const float BounceTime = 0.25f, Bounce = 0.07f;        // of a cover that falls shut
    private const float PushSpeed = 4f, RiseSpeed = 1.25f;         // of a plunger, 1 = all the way in a second
    private const float StaysDown = 2f, SlowRise = 0.4f;           // the same after a full push: first it stays there, in seconds
    private const float SwingAngle = 5f, SwingTime = 1.2f;   // degrees and seconds of a chain that is let go

    private readonly PartMover mover;
    private readonly Vector3 start;   // where a slider is at 0, from the middle of the building
    private readonly Vector3 stickTop;   // in the space of the stick
    private float pressedUntil;       // in Time.time
    private float refusedUntil;       // the same
    private float shutAt = float.NegativeInfinity;    // the same, for a cover
    private bool isDown;              // a plunger that did its work and isn't back up yet
    private float upAt;               // in Time.time, when it starts to come up
    private bool hasHit;
    private float letGoAt = float.NegativeInfinity;   // the same, for a chain

    public Build Build { get; }
    public Transform Model { get; }          // of the whole building
    public ModelPart Info { get; }
    public ControlBoard.Control Control { get; }
    public MeshFilter[] Meshes { get; }      // to light it up
    public ManualDefinition Manual { get; }  // only for a manual
    public WheelMotion Wheel { get; }        // only for a hand wheel
    public StickMotion Stick { get; }        // only for a joystick
    public bool IsSeat => Info.Kind == PartKind.Seat;
    public bool IsHand => Info.Kind == PartKind.Hand;
    public bool IsKeypad => Info.Kind == PartKind.Keypad;
    public bool IsHeld { get; set; }
    public float Pushed { get; set; }           // how far the hand pushes a plunger
    public bool IsTaken { get; private set; }   // the player has it in their hands

    public bool IsButton => Info.Kind is PartKind.Button or PartKind.Chain;   // does something when it goes down
    public bool HasStops => Info.Kind is PartKind.Switch or PartKind.Key or PartKind.Cover or PartKind.Selector;   // a click takes it to the next
    public bool IsPlunger => Info.Kind == PartKind.Plunger;
    public bool IsDragged => !IsButton && !HasStops && Manual == null && !IsSeat && !IsHand && !IsKeypad;   // moves along with the mouse
    public float Radius => Mathf.Max(Info.Reach.x, 0.05f);

    // The place to look at. For a handle that is halfway up.
    public Vector3 Center
    {
        get
        {
            Vector3 origin = Info.Part.position;
            if (IsSeat) return Info.Part.TryGetComponent(out Renderer seat) ? seat.bounds.center : origin;
            if (Stick != null) return Vector3.Lerp(origin, Info.Part.TransformPoint(stickTop), 0.6f);
            if (Info.Kind is not (PartKind.Lever or PartKind.Switch or PartKind.Cover)) return origin;
            Vector3 handle = Vector3.Lerp(Model.TransformPoint(Info.Tip), Model.TransformPoint(Info.End), mover.Shown);
            return Vector3.Lerp(origin, handle, 0.6f);
        }
    }

    public ControlPart(Build build, Transform model, ModelPart info, ControlBoard.Control control, ManualDefinition manual = null, StickMotion stick = null)
    {
        Stick = stick;
        Build = build;
        Model = model;
        Info = info;
        Control = control;
        Manual = manual;
        start = model.InverseTransformPoint(info.Part.position);
        stickTop = info.Part.InverseTransformPoint(model.TransformPoint(info.Tip));
        mover = new PartMover(info, model, control.Turns);
        if (info.Kind == PartKind.Wheel) Wheel = new WheelMotion(control.Turns);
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

    // The value one place further, and from the last one to the first
    public float NextStop
    {
        get
        {
            int last = Mathf.Max(Control.Stops - 1, 1);
            return (Mathf.RoundToInt(Control.Get() * last) + 1) % (last + 1) / (float)last;
        }
    }

    public void Refuse()
    {
        refusedUntil = Time.time + RefusedTime;
        Control.Refused?.Invoke();
    }

    // A plunger that hit the bottom, since the last time somebody asked
    public bool TakeHit()
    {
        bool has = hasHit;
        hasHit = false;
        return has;
    }

    public void Update(float speed, float deltaTime)
    {
        if (IsSeat || IsHand || IsKeypad) return;
        if (Stick != null)
        {
            Stick.Update(deltaTime);
            return;
        }
        if (IsPlunger)
        {
            MovePlunger(deltaTime);
            return;
        }
        if (Info.Kind == PartKind.Cover)
        {
            MoveCover(deltaTime);
            return;
        }
        if (Wheel != null) TurnWheel(deltaTime);
        if (Info.Kind == PartKind.Chain) SwingChain();
        float value = IsButton ? (IsHeld || Time.time < pressedUntil ? 1f : 0f) : Mathf.Clamp01(Control.Get());
        if (Info.Kind == PartKind.Key)
        {
            speed *= 0.4f;   // it has a heavy lock
            if (Time.time < refusedUntil) value = RefusedTurn;
        }
        mover.MoveTo(value, speed, deltaTime);
    }

    private void MovePlunger(float deltaTime)
    {
        if (isDown)
        {
            if (Time.time >= upAt) mover.MoveTo(0f, SlowRise, deltaTime);
            isDown = mover.Shown > 0f;
            Pushed = 0f;
            return;
        }
        if (IsHeld) mover.MoveTo(Pushed, PushSpeed, deltaTime);
        else mover.MoveTo(0f, RiseSpeed, deltaTime);
        if (mover.Shown < 0.98f) return;
        isDown = hasHit = true;
        upAt = Time.time + StaysDown;
        Control.SetByHand(1f);
    }

    private void MoveCover(float deltaTime)
    {
        const float openSpeed = 3f, fallSpeed = 4f;
        bool isOpen = Control.Get() > 0.5f;
        if (isOpen || mover.Shown > Bounce)
        {
            mover.MoveTo(isOpen ? 1f : 0f, isOpen ? openSpeed : fallSpeed, deltaTime);
            shutAt = Time.time;
            return;
        }
        float time = (Time.time - shutAt) / BounceTime;
        mover.Show(time < 1f ? Bounce * Mathf.Sin(time * Mathf.PI) : 0f);
    }

    // Somebody else can turn it too, so it goes on from where it is now
    private void TurnWheel(float deltaTime)
    {
        float value = Mathf.Clamp01(Control.Get());
        float next = Wheel.Move(value, deltaTime);
        if (next != value && Control.Lock == null) Control.SetByHand(next);
    }

    private void SwingChain()
    {
        if (IsHeld) letGoAt = Time.time;
        float time = Time.time - letGoAt;
        if (time > SwingTime * 3f) return;
        mover.Swing(IsHeld ? 0f : SwingAngle * Mathf.Sin(time * 9f) * Mathf.Exp(-time / SwingTime));
    }
}
