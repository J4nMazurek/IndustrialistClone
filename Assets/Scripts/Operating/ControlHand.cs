using System;
using UnityEngine;
using UnityEngine.InputSystem;

// The hand of the player in operate mode: what they look at lights up, and the interact key or the left mouse button
// works it. Sits on "Operating" in the Hierarchy. The HUD shows its texts, see ControlSign.
// Buttons and switches react to a press. A lever, slider or knob is held: the mouse then moves that instead of the
// view, and the wheel moves it a step without holding. A building can also have something of its own for the
// interact key, see BuildTask.InteractText. A manual is picked up, and the same key puts it away again when there is
// nothing else to use.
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
    [Tooltip("Pixels per second that a stick counts for.")]
    [SerializeField, Min(10f)] private float stickSpeed = 400f;

    [Header("Look")]
    [Tooltip("Drawn over the part you look at.")]
    [SerializeField] private Material highlight;
    [SerializeField] private AudioSource voice;
    [SerializeField] private ToolSound click;
    [Tooltip("When something can't be used now.")]
    [SerializeField] private ToolSound refuse;

    private InputAction interact, press, lookAction;
    private string key;              // the name of the interact key
    private float dragged;           // the value while it is held, not rounded
    private Build pointedBuild;      // with something for the interact key

    public event Action<Build> ChoiceWanted;         // the HUD opens the panel to pick something

    public ControlPart Target { get; private set; }   // what the player looks at or holds, or null
    public bool IsHolding => Target is { IsHeld: true };
    public bool IsNearControls { get; private set; }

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
    }

    private void OnDisable() => LetGo();

    private void Update()
    {
        Camera view = Camera.main;
        pointedBuild = null;
        if (CameraController.IsTopDown || tools.IsPaused || view == null)
        {
            LetGo();
            Target = null;
            IsNearControls = false;
            Title = null;
            return;
        }

        if (IsHolding) Hold(view);
        else
        {
            Target = FindTarget(view.transform);
            if (Target != null) Use(Target);
            else if (!reader.IsOpen) UseBuilding();
            else if (interact.WasPressedThisFrame()) reader.Close();
        }
        Describe();
        if (Target != null) LightUp(Target);
    }

    // ---- Looking for something to use ----

    private ControlPart FindTarget(Transform eye)
    {
        ControlPart best = null;
        float bestAngle = forgiving;
        IsNearControls = false;
        foreach (OperatedModel machine in operating.Near)
        {
            if (MachineOperating.GetDistance(machine, eye.position) > dotDistance) continue;
            foreach (ControlPart part in machine.Controls)
            {
                if (part.IsTaken) continue;
                Vector3 direction = part.Center - eye.position;
                float distance = direction.magnitude;
                if (distance < dotDistance) IsNearControls = true;
                if (distance > reach) continue;

                // How far beside its edge the player looks
                float angle = Vector3.Angle(eye.forward, direction) - Mathf.Atan2(part.Radius, distance) * Mathf.Rad2Deg;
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
        pointedBuild = build;
        if (interact.WasPressedThisFrame()) Interact(build);
        if (interact.IsPressed()) build.Task?.HoldInteract(Time.deltaTime);
    }

    // The one place for what the interact key does with a whole building. The HUD also calls Interact, for a click from
    // above, so both do the same.
    private static string GetInteractText(Build build)
    {
        if (build == null) return null;
        if (build.Definition.HasChoice) return "Pick what it is for";
        return build.Fixture != null ? FixtureTexts.GetInteractText(build.Fixture) : build.Task?.InteractText;
    }

    public void Interact(Build build)
    {
        if (build.Definition.HasChoice) ChoiceWanted?.Invoke(build);
        else if (build.Fixture != null) worldController.SwitchFixture(build);   // a valve, drain or heat gate
        else build.Task?.Interact();
    }

    // ---- Using it ----

    private void Use(ControlPart part)
    {
        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel != 0f && part.IsDragged && part.Control.Lock == null)
        {
            SetValue(part, part.Control.Get() + Mathf.Sign(wheel) * part.Control.Step);
            return;
        }
        if (!WasPressed) return;
        if (part.Manual != null)
        {
            reader.Open(part);
            Target = null;   // it's in the player's hands now
            return;
        }
        if (part.Control.Lock != null)
        {
            Play(refuse);
            return;
        }

        Play(click);
        if (part.IsSwitch) part.Control.SetByHand(part.Control.Get() > 0.5f ? 0f : 1f);
        else if (part.IsButton && part.Control.Hold == null)
        {
            part.Control.SetByHand(1f);
            part.ShowPressed();
        }
        else
        {
            part.IsHeld = true;
            dragged = part.Control.Get();
            look.IsHeld = part.IsDragged;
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
        dragged = Mathf.Clamp01(dragged + GetChange(view, mouse));
        SetValue(Target, dragged);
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
        if (look != null) look.IsHeld = false;
        if (Target is not { IsHeld: true }) return;
        Target.IsHeld = false;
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
            IsLocked = problem != null;
            Hint = problem ?? GetHint(Target);
        }
        else if (pointedBuild != null)
        {
            Title = pointedBuild.Definition.Title;
            Value = "";
            Hint = $"{key}  {GetInteractText(pointedBuild)}";
        }
        else Title = null;
    }

    private string GetHint(ControlPart part)
    {
        if (part.Manual != null) return $"{key}  Take it out of the rack";
        if (part.IsHeld) return part.IsDragged ? "Move the mouse" : "";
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
