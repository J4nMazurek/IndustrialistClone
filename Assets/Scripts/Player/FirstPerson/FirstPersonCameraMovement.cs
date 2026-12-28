using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
[DefaultExecutionOrder(-99)]
public class FirstPersonCameraMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float controllerSensitivity = 180f;
    [SerializeField, Range(0f, 89f)] private float maxLookAngle = 89f;

    [Header("Camera Effects")]
    [SerializeField, Min(0f)] private float cameraHeightResponse = 16f;
    [SerializeField, Min(0f)] private float sprintFOVBoost = 4f;
    [SerializeField, Min(0f)] private float slideFOVBoost = 8f;
    [SerializeField, Min(0f)] private float fovResponse = 9f;

    private FirstPersonPlayerMovement playerMovement;
    [SerializeField]
    private PlayerInput playerInput;

    private InputAction lookAction;

    private float yaw;
    private float pitch;
    private Vector3 cameraRestPosition;
    private float baseFOV;

    public float Yaw => yaw;
    public Vector3 RestPosition => cameraRestPosition;
    public float BaseFOV => baseFOV;

    public void SetLook(float newYaw, float newPitch)
    {
        yaw = Mathf.Repeat(newYaw, 360f);
        pitch = Mathf.Clamp(newPitch, -maxLookAngle, maxLookAngle);
    }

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

        cameraRestPosition = playerCamera.transform.localPosition;

        yaw = playerCamera.transform.eulerAngles.y;

        pitch = Mathf.DeltaAngle(
            0f, playerCamera.transform.eulerAngles.x
        );

        baseFOV = playerCamera.fieldOfView;
    }

    private void Start()
    {
        lookAction = playerInput.actions.FindAction("Player/Look", true);

        Cursor.lockState = CursorLockMode.Locked;
    }

    private void Update()
    {
        if (lookAction == null)
            return;

        HandleLook();
        HandleCameraEffects();
    }

    private void HandleLook()
    {
        if (!lookAction.enabled)
            return;

        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        bool isPointer = lookAction.activeControl?.device is Pointer;

        float multiplier = isPointer
            ? mouseSensitivity
            : controllerSensitivity * Time.deltaTime;

        yaw = Mathf.Repeat(yaw + lookInput.x * multiplier, 360f);

        pitch = Mathf.Clamp(
            pitch - lookInput.y * multiplier,
            -maxLookAngle,
            maxLookAngle
        );

        playerCamera.transform.rotation =
            Quaternion.Euler(pitch, yaw, 0f);
    }

    private void HandleCameraEffects()
    {
        float speed = playerMovement.Speed;

        float sprintAmount = Mathf.InverseLerp(
            playerMovement.WalkSpeed,
            playerMovement.SprintSpeed,
            speed
        );

        float slideAmount = Mathf.InverseLerp(
            playerMovement.SprintSpeed,
            Mathf.Max(
                playerMovement.SprintSpeed + 0.01f,
                playerMovement.SlideMaxSpeed
            ),
            speed
        );

        float targetFOV = baseFOV +
            sprintFOVBoost * sprintAmount +
            Mathf.Max(0f, slideFOVBoost - sprintFOVBoost) * slideAmount;

        playerCamera.fieldOfView = Mathf.Lerp(
            playerCamera.fieldOfView,
            targetFOV,
            1f - Mathf.Exp(-fovResponse * Time.deltaTime)
        );

        Vector3 targetCameraPosition = cameraRestPosition +
            Vector3.down * playerMovement.HeightDifference;

        playerCamera.transform.localPosition = Vector3.Lerp(
            playerCamera.transform.localPosition,
            targetCameraPosition,
            1f - Mathf.Exp(-cameraHeightResponse * Time.deltaTime)
        );
    }
}