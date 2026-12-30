using UnityEngine;
using UnityEngine.InputSystem;

// How a press of the left button is going. Released only comes for a press that wasn't cut short.
public enum PressState { None, Started, Held, Released }

// The mouse and the construction keys, for all tools: where the cursor is on the ground, what it points at,
// and how a press or a drag is going. Tools can follow a press in two ways:
// ReadPress tells the whole story of one press, from going down to coming up. Building, wiring and deleting use it.
// TryStartPress only tells when it goes down. Drawing pipes and copying go on after the button is up, so they
// look at HasPress, IsButtonDown and IsButtonReleased themselves.
// Sits on "Construction tools".
public class ToolPointer : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private WorldController worldController;

    [Header("Clicking and dragging")]
    [Tooltip("Letting go of the mouse sooner than this counts as a click instead of a drag, in seconds. For drawing pipes and copying.")]
    [SerializeField, Min(0f)] private float clickTime = 0.2f;
    [Tooltip("How far the mouse has to move before a press counts as dragging, in pixels on a 1080p screen. For building and deleting.")]
    [SerializeField, Min(0f)] private float dragDistance = 12f;

    public bool IsOverHUD { get; set; }

    // The left button went down in the world and that press still counts. A press on the HUD doesn't, and a panel,
    // another window or a right click cuts it short.
    public bool HasPress { get; private set; }

    public Vector3 PressPoint => pressPoint;   // on the ground
    public bool IsButtonDown => leftClick.IsPressed();
    public bool IsButtonReleased => leftClick.WasReleasedThisFrame();
    public bool IsHolding => HasPress && IsButtonDown;
    public bool IsQuickPress => Time.unscaledTime - pressTime < clickTime;

    public bool IsRightClicked => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
    public bool IsRotatePressed => rotateBuild.WasPressedThisFrame();

    // Shift, unless the input asset gets a ChainPipes action for it
    public bool IsChainHeld => chainPipes != null
        ? chainPipes.IsPressed()
        : Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

    private InputAction leftClick;
    private InputAction rotateBuild;
    private InputAction chainPipes;

    private Vector3 pressPoint;
    private float pressTime;
    private bool endedAtOnce;        // the button came up in the same frame it went down
    private int ignoredFrame = -1;

    private void Start()
    {
        leftClick = playerInput.actions.FindAction("Construction/PlaceBuild", true);
        rotateBuild = playerInput.actions.FindAction("Construction/Rotate", true);
        chainPipes = playerInput.actions.FindAction("Construction/ChainPipes");
    }

    // Switching to another window cuts a press short. The button may come up over there, unseen.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) DropPress();
    }

    // Follows the left button from a press on the ground until it comes up. Call it once per frame.
    public PressState ReadPress()
    {
        if (leftClick.WasPressedThisFrame())
        {
            endedAtOnce = !IsButtonDown;
            StartPress();
            HasPress = HasPress && TryGetGroundPoint(out pressPoint);
            return HasPress ? PressState.Started : PressState.None;
        }

        if (!HasPress) return PressState.None;
        if (IsButtonDown) return PressState.Held;
        HasPress = false;
        return endedAtOnce || IsButtonReleased ? PressState.Released : PressState.None;
    }

    // True in the frame the button goes down in the world
    public bool TryStartPress()
    {
        if (!leftClick.WasPressedThisFrame()) return false;
        StartPress();
        return HasPress;
    }

    private void StartPress()
    {
        HasPress = !IsOverHUD && Time.frameCount != ignoredFrame;
        pressTime = Time.unscaledTime;
    }

    public void DropPress() => HasPress = false;

    // For when a tool starts, so the click that did that doesn't also count for the tool
    public void IgnoreClicksThisFrame() => ignoredFrame = Time.frameCount;

    // Far enough from the pressed spot to mean it. In pixels, so a shaky click stays a click at every zoom,
    // but from the spot on the ground, so moving the camera counts as dragging too.
    public bool HasDragged()
    {
        Vector2 pressedOnScreen = Camera.main.WorldToScreenPoint(pressPoint);
        return Vector2.Distance(pressedOnScreen, Mouse.current.position.ReadValue()) > ToPixels(dragDistance);
    }

    public static float ToPixels(float pixelsAt1080p) => pixelsAt1080p * Screen.height / 1080f;

    // Construction only works in the top-down view. There the cursor points at the ground, straight through
    // any building in between.
    public bool TryGetGroundPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (!TryGetCursorRay(out Ray ray) ||
            !new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance);
        return true;
    }

    // Bottom-left cell of a footprint of this size that is centred on the point
    public static Vector2Int GetOriginAround(Vector3 point, Vector2Int size) => new(
        Mathf.FloorToInt(point.x - size.x * 0.5f + 0.5f),
        Mathf.FloorToInt(point.z - size.y * 0.5f + 0.5f));

    // The building or pipe right under the cursor, 0 = nothing
    public int GetPointedID() =>
        TryGetHit(out RaycastHit hit) && worldController.Models.TryGetInstance(hit, out int instanceID) ? instanceID : 0;

    // Under the cursor from above, or straight ahead in first person. Only the last one has a maximum distance.
    public bool TryGetPointedAt(float maxDistance, out Build build, out Pipe pipe)
    {
        build = null;
        pipe = null;
        int instanceID = 0;
        if (!CameraController.IsTopDown) instanceID = GetIDAhead(maxDistance);
        else if (!IsOverHUD) instanceID = GetPointedID();
        return worldController.World.Builds.TryGetValue(instanceID, out build) ||
            worldController.World.Pipes.TryGetValue(instanceID, out pipe);
    }

    private int GetIDAhead(float maxDistance)
    {
        if (Camera.main == null) return 0;
        Transform eye = Camera.main.transform;
        return Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, maxDistance) &&
            worldController.Models.TryGetInstance(hit, out int instanceID) ? instanceID : 0;
    }

    private static bool TryGetHit(out RaycastHit hit)
    {
        hit = default;
        return TryGetCursorRay(out Ray ray) && Physics.Raycast(ray, out hit, Mathf.Infinity);
    }

    private static bool TryGetCursorRay(out Ray ray)
    {
        ray = default;
        if (Mouse.current == null || Camera.main == null) return false;
        ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        return true;
    }
}
