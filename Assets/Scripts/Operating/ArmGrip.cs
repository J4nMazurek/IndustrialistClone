using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Holding the grip of a manipulator arm. Sits on "Operating" in the Hierarchy.
// The mouse moves the arm to the sides, up and down, the keys to walk push it away and pull it back, the wheel turns the
// wrist and the left button is the trigger. The player stands between the grips meanwhile and looks at the gripper.
// It works with what is on the ControlBoard: Hand_R with Hand_R_Side, _Height, _Reach, _Turn and _Grip.
[DefaultExecutionOrder(49)]   // after the arms have moved
public class ArmGrip : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ConstructionTools tools;
    [SerializeField] private FirstPersonPlayerMovement movement;
    [SerializeField] private FirstPersonCameraMovement look;
    [SerializeField] private Rigidbody body;

    [Header("Moving")]
    [Tooltip("Pixels the mouse moves for one metre of the gripper, on a 1080p screen.")]
    [SerializeField, Min(10f)] private float pixelsPerMetre = 520f;
    [Tooltip("Metres per second with the keys.")]
    [SerializeField, Min(0.01f)] private float keySpeed = 0.55f;
    [Tooltip("Pixels per second that a stick of a controller counts for.")]
    [SerializeField, Min(10f)] private float stickSpeed = 500f;
    [Tooltip("Part of a full turn of the wrist for one tick of the wheel.")]
    [SerializeField, Range(0.01f, 0.5f)] private float turnStep = 0.08f;

    [Header("Where you stand and look")]
    [Tooltip("Metres behind the grips.")]
    [SerializeField, Min(0f)] private float distance = 1.05f;
    [SerializeField, Min(0.01f)] private float moveTime = 0.5f;
    [Tooltip("Degrees. Smaller = closer by.")]
    [SerializeField, Range(15f, 90f)] private float fieldOfView = 25f;
    [Tooltip("The view is on the middle of the table, this many metres below the grippers at rest...")]
    [SerializeField, Min(0f)] private float lookDown = 0.42f;
    [Tooltip("...and goes along with the gripper for this part.")]
    [SerializeField, Range(0f, 1f)] private float follow = 0.35f;
    [SerializeField, Min(0.01f)] private float followTime = 0.25f;

    private InputAction move, lookAction, press;
    private HeldPlayer player;
    private OperatedModel machine;
    private ControlBoard.Control hold, side, height, reach, turn, grip;
    private Transform gripper;
    private Vector3 table, stand, from, lookAt;
    private float progress;
    private bool isTriggerMine;               // a click that took the grip isn't one for the trigger
    private Camera view;

    public bool IsHolding => machine != null;
    public string Title => hold.Label;
    public string Hint { get; private set; }

    private void Start()
    {
        move = playerInput.actions.FindAction("Player/Move", true);
        lookAction = playerInput.actions.FindAction("Player/Look", true);
        press = playerInput.actions.FindAction("Player/Attack", true);
        InputAction interact = playerInput.actions.FindAction("Player/Interact", true);
        Hint = $"Mouse moves, W and S reach, hold click to grip, wheel turns, {interact.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions)} let go";
        player = new HeldPlayer(movement, body);
    }

    public void Take(OperatedModel model, string name)
    {
        ControlBoard board = model.Build.Board;
        Transform Find(string part) => Array.Find(model.Model.GetComponentsInChildren<Transform>(), one => one.name == part);
        Transform other = Find(name.EndsWith("_L") ? name[..^1] + "R" : name[..^1] + "L"), otherGripper = Find(GetGripper(other.name));
        gripper = Find(GetGripper(name));
        if (gripper == null || !board.TryGetControl(name, out hold) || !board.TryGetControl(name + "_Side", out side)
            || !board.TryGetControl(name + "_Height", out height) || !board.TryGetControl(name + "_Reach", out reach)
            || !board.TryGetControl(name + "_Turn", out turn) || !board.TryGetControl(name + "_Grip", out grip)) return;

        view = Camera.main;
        machine = model;
        // The places of the model at rest, because the arms may be anywhere now
        Transform rest = model.Build.Definition.Prefab.GetComponentInChildren<ModelParts>(true).transform;
        Vector3 GetRest(string part) => model.Model.TransformPoint(rest.InverseTransformPoint(
            Array.Find(rest.GetComponentsInChildren<Transform>(true), one => one.name == part).position));
        Vector3 grips = (GetRest(name) + GetRest(other.name)) * 0.5f, grippers = (GetRest(gripper.name) + GetRest(otherGripper.name)) * 0.5f;
        Vector3 ahead = Vector3.ProjectOnPlane(grippers - grips, Vector3.up).normalized;
        table = grippers + Vector3.down * lookDown;
        stand = grips - ahead * distance;
        stand.y = player.Place.y;
        from = player.Place;
        lookAt = view.transform.position + view.transform.forward * Vector3.Distance(view.transform.position, table);
        progress = 0f;
        isTriggerMine = false;

        player.Hold();
        look.IsHeld = true;
        hold.SetByHand(1f);
    }

    private static string GetGripper(string hand) => hand.Replace("Hand_", "Slave_") + "_Hand";

    public void LetGo()
    {
        if (!IsHolding) return;
        hold.SetByHand(0f);
        machine = null;
        look.IsHeld = false;
        if (view != null) look.SetLook(view.transform.eulerAngles.y, Mathf.DeltaAngle(0f, view.transform.eulerAngles.x));
        player.LetGo();
    }

    private void Update()
    {
        if (!IsHolding || tools.IsPaused || Time.deltaTime <= 0f) return;
        Vector2 mouse = lookAction.ReadValue<Vector2>();
        if (lookAction.activeControl?.device is not Pointer) mouse *= stickSpeed * Time.deltaTime;
        mouse /= pixelsPerMetre * Screen.height / 1080f;
        Vector2 keys = move.ReadValue<Vector2>() * (keySpeed * Time.deltaTime);
        Move(side, mouse.x + keys.x);
        Move(height, mouse.y);
        Move(reach, keys.y);
        float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (wheel != 0f) turn.SetByHand(Mathf.Clamp01(turn.Get() + Mathf.Sign(wheel) * turnStep));

        if (press.WasPressedThisFrame())
        {
            isTriggerMine = true;
            grip.SetByHand(1f);
        }
        else if (isTriggerMine && press.WasReleasedThisFrame())
        {
            isTriggerMine = false;
            grip.SetByHand(0f);
        }
    }

    private static void Move(ControlBoard.Control way, float metres)
    {
        if (metres != 0f) way.SetByHand(Mathf.Clamp01(way.Get() + metres / way.Most));
    }

    private void LateUpdate()
    {
        if (!IsHolding) return;
        if (machine.Model == null || gripper == null || CameraController.IsTopDown)
        {
            LetGo();
            return;
        }
        progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / moveTime);
        float part = Mathf.SmoothStep(0f, 1f, progress);
        player.Place = Vector3.Lerp(from, stand, part);

        Vector3 wanted = Vector3.Lerp(table, gripper.position, follow);
        lookAt = Vector3.Lerp(lookAt, wanted, 1f - Mathf.Exp(-Time.deltaTime / followTime));
        view.transform.rotation = Quaternion.LookRotation(lookAt - view.transform.position);
        view.fieldOfView = Mathf.Lerp(look.BaseFOV, fieldOfView, part);
    }
}
