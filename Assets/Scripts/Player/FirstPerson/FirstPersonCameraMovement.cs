using UnityEngine;
using UnityEngine.InputSystem;

// Looking around in first person, and what running, sliding and crouching do to the view.
// Sits on the Player. CameraController turns it off in the top-down view.
[RequireComponent(typeof(PlayerInput))]
[DefaultExecutionOrder(-99)]
public class FirstPersonCameraMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInput playerInput;

    [Header("Look")]
    [Tooltip("Degrees per pixel.")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float controllerSensitivity = 180f;
    [SerializeField, Range(0f, 89f)] private float maxLookAngle = 89f;

    [Header("Camera Effects")]
    [Tooltip("How quickly the view follows when you crouch. Higher is snappier.")]
    [SerializeField, Min(0f)] private float cameraHeightResponse = 16f;
    [Tooltip("Degrees added to the field of view at full speed.")]
    [SerializeField, Min(0f)] private float sprintFOVBoost = 4f;
    [SerializeField, Min(0f)] private float slideFOVBoost = 8f;
    [SerializeField, Min(0f)] private float fovResponse = 9f;

    public float Yaw { get; private set; }
    public Vector3 RestPosition { get; private set; }   // of the camera when standing, from the player
    public float BaseFOV { get; private set; }          // when walking or standing still
    public bool IsHeld { get; set; }                    // the mouse moves a lever now instead of the view

    private FirstPersonPlayerMovement playerMovement;
    private InputAction lookAction;
    public float Pitch => pitch;
    private float pitch;

    private void Awake()
    {
        playerMovement = GetComponent<FirstPersonPlayerMovement>();

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();

        if (playerCamera == null)
        {
            Debug.LogError("Player camera is missing.", this);
            enabled = false;
            return;
        }

        RestPosition = playerCamera.transform.localPosition;
        BaseFOV = playerCamera.fieldOfView;
        Yaw = playerCamera.transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, playerCamera.transform.eulerAngles.x);
    }

    private void Start()
    {
        lookAction = playerInput.actions.FindAction("Player/Look", true);
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void Update()
    {
        if (lookAction == null) return;
        UpdateLook();
        UpdateFieldOfView();
        UpdateHeight();
    }

    public void SetLook(float newYaw, float newPitch)
    {
        Yaw = Mathf.Repeat(newYaw, 360f);
        pitch = Mathf.Clamp(newPitch, -maxLookAngle, maxLookAngle);
    }

    // The same without waiting for the mouse to move
    public void Face(float newYaw, float newPitch)
    {
        SetLook(newYaw, newPitch);
        playerCamera.transform.rotation = Quaternion.Euler(pitch, Yaw, 0f);
    }

    private void UpdateLook()
    {
        if (!lookAction.enabled || IsHeld) return;

        Vector2 lookInput = lookAction.ReadValue<Vector2>();

        // A mouse gives how far it moved this frame, a stick how far it is held
        bool isPointer = lookAction.activeControl?.device is Pointer;
        float sensitivity = isPointer ? mouseSensitivity : controllerSensitivity * Time.deltaTime;

        SetLook(Yaw + lookInput.x * sensitivity, pitch - lookInput.y * sensitivity);
        playerCamera.transform.rotation = Quaternion.Euler(pitch, Yaw, 0f);
    }

    private void UpdateFieldOfView()
    {
        float speed = playerMovement.Speed;
        float walkSpeed = playerMovement.WalkSpeed;
        float sprintSpeed = playerMovement.SprintSpeed;
        float slideSpeed = Mathf.Max(sprintSpeed + 0.01f, playerMovement.SlideMaxSpeed);

        float sprintAmount = Mathf.InverseLerp(walkSpeed, sprintSpeed, speed);
        float slideAmount = Mathf.InverseLerp(sprintSpeed, slideSpeed, speed);

        float targetFOV = BaseFOV +
            sprintFOVBoost * sprintAmount +
            Mathf.Max(0f, slideFOVBoost - sprintFOVBoost) * slideAmount;

        playerCamera.fieldOfView = Mathf.Lerp(
            playerCamera.fieldOfView,
            targetFOV,
            CameraMath.Ease(fovResponse, Time.deltaTime));
    }

    private void UpdateHeight()
    {
        Vector3 targetPosition = RestPosition + Vector3.down * playerMovement.HeightDifference;

        playerCamera.transform.localPosition = Vector3.Lerp(
            playerCamera.transform.localPosition,
            targetPosition,
            CameraMath.Ease(cameraHeightResponse, Time.deltaTime));
    }
}
