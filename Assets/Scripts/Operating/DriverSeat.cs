using UnityEngine;
using UnityEngine.InputSystem;

// Sitting down in a machine and driving it. Sits on "Operating" in the Hierarchy.
// The player rides along with the seat and can look around and use everything in reach. The keys to walk work the stick
// of the seat, see SeatPlace. Getting up in a cabin that is on its way first brings it home.
[DefaultExecutionOrder(48)]   // after the machine has moved, before the shaking of the camera
public class DriverSeat : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private FirstPersonPlayerMovement movement;
    [SerializeField] private FirstPersonCameraMovement look;
    [SerializeField] private Rigidbody body;
    [Tooltip("Seconds to sit down or get up.")]
    [SerializeField, Min(0.01f)] private float moveTime = 0.45f;
    [Tooltip("How far the keys push a stick. With the key to sprint it goes all the way.")]
    [SerializeField, Range(0.1f, 1f)] private float normalPush = 0.6f;
    [Tooltip("Seconds the sign with the keys stays.")]
    [SerializeField, Min(0f)] private float signTime = 12f;

    private InputAction move, lift, lower, sprint;
    private OperatedModel machine;
    private SeatPlace seat;
    private Transform seatPart;
    private Vector3 eyesInSeat;               // in the space of the part, so they move along with it
    private StickMotion moveStick, liftStick;
    private bool isMoveHeld, isLiftHeld;      // by the keys
    private RigidbodyInterpolation interpolation;
    private Vector3 from;
    private float feet;                       // metres from the middle of the player to the floor
    private float satAt;
    private string leaveText;
    private float progress;                   // of sitting down, 0 to 1

    public bool IsSeated => machine != null;
    public bool IsLeaving { get; private set; }   // wants to get up, but the cabin isn't home yet
    public string Title => machine.Build.Definition.Title;
    public bool HasSign => IsLeaving || Time.time < satAt + signTime;
    public string Hint => IsLeaving ? "Drives you home" : $"{seat.Keys}{leaveText}";

    private void Start()
    {
        move = playerInput.actions.FindAction("Player/Move", true);
        lift = playerInput.actions.FindAction("Player/Jump", true);
        lower = playerInput.actions.FindAction("Player/Crouch", true);
        sprint = playerInput.actions.FindAction("Player/Sprint", true);
        InputAction interact = playerInput.actions.FindAction("Player/Interact", true);
        leaveText = $", {interact.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions)} get up";
    }

    public void Sit(OperatedModel model, Transform part)
    {
        if (IsSeated) return;
        machine = operating.Seated = model;
        seat = model.Build.Definition.Seat;
        seatPart = part;
        eyesInSeat = part.InverseTransformPoint(model.Model.TransformPoint(seat.Eyes));
        moveStick = model.FindStick(seat.MoveStick);
        liftStick = model.FindStick(seat.LiftStick);
        IsLeaving = false;
        satAt = Time.time;
        progress = 0f;
        from = body.position;
        feet = from.y - body.GetComponentInChildren<Collider>().bounds.min.y;

        movement.enabled = false;
        interpolation = body.interpolation;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.detectCollisions = false;
        model.Build.Task?.SetDriven(true);
    }

    // The next click or key that isn't on a part of the machine
    public void Click()
    {
        if (!IsLeaving && machine.Build.Board.TryGetControl(seat.ClickButton, out ControlBoard.Control button) && button.Lock == null)
            button.SetByHand(button.Kind == SignalKind.Switch ? 1f - button.Get() : 1f);
    }

    public void GetUp()
    {
        IsLeaving = true;
        LetGo();
        machine.Build.Task?.SetDriven(false);
    }

    private void LetGo()
    {
        if (isMoveHeld && moveStick != null) moveStick.IsHeld = false;
        if (isLiftHeld && liftStick != null) liftStick.IsHeld = false;
        isMoveHeld = isLiftHeld = false;
    }

    private void Update()
    {
        if (!IsSeated || IsLeaving) return;
        float push = sprint.IsPressed() ? 1f : normalPush;
        Hold(moveStick, ref isMoveHeld, move.ReadValue<Vector2>() * push);
        float up = (lift.IsPressed() ? 1f : 0f) - (lower.IsPressed() ? 1f : 0f);
        Hold(liftStick, ref isLiftHeld, new Vector2(0f, -up * push));
    }

    // The hand on the stick itself goes first
    private static void Hold(StickMotion stick, ref bool isHeld, Vector2 value)
    {
        if (stick == null || (stick.IsHeld && !isHeld)) return;
        bool wants = value.sqrMagnitude > 0.01f;
        if (wants || isHeld) stick.IsHeld = wants;
        if (wants) stick.LeanTo(value);
        isHeld = wants;
    }

    private void LateUpdate()
    {
        if (!IsSeated) return;
        if (seatPart == null || CameraController.IsTopDown)   // it's gone, or the player flies up out of it
        {
            StandUp();
            return;
        }
        progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / moveTime);
        Vector3 sits = seatPart.TransformPoint(eyesInSeat) - look.RestPosition;
        body.transform.position = Vector3.Lerp(from, sits, Mathf.SmoothStep(0f, 1f, progress));
        if (IsLeaving && CanLeave()) StandUp();
    }

    private bool CanLeave() => !machine.Build.Board.TryGetReading(seat.CanLeave, out System.Func<float> get) || get() > 0.5f;

    private void StandUp()
    {
        LetGo();
        if (!IsLeaving) machine.Build.Task?.SetDriven(false);
        Transform model = machine.Model;
        if (model != null) body.transform.position = model.TransformPoint(seat.Stand) + Vector3.up * (feet + 0.02f);
        body.position = body.transform.position;
        body.detectCollisions = true;
        body.interpolation = interpolation;
        body.isKinematic = false;
        movement.enabled = !CameraController.IsTopDown;   // CameraController turns it on again when it lands
        machine = operating.Seated = null;
        IsLeaving = false;
    }
}
