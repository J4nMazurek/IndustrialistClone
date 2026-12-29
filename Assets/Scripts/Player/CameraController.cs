using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using Unity.Scripting.LifecycleManagement;

[RequireComponent(typeof(FirstPersonCameraMovement),typeof(FirstPersonPlayerMovement),typeof(TopDownCameraMovement)),
RequireComponent(typeof(Collider),typeof(Rigidbody))]
public class CameraController : MonoBehaviour
{
    
    [SerializeField] private Camera cam;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField, FormerlySerializedAs("thirdPersonCamHeight")] private float topDownCamHeight = 50f;

    [Header("Transition")]
    [Tooltip("Seconds to fly up to the top-down view.")]
    [SerializeField, Min(0.01f)] private float riseTime = 0.7f;
    [Tooltip("Seconds to fly down into first person.")]
    [SerializeField, Min(0.01f)] private float landTime = 0.9f;
    [Tooltip("How far around the view centre to look for free ground to land on.")]
    [SerializeField, Min(0f)] private float landingSearchRadius = 100f;

    [Header("Shake")]
    [Tooltip("How much the view trembles next to heavy machines that are working. 0 turns it off.")]
    [SerializeField, Range(0f, 1f)] private float machineShake = 1f;
    private MachineShake shake;

    private FirstPersonCameraMovement Fcam;
    private FirstPersonPlayerMovement Fplayer;
    private TopDownCameraMovement Tcam;

    private Collider col;
    private Rigidbody rb;

    // First person end of the flight. The other end comes from the top-down camera.
    private Vector3 eyePosition;
    private float eyeYaw, eyePitch, eyeFOV;
    private float progress;
    private bool transitioning;

    private InputAction switchCamera;

    bool isFirstPerson = true;

    // The HUD reads this to know which cursor to go back to after a menu.
    [NoAutoStaticsCleanup]
    public static bool IsTopDown { get; private set; }

    void Awake()
    {
        IsTopDown = false; // statics survive between play sessions when domain reload is off
    }

    void Start()
    {
        Fcam = GetComponent<FirstPersonCameraMovement>();
        Fplayer = GetComponent<FirstPersonPlayerMovement>();
        Tcam = GetComponent<TopDownCameraMovement>();
        col = GetComponent<Collider>();
        rb = GetComponent<Rigidbody>();
        if(!Fcam || !Tcam || !Fplayer || !col || !rb)
            Debug.Log("fuck");
        Tcam.enabled = false;

        switchCamera = playerInput.actions.FindAction("Player/SwitchCamera");
        shake = new MachineShake(cam, FindAnyObjectByType<WorldController>());
    }

    void OnDestroy() => shake?.Dispose();

    void LateUpdate() => shake?.Update(machineShake, isFirstPerson && !transitioning, Time.deltaTime);

    void Update()
    {
        if (transitioning)
        {
            UpdateTransition();
            return;
        }

        if (switchCamera.WasPressedThisFrame())
        {
            SwitchCameraMode();
        }
    }

    public void SwitchCameraMode()
    {
        if (transitioning) return;

        if (isFirstPerson) StartRising();
        else StartLanding();

        isFirstPerson = !isFirstPerson;
        transitioning = true;
        progress = 0f;
    }

    void StartRising()
    {
        eyePosition = cam.transform.position;
        eyeYaw = Fcam.Yaw;
        eyePitch = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x);
        eyeFOV = cam.fieldOfView;

        col.enabled = false;
        rb.Sleep();
        Fcam.enabled = false;
        Fplayer.enabled = false;

        Tcam.SetView(eyePosition, eyePosition.y - Tcam.GroundPoint.y + topDownCamHeight);
        Tcam.Paused = true;
        Tcam.enabled = true;

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        IsTopDown = true;
    }

    // Brings the player to the centre of the view, or next to the building that is there.
    void StartLanding()
    {
        Tcam.Paused = true;
        Fplayer.TryTeleport(Tcam.GroundPoint, landingSearchRadius);

        // Facing the way that was up on screen, so nothing spins on the way down.
        Fcam.SetLook(0f, 0f);
        eyePosition = transform.TransformPoint(Fcam.RestPosition);
        eyeYaw = eyePitch = 0f;
        eyeFOV = Fcam.BaseFOV;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        IsTopDown = false;
    }

    void UpdateTransition()
    {
        progress += Mathf.Min(Time.deltaTime, 0.05f) / (isFirstPerson ? landTime : riseTime);

        if (progress < 1f)
        {
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            MoveCamera(isFirstPerson ? 1f - eased : eased);
            return;
        }

        transitioning = false;
        Tcam.Paused = false;

        if (!isFirstPerson)
        {
            MoveCamera(1f);
            return;
        }

        Tcam.enabled = false; // also puts the field of view and shadows back
        cam.transform.localPosition = Fcam.RestPosition;
        cam.transform.rotation = Quaternion.identity;
        col.enabled = true;
        rb.WakeUp();
        Fcam.enabled = true;
        Fplayer.enabled = true;
    }

    // 0 is first person, 1 is top-down.
    void MoveCamera(float blend)
    {
        Vector3 ground = Tcam.GroundPoint;

        // Zooming by a steady ratio looks like one even movement from start to end.
        float eyeView = 2f * Mathf.Max(0.1f, eyePosition.y - ground.y) * HalfTan(eyeFOV);
        float view = eyeView * Mathf.Pow(Tcam.VisibleHeight / eyeView, blend);
        float fov = Mathf.Lerp(eyeFOV, Tcam.FieldOfView, blend);
        float distance = view * 0.5f / HalfTan(fov);

        // Move sideways while high up, so the last part goes straight down past the buildings.
        Vector3 position = Vector3.Lerp(eyePosition, ground, Mathf.SmoothStep(0f, 1f, (blend - 0.5f) * 2f));
        position.y = ground.y + distance;

        // Look straight down for most of the way, and level out near the ground.
        float pitch = Mathf.Lerp(eyePitch, 90f, Mathf.SmoothStep(0f, 1f, blend / 0.75f));
        float yaw = Mathf.LerpAngle(eyeYaw, 0f, blend);

        cam.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        cam.fieldOfView = fov;
        Tcam.ExtendShadows(new Vector2(distance, view).magnitude);
    }

    static float HalfTan(float fov) => Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
}
