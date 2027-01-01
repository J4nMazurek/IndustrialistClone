using System;
using UnityEngine;
using UnityEngine.InputSystem;

// The hand of the player in operate mode: what they look at lights up, and the interact key or the left mouse button
// works it. Sits on "Operating" in the Hierarchy. The HUD shows its texts, see ControlSign.
// Buttons and switches react to a press. A lever, slider or knob is held: the mouse then moves that instead of the
// view, and the wheel moves it a step without holding. A building can also have something of its own for the
// interact key, see BuildTask.InteractText. A manual is picked up, and the same key puts it away again when there is
// nothing else to use. The buttons and switches that are drawn on a circuit board work too, see BoardHand.
[DefaultExecutionOrder(25)]   // after MachineOperating
public class ControlHand : MonoBehaviour
{
    private const float LeastLength = 140f;    // pixels at 1080p that a lever is moved over at least, so a far one isn't too quick
    private const float DragStep = 0.01f;      // values are rounded to this

    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ConstructionTools tools;
    [SerializeField] private WorldController worldController;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private FirstPersonCameraMovement look;
    [SerializeField] private ManualReader reader;
    [SerializeField] private DriverSeat seat;
    [SerializeField] private ArmGrip arms;

    [Header("Reach")]
    [Tooltip("Metres from the eyes to a button or lever. For a whole building it is the Inspect Distance of the construction tools.")]
    [SerializeField, Min(0.5f)] private float reach = 2.9f;
    [Tooltip("Degrees you can look past something and still have it.")]
    [SerializeField, Range(0f, 15f)] private float forgiving = 2.5f;
    [Tooltip("Metres the dot in the middle of the screen shows from.")]
    [SerializeField, Min(0.5f)] private float dotDistance = 5f;

    [Header("Moving levers and knobs")]
    [Tooltip("1 = the lever follows the mouse exactly.")]
    [SerializeField, Min(0.1f)] private float dragSpeed = 1f;
    [Tooltip("Pixels the mouse moves to the right for a knob to turn all the way, on a 1080p screen.")]
    [SerializeField, Min(10f)] private float knobPixels = 450f;
    [Tooltip("Pixels from the middle of a hand wheel to the hand that turns it, on a 1080p screen. More = heavier.")]
    [SerializeField, Min(10f)] private float wheelPixels = 75f;
    [Tooltip("Pixels the mouse moves to push a joystick to its edge, on a 1080p screen.")]
    [SerializeField, Min(10f)] private float joystickPixels = 170f;
    [Tooltip("How easily a joystick goes straight along one of its two ways: 0 = exactly where the mouse goes.")]
    [SerializeField, Range(0f, 0.9f)] private float joystickStraight = 0.25f;
    [Tooltip("Pixels per second that a stick of a controller counts for.")]
    [SerializeField, Min(10f)] private float stickSpeed = 400f;

    [Header("Look")]
    [Tooltip("Drawn over the part you look at.")]
    [SerializeField] private Material highlight;
    [Tooltip("The shape of that light over a button on a circuit board: a square of 1 m.")]
    [SerializeField] private Mesh square;
    [SerializeField] private AudioSource voice;
    [SerializeField] private ToolSound click;
    [Tooltip("Of a hand wheel that turns.")]
    [SerializeField] private ToolSound ratchet;
    [Tooltip("A plunger that is pushed all the way down.")]
    [SerializeField] private ToolSound hit;
    [Tooltip("When something can't be used now.")]
    [SerializeField] private ToolSound refuse;

    private InputAction interact, press, lookAction;
    private NumberTyping typing;
    private string key;              // the name of the interact key
    private float dragged;           // the value while it is held, not rounded
    private Build pointedBuild;      // with something for the interact key
    private bool isAtBoardPart;      // the player looks at a button or switch on that board
    private readonly BoardHand boardHand = new();

    public event Action<Build> ChoiceWanted;         // the HUD opens the panel to pick something
    public event Action<Build> SignalsWanted;        // or the one with the settings of a gate
    public event Action<Build> CircuitWanted;        // or a circuit board to draw on

    public ControlPart Target { get; private set; }   // what the player looks at or holds, or null
    public bool IsHolding => Target is { IsHeld: true };
    public bool IsNearControls { get; private set; }
    public bool IsTyping => typing is { IsOpen: true };   // the keys are for a number, and for nothing else

