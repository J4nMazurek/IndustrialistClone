using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// Switches between the first-person and the top-down view, and flies the camera from one to the other.
// Sits on the Player, next to the scripts of both views. They share one Camera, so it turns one of them off.
[RequireComponent(typeof(FirstPersonCameraMovement), typeof(FirstPersonPlayerMovement), typeof(TopDownCameraMovement))]
[RequireComponent(typeof(Collider), typeof(Rigidbody))]
public class CameraController : MonoBehaviour
{
    private const float MaxDeltaTime = 0.05f;

    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInput playerInput;
    [Tooltip("On the camera, with its settings.")]
    [SerializeField] private MachineShake machineShake;
    [Tooltip("Knows the rooms, so you land next to a building.")]
    [SerializeField] private MachineOperating operating;

    [Header("Transition")]
    [Tooltip("How far above your eyes the top-down view starts, in metres.")]
    [SerializeField] private float topDownCamHeight = 50f;
    [Tooltip("Seconds to fly up to the top-down view.")]
    [SerializeField, Min(0.01f)] private float riseTime = 0.7f;
    [Tooltip("Seconds to fly down into first person.")]
    [SerializeField, Min(0.01f)] private float landTime = 0.9f;
    [Tooltip("How far around the view centre to look for free ground to land on, in metres.")]
    [SerializeField, Min(0f)] private float landingSearchRadius = 100f;
    [Tooltip("If the view moved less than this, in metres, you come back to where you left. Also inside a building.")]
    [SerializeField, Min(0f)] private float returnDistance = 3f;

    // Which view it is, or which one the camera flies to. All other code asks this.
    [NoAutoStaticsCleanup]
    public static bool IsTopDown { get; private set; }

    private FirstPersonCameraMovement firstPersonCamera;
    private FirstPersonPlayerMovement firstPersonMovement;
    private TopDownCameraMovement topDownCamera;
    private Collider playerCollider;
    private Rigidbody body;
    private InputAction switchCamera;

    // First person end of the flight. The other end comes from the top-down camera.
    private Vector3 eyePosition;
    private float eyeYaw, eyePitch, eyeFOV;

    private bool isFlying;
    private float progress;   // of the flight, 0 to 1

    private void Awake()
    {
        IsTopDown = false; // statics survive between play sessions when domain reload is off
    }

    private void Start()
    {
        firstPersonCamera = GetComponent<FirstPersonCameraMovement>();
        firstPersonMovement = GetComponent<FirstPersonPlayerMovement>();
        topDownCamera = GetComponent<TopDownCameraMovement>();
        playerCollider = GetComponent<Collider>();
        body = GetComponent<Rigidbody>();

        if (!playerCamera || !playerInput || !machineShake || !operating || !firstPersonCamera || !firstPersonMovement ||
            !topDownCamera || !playerCollider || !body)
        {
            Debug.LogError("The Camera Controller needs a camera, player input, machine shake and operating in the Inspector, " +
                "and the scripts of both views, a Collider and a Rigidbody on the same object.", this);
            enabled = false;
            return;
        }

        topDownCamera.enabled = false;
        machineShake.enabled = true;
        switchCamera = playerInput.actions.FindAction("Player/SwitchCamera", true);
    }

    private void Update()
    {
        if (isFlying) Fly();
        else if (switchCamera.WasPressedThisFrame()) SwitchCameraMode();
    }

    public void SwitchCameraMode()
    {
        if (isFlying) return;

        if (IsTopDown) StartLanding();
        else StartRising();

        isFlying = true;
        progress = 0f;
    }

    // For a save
    public PlayerPlace GetPlace() => new()
    {
        Position = body.position, Yaw = firstPersonCamera.Yaw, Pitch = firstPersonCamera.Pitch,
        IsTopDown = IsTopDown, ViewCenter = topDownCamera.GroundPoint, ViewHeight = topDownCamera.Height
    };

    // Right away, without flying there. Only from first person.
    public void GoTo(PlayerPlace place)
    {
        transform.position = place.Position;
        body.position = place.Position;
        firstPersonCamera.Face(place.Yaw, place.Pitch);
        if (!place.IsTopDown) return;

        StartRising();
        topDownCamera.SetView(place.ViewCenter, place.ViewHeight);
        isFlying = true;
        progress = 1f;   // the next frame lands it there
    }