    // For the sign. Title is null without something to use.
    public string Title { get; private set; }
    public string Value { get; private set; }
    public string Hint { get; private set; }
    public bool IsLocked { get; private set; }

    private bool WasPressed => interact.WasPressedThisFrame() || press.WasPressedThisFrame();
    private bool IsPressed => interact.IsPressed() || press.IsPressed();

    private void Start()
    {
        interact = playerInput.actions.FindAction("Player/Interact", true);
        key = interact.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        press = playerInput.actions.FindAction("Player/Attack", true);
        lookAction = playerInput.actions.FindAction("Player/Look", true);
        typing = new NumberTyping(playerInput.actions.FindActionMap("Player", true), key);
    }

    private void OnDisable()
    {
        LetGo();
        typing?.Cancel();
    }

    private void Update()
    {
        Camera view = Camera.main;
        pointedBuild = null;
        isAtBoardPart = false;
        if (CameraController.IsTopDown || tools.IsPaused || view == null)
        {
            LetGo();
            typing.Cancel();
            Target = null;
            IsNearControls = false;
            Title = null;
            return;
        }

        if (arms.IsHolding)
        {
            Target = null;
            if (interact.WasPressedThisFrame()) arms.LetGo();
        }
        else if (IsTyping) Type(view);
        else if (IsHolding) Hold(view);
        else
        {
            Target = FindTarget(view.transform);
            if (Target != null) Use(Target);
            else if (reader.IsOpen)
            {
                if (interact.WasPressedThisFrame()) reader.Close();
            }
            else if (!seat.IsSeated) UseBuilding();
            else if (interact.WasPressedThisFrame()) seat.GetUp();
            else if (press.WasPressedThisFrame()) seat.Click();
        }
        if (!isAtBoardPart) boardHand.LetGo();
        Describe();
        if (Target != null) LightUp(Target);
        else if (isAtBoardPart) boardHand.LightUp(square, highlight);
        if (Target?.Wheel != null && Target.Wheel.TakeClick()) Play(ratchet);
        if (Target != null && Target.TakeHit()) Play(hit);
    }

    // ---- Looking for something to use ----

    private ControlPart FindTarget(Transform eye)
    {
        ControlPart best = null;
        float bestAngle = 1f;
        IsNearControls = false;
        foreach (OperatedModel machine in operating.Near)
        {
            if (MachineOperating.GetDistance(machine, eye.position) > dotDistance) continue;
            foreach (ControlPart part in machine.Controls)
            {
                if (part.IsTaken || part.Control.IsHidden?.Invoke() == true || (part.IsSeat && seat.IsSeated)) continue;
                Vector3 direction = part.Center - eye.position;
                float distance = direction.magnitude;
                if (distance < dotDistance) IsNearControls = true;
                if (distance > reach) continue;

                // 0 = the player looks at its middle, 1 = just past its edge. So a small button beside a big wheel has a chance.
                float angle = Vector3.Angle(eye.forward, direction) / (Mathf.Atan2(part.Radius, distance) * Mathf.Rad2Deg + forgiving);
                if (angle >= bestAngle || !CanSee(part, eye.position, direction, distance)) continue;
                bestAngle = angle;
                best = part;
            }
        }
        return best;
    }

    // The boxes around a desk are rough, so something just inside one of its own building still counts
    private static bool CanSee(ControlPart part, Vector3 eye, Vector3 direction, float distance)
    {
        const float inside = 0.8f;
        if (!Physics.Raycast(eye, direction, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
        return hit.distance > distance - inside && hit.transform.IsChildOf(part.Model);
    }

    private void UseBuilding()
    {
        if (!tools.TryGetPointedAt(out Build build, out _) || GetInteractText(build) == null) return;
        if (build.CanChooseRecipe && operating.Inside?.Build == build) return;   // in its control room the key is for what stands there
        pointedBuild = build;
        if (build.Task is BoardTask && boardHand.TryAim(operating.Find(build), Camera.main.transform, reach))
        {
            UseBoardPart();
            return;
        }
        if (interact.WasPressedThisFrame()) Interact(build);
        if (interact.IsPressed()) build.Task?.HoldInteract(Time.deltaTime);
    }

    private void UseBoardPart()
    {
        isAtBoardPart = true;
        if (boardHand.IsHeld && !IsPressed) boardHand.LetGo();
        if (!WasPressed) return;
        Play(click);
        boardHand.Press();
    }

    // For the sign, from above. Null = a click does nothing, or the sign tells it in another way.
    public static string GetClickText(Build build)
    {
        if (build.Definition.HasChoice || build.Fixture != null || build.Task is not { WorksFromAbove: true }) return null;
        string text = GetInteractText(build);
        return text == null ? null : $"Click to {char.ToLowerInvariant(text[0])}{text.Substring(1)}";
    }

    // The one place for what the interact key does with a whole building. The HUD also calls Interact, for a click from
    // above, so both do the same.
    private static string GetInteractText(Build build)
    {
        if (build == null) return null;
        if (build.Definition.HasChoice) return "Pick what it is for";
        if (build.Fixture != null) return FixtureTexts.GetInteractText(build.Fixture);
        return build.Task?.InteractText ?? build.Task switch
        {
            GateTask gate => gate.Gate.Type.Settings.Length > 0 || gate.Gate.Type.TextName != null ? "Change its settings" : "See its signals",
            BoardTask => "Open the board",
            PanelTask => "Change the panel",
            _ => build.CanChooseRecipe ? "Choose its recipe" : null
        };
    }

    public void Interact(Build build)
    {
        if (build.Definition.HasChoice || (build.CanChooseRecipe && build.Task?.InteractText == null)) ChoiceWanted?.Invoke(build);
        else if (build.Fixture != null) worldController.SwitchFixture(build);   // a valve, drain or heat gate
        else if (build.Task is GateTask { InteractText: null }) SignalsWanted?.Invoke(build);
        else if (build.Task is DesignTask) CircuitWanted?.Invoke(build);
        else build.Task?.Interact();
    }

    // ---- Using it ----

    private void Use(ControlPart part)
    {
        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel != 0f && part.IsDragged && !part.IsPlunger && part.Stick == null && part.Control.Lock == null)
        {
            if (part.Wheel != null) part.Wheel.Turn(Mathf.Sign(wheel) * part.Control.Turns * part.Control.Step);
            else SetValue(part, part.Control.Get() + Mathf.Sign(wheel) * part.Control.Step);
            return;
        }
        if (!WasPressed) return;
        if (part.Manual != null)
        {
            reader.Open(part);
            Target = null;   // it's in the player's hands now
            return;
        }
        if (part.IsSeat)
        {
            seat.Sit(operating.Find(part.Build), part.Info.Part);
            Target = null;
            return;
        }
        if (part.IsHand)
        {
            Play(click);
            arms.Take(operating.Find(part.Build), part.Info.FullName);
            Target = null;
            return;
        }
        if (part.Control.Lock != null)
        {
            Play(refuse);
            part.Refuse();
            return;
        }

        Play(click);
        if (part.Control.Entry != null) typing.Start(part.Control.Entry);
        else if (part.HasStops) part.Control.SetByHand(part.NextStop);
        else if (part.IsButton && part.Control.Hold == null)
        {
            part.Control.SetByHand(1f);
            part.ShowPressed();
        }
        else
        {
            part.IsHeld = true;
            dragged = part.Pushed = part.Control.Get();
            look.IsHeld = part.IsDragged;
            part.Wheel?.Grab();
            if (part.Stick != null) part.Stick.IsHeld = true;
        }
    }

    // Until the number is done, whatever the player looks at meanwhile
    private void Type(Camera view)
    {
        if (Target.Info.Part == null || Vector3.Distance(view.transform.position, Target.Center) > reach + 0.4f)
        {
            typing.Cancel();
            return;
        }
        switch (typing.Update(WasPressed))
        {
            case NumberTyping.Result.Changed or NumberTyping.Result.Finished: Play(click); break;
            case NumberTyping.Result.Refused: Play(refuse); break;
        }
    }

    private void Hold(Camera view)
    {
        bool isTooFar = Vector3.Distance(view.transform.position, Target.Center) > reach + 0.4f;
        if (!IsPressed || isTooFar || Target.Control.Lock != null)
        {
            LetGo();
            return;
        }
        if (Target.IsButton)
        {
            Target.Control.Hold(Time.deltaTime);
            return;
        }

        Vector2 mouse = ReadMouse();
        if (mouse == Vector2.zero) return;
        if (Target.Wheel != null)
        {
            bool isFromBehind = Vector3.Dot(Target.Model.TransformPoint(Target.Info.Tip) - Target.Center, view.transform.forward) > 0f;
            Target.Wheel.Drag(mouse / (wheelPixels * Screen.height / 1080f), isFromBehind);
            return;
        }
        if (Target.Stick != null)
        {
            Target.Stick.Drag(mouse / (joystickPixels * Screen.height / 1080f), view.transform, joystickStraight);
            return;
        }
        dragged = Mathf.Clamp01(dragged + GetChange(view, mouse));
        if (Target.IsPlunger) Target.Pushed = dragged;
        else SetValue(Target, dragged);
    }

    private Vector2 ReadMouse()
    {
        Vector2 moved = lookAction.ReadValue<Vector2>();
        return lookAction.activeControl?.device is Pointer ? moved : moved * (stickSpeed * Time.deltaTime);
    }

    // Along the way it moves on the screen, so pushing a lever up is moving the mouse up
    private float GetChange(Camera view, Vector2 mouse)
    {
        float scale = Screen.height / 1080f;
        if (Target.Info.Kind == PartKind.Knob) return mouse.x / (knobPixels * scale) * dragSpeed;

        Target.GetTravel(out Vector3 from, out Vector3 to);
        Vector2 way = view.WorldToScreenPoint(to) - view.WorldToScreenPoint(from);
        float length = Mathf.Max(way.magnitude, LeastLength * scale);
        return Vector2.Dot(mouse, way.normalized) / length * dragSpeed;
    }

    private void SetValue(ControlPart part, float value)
    {
        value = Mathf.Clamp01(Mathf.Round(value / DragStep) * DragStep);
        if (!Mathf.Approximately(value, part.Control.Get())) part.Control.SetByHand(value);
    }

    private void LetGo()
    {
        boardHand.LetGo();
        if (look != null) look.IsHeld = false;
        if (Target is not { IsHeld: true }) return;
        Target.IsHeld = false;
        Target.Wheel?.LetGo();
        if (Target.Stick != null) Target.Stick.IsHeld = false;
        if (Target.IsButton) Target.Control.Set(0f);
    }

    // ---- Showing it ----

    private void Describe()
    {
        IsLocked = false;
        if (Target != null)
        {
            Title = Target.Control.Label;
            Value = Target.Control.Text;
            string problem = Target.Control.Lock;
            if (IsTyping) (Value, problem) = (typing.Shown, typing.Entry.Problem);
            IsLocked = problem != null;
            Hint = problem ?? (IsTyping ? typing.Hint : GetHint(Target));
        }
        else if (isAtBoardPart && boardHand.Gate is { } gate)
        {
            Title = gate.Text.Length > 0 ? gate.Text : gate.Type.Name;
            Value = Gate.IsOn(gate.Out[0]) ? "On" : "Off";
            Hint = $"Press {key}";
        }
        else if (pointedBuild != null)
        {
            Title = pointedBuild.Definition.Title;
            Value = "";
            Hint = $"{key}  {GetInteractText(pointedBuild)}";
        }
        else if (arms.IsHolding) (Title, Value, Hint) = (arms.Title, "", arms.Hint);
        else if (seat.IsSeated && seat.HasSign && !reader.IsOpen) (Title, Value, Hint) = (seat.Title, "", seat.Hint);
        else Title = null;
    }

    private string GetHint(ControlPart part)
    {
        if (part.Manual != null) return $"{key}  Take it out of the rack";
        if (part.IsSeat) return $"{key}  Sit down";
        if (part.IsHand) return $"{key}  Take the grip";
        if (part.Control.Entry != null) return $"{key}  Type a number, from {part.Control.Entry.Range}";
        if (part.IsHeld) return part.Wheel != null ? "Move the mouse in circles" : part.IsDragged ? "Move the mouse" : "";
        if (part.Wheel != null) return $"Hold {key} and turn it with the mouse, or scroll";
        if (part.IsPlunger) return $"Hold {key} and push it all the way down with the mouse";
        if (part.Stick != null) return $"Hold {key} and push it with the mouse";
        if (part.IsDragged) return $"Hold {key} and move the mouse, or scroll";
        return part.Control.Hold != null ? $"Hold {key}" : $"Press {key}";
    }

    private void LightUp(ControlPart part)
    {
        RenderParams look = new(highlight);
        foreach (MeshFilter mesh in part.Meshes)
            for (int i = 0; i < mesh.sharedMesh.subMeshCount; i++)
                Graphics.RenderMesh(look, mesh.sharedMesh, i, mesh.transform.localToWorldMatrix);
    }

    private void Play(ToolSound sound)
    {
        if (sound.Clip != null) voice.PlayOneShot(sound.Clip, sound.Volume);
    }
}