    private void StartRising()
    {
        eyePosition = playerCamera.transform.position;
        eyeYaw = firstPersonCamera.Yaw;
        eyePitch = Mathf.DeltaAngle(0f, playerCamera.transform.eulerAngles.x);
        eyeFOV = playerCamera.fieldOfView;

        playerCollider.enabled = false;
        body.Sleep();
        firstPersonCamera.enabled = false;
        firstPersonMovement.enabled = false;
        machineShake.enabled = false;

        topDownCamera.SetView(eyePosition, eyePosition.y - topDownCamera.GroundPoint.y + topDownCamHeight);
        topDownCamera.IsPaused = true;
        topDownCamera.enabled = true;

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        IsTopDown = true;
    }

    // Brings the player to the centre of the view, or next to the building that is there.
    // Who didn't move the view comes back to the same spot, which can be upstairs in a building.
    private void StartLanding()
    {
        topDownCamera.IsPaused = true;
        if (!CanReturn())
            firstPersonMovement.TryTeleport(topDownCamera.GroundPoint, landingSearchRadius, operating.IsInRoom);

        // Facing the way that was up on screen, so nothing spins on the way down.
        firstPersonCamera.SetLook(0f, 0f);
        eyePosition = transform.TransformPoint(firstPersonCamera.RestPosition);
        eyeYaw = eyePitch = 0f;
        eyeFOV = firstPersonCamera.BaseFOV;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        IsTopDown = false;
    }

    // Only in a room, because outside something may have been built there
    private bool CanReturn()
    {
        Vector3 moved = topDownCamera.GroundPoint - body.position;
        moved.y = 0f;
        return moved.magnitude < returnDistance && operating.IsInRoom(body.position);
    }

    private void Fly()
    {
        float duration = IsTopDown ? riseTime : landTime;
        progress += Mathf.Min(Time.deltaTime, MaxDeltaTime) / duration;

        if (progress < 1f)
        {
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            MoveCamera(IsTopDown ? eased : 1f - eased);
            return;
        }

        isFlying = false;
        topDownCamera.IsPaused = false;
        if (IsTopDown) MoveCamera(1f);
        else FinishLanding();
    }

    private void FinishLanding()
    {
        topDownCamera.enabled = false; // also puts the field of view and shadows back
        playerCamera.transform.localPosition = firstPersonCamera.RestPosition;
        playerCamera.transform.rotation = Quaternion.identity;
        playerCollider.enabled = true;
        body.WakeUp();
        firstPersonCamera.enabled = true;
        firstPersonMovement.enabled = true;
        machineShake.enabled = true;
    }

    // 0 is first person, 1 is top-down.
    private void MoveCamera(float blend)
    {
        Vector3 ground = topDownCamera.GroundPoint;

        // Zooming by a steady ratio looks like one even movement from start to end.
        float eyeView = 2f * Mathf.Max(0.1f, eyePosition.y - ground.y) * CameraMath.GetHalfTangent(eyeFOV);
        float view = eyeView * Mathf.Pow(topDownCamera.VisibleHeight / eyeView, blend);
        float fov = Mathf.Lerp(eyeFOV, topDownCamera.FieldOfView, blend);
        float distance = view * 0.5f / CameraMath.GetHalfTangent(fov);

        // Move sideways while high up, so the last part goes straight down past the buildings.
        Vector3 position = Vector3.Lerp(eyePosition, ground, Mathf.SmoothStep(0f, 1f, (blend - 0.5f) * 2f));
        position.y = ground.y + distance;

        // Look straight down for most of the way, and level out near the ground.
        float pitch = Mathf.Lerp(eyePitch, 90f, Mathf.SmoothStep(0f, 1f, blend / 0.75f));
        float yaw = Mathf.LerpAngle(eyeYaw, 0f, blend);

        playerCamera.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        playerCamera.fieldOfView = fov;
        topDownCamera.ExtendShadows(new Vector2(distance, view).magnitude);
    }
}
