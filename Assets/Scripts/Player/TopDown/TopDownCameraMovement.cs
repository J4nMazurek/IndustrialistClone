using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// Top-down camera: WASD + sprint, screen edges, middle mouse drag and wheel zoom to the cursor.
// Zooming out also moves the camera further away with a narrower lens. The view ends up nearly
// orthographic, so tall buildings don't lean over their neighbours, but keeps its depth up close.
// Sits on the Player. CameraController turns it on and off, and pauses it while the camera flies in or out.
// Moves in Update before the construction tools, so the placement preview never lags behind the view.
[DefaultExecutionOrder(-99)]
public class TopDownCameraMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerInput playerInput;

    [Header("Keyboard")]
    [Tooltip("Screen heights per second, so it feels equally fast at every zoom level.")]
    [SerializeField, Min(0f)] private float moveSpeed = 1.1f;
    [SerializeField, Min(1f)] private float sprintMultiplier = 2.2f;
    [Tooltip("How quickly the camera reaches full speed. Higher is snappier.")]
    [SerializeField, Min(0.1f)] private float startResponse = 16f;
    [Tooltip("How quickly the camera stops. Lower glides further.")]
    [SerializeField, Min(0.1f)] private float stopResponse = 11f;

    [Header("Screen Edges")]
    [Tooltip("Move the camera with the mouse at the edge of the screen.")]
    [SerializeField] private bool edgePan = true;
    [Tooltip("Width of the edge zone as a fraction of the screen height.")]
    [SerializeField, Range(0.001f, 0.1f)] private float edgeSize = 0.015f;

    [Header("Middle Mouse Drag")]
    [Tooltip("How tightly the ground follows the cursor. Higher is more direct.")]
    [SerializeField, Min(0.1f)] private float dragResponse = 40f;
    [Tooltip("How quickly the camera settles after letting go mid-drag. Lower glides further.")]
    [SerializeField, Min(0.1f)] private float throwResponse = 6f;

    [Header("Zoom")]
    [Tooltip("Part of the current height that one wheel notch adds or removes.")]
    [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.15f;
    [SerializeField, Min(0.1f)] private float zoomResponse = 14f;
    [Tooltip("Heights are what a camera with the normal field of view would need to see the same area, in metres.")]
    [SerializeField, Min(1f)] private float minHeight = 12f;
    [SerializeField, Min(1f)] private float maxHeight = 60f;

    [Header("Lens")]
    [Tooltip("Field of view when fully zoomed in. Lower is flatter.")]
    [SerializeField, Range(5f, 60f)] private float closeFOV = 35f;
    [Tooltip("Field of view when fully zoomed out. Lower is flatter, 12 is almost orthographic.")]
    [SerializeField, Range(5f, 60f)] private float farFOV = 12f;
    [Tooltip("Extends the shadow distance while this camera is active, so shadows stay visible from high up.")]
    [SerializeField] private bool extendShadows = true;

    [Header("World")]
    [SerializeField] private float groundHeight = 0f;
    [Tooltip("How far the camera can go from the world centre on X and Z, in metres. 0 is unlimited.")]
    [SerializeField, Min(0f)] private float mapLimit = 500f;

    private const float MaxDeltaTime = 0.05f;

    // While paused something else moves the camera, but the view it will show is already known.
    public bool IsPaused { get; set; }

    public Vector3 GroundPoint => new(position.x, groundHeight, position.y);
    public float VisibleHeight => GetViewHeight(height);
    public float Height => height;   // above the ground, as if it had the lens of first person
    public float FieldOfView =>
        Mathf.Lerp(closeFOV, farFOV, Mathf.InverseLerp(minHeight, maxHeight, height));

    private InputAction moveAction, sprintAction;
    private float baseFOV;

    private Vector2 position;       // ground point under the camera (world X, Z)
    private float height;
    private float targetHeight;

    private Vector2 moveVelocity;   // keyboard and edges
    private Vector2 throwVelocity;  // left over from a drag

    private bool isDragging;
    private Vector2 lastDragCursor;
    private Vector2 pendingDrag;    // dragged distance the camera still has to catch up
    private Vector2 dragVelocity;   // speed of the current drag, becomes the throw on release

    private UniversalRenderPipelineAsset shadowPipeline;   // set while its shadow distance is changed
    private float originalShadowDistance;

    private void Awake()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();
        if (playerInput == null)
            playerInput = GetComponent<PlayerInput>();

        if (playerCamera == null || playerInput == null)
        {
            Debug.LogError("The top-down camera needs a Camera and a PlayerInput.", this);
            enabled = false;
            return;
        }

        baseFOV = playerCamera.fieldOfView;
    }

    private void Start()
    {
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        sprintAction = playerInput.actions.FindAction("Player/Sprint");
    }

    private void Update()
    {
        if (IsPaused)
        {
            StopMoving();
            return;
        }

        float deltaTime = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (deltaTime <= 0f) return;

        // The HUD turns the Player map off while a menu is open. Movement then glides to a stop.
        bool hasControl = moveAction.enabled;
        Mouse mouse = hasControl ? Mouse.current : null;
        Vector2 cursor = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        bool isCursorInside = mouse != null && Application.isFocused && IsInsideScreen(cursor);

        UpdateZoom(mouse, cursor, isCursorInside, deltaTime);
        UpdateDrag(mouse, cursor, isCursorInside, deltaTime);
        UpdateMove(hasControl, cursor, isCursorInside, deltaTime);

        position += (moveVelocity + throwVelocity) * deltaTime;
        ClampToMap();

        ApplyCamera();
    }

    private void OnDisable()
    {
        if (playerCamera != null)
            playerCamera.fieldOfView = baseFOV;

        if (shadowPipeline != null)
            shadowPipeline.shadowDistance = originalShadowDistance;
        shadowPipeline = null;
    }

    private void OnValidate() => maxHeight = Mathf.Max(maxHeight, minHeight);

    // Centres the view on a point, as seen from a height above the ground.
    public void SetView(Vector3 point, float newHeight)
    {
        position = new Vector2(point.x, point.z);
        height = Mathf.Clamp(newHeight, minHeight, maxHeight);
        ClampToMap();
        StopMoving();
    }

    // Lasts until this component is turned off.
    public void ExtendShadows(float farthestGround)
    {
        if (!extendShadows) return;

        if (shadowPipeline == null)
        {
            shadowPipeline = UniversalRenderPipeline.asset;
            if (shadowPipeline == null) return;
            originalShadowDistance = shadowPipeline.shadowDistance;
        }

        // Shadows fade out over the last part of the distance, so go a bit past the ground.
        shadowPipeline.shadowDistance = Mathf.Max(originalShadowDistance, farthestGround * 1.15f);
    }

    private void StopMoving()
    {
        moveVelocity = throwVelocity = dragVelocity = pendingDrag = Vector2.zero;
        targetHeight = height;
        isDragging = false;
    }

    private void UpdateZoom(Mouse mouse, Vector2 cursor, bool isCursorInside, float deltaTime)
    {
        if (isCursorInside)
        {
            float notches = mouse.scroll.ReadValue().y;
            // Depending on the project setting, Windows reports a notch as 1 or as 120.
            if (Mathf.Abs(notches) >= 40f) notches /= 120f;
            notches = Mathf.Clamp(notches, -5f, 5f);
            targetHeight = Mathf.Clamp(targetHeight * Mathf.Pow(1f - zoomStep, notches), minHeight, maxHeight);
        }

        float oldHeight = height;
        height = Mathf.Lerp(height, targetHeight, CameraMath.Ease(zoomResponse, deltaTime));

        // Keep the ground under the cursor where it is.
        if (isCursorInside && !isDragging)
        {
            Vector2 fromCentre = cursor - new Vector2(Screen.width, Screen.height) * 0.5f;
            position += fromCentre * (GetMetersPerPixel(oldHeight) - GetMetersPerPixel(height));
        }
    }

    private void UpdateDrag(Mouse mouse, Vector2 cursor, bool isCursorInside, float deltaTime)
    {
        if (mouse == null || !mouse.middleButton.isPressed)
            isDragging = false;
        else if (!isDragging && isCursorInside && mouse.middleButton.wasPressedThisFrame)
        {
            isDragging = true;
            lastDragCursor = cursor;
            throwVelocity = Vector2.zero;
        }

        if (isDragging)
        {
            pendingDrag -= (cursor - lastDragCursor) * GetMetersPerPixel(height);
            lastDragCursor = cursor;
        }

        Vector2 step = pendingDrag * CameraMath.Ease(dragResponse, deltaTime);
        pendingDrag -= step;
        position += step;

        if (isDragging)
        {
            dragVelocity = Vector2.Lerp(dragVelocity, step / deltaTime, CameraMath.Ease(20f, deltaTime));
        }
        else
        {
            throwVelocity += dragVelocity;
            dragVelocity = Vector2.zero;
            throwVelocity *= 1f - CameraMath.Ease(throwResponse, deltaTime);
        }
    }

    private void UpdateMove(bool hasControl, Vector2 cursor, bool isCursorInside, float deltaTime)
    {
        Vector2 input = hasControl ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (edgePan && isCursorInside && !isDragging)
            input += GetEdgeInput(cursor);
        input = Vector2.ClampMagnitude(input, 1f);

        float speed = moveSpeed * GetViewHeight(height);
        if (hasControl && sprintAction != null && sprintAction.IsPressed())
            speed *= sprintMultiplier;

        bool isMoving = input.sqrMagnitude > 0.0001f;
        moveVelocity = Vector2.Lerp(moveVelocity, input * speed,
            CameraMath.Ease(isMoving ? startResponse : stopResponse, deltaTime));

        // Steering takes over from a throw instead of fighting it.
        if (isMoving) throwVelocity *= 1f - CameraMath.Ease(startResponse, deltaTime);
    }

    private Vector2 GetEdgeInput(Vector2 cursor)
    {
        float zone = Mathf.Max(2f, edgeSize * Screen.height);
        return new Vector2(
            GetEdgeAxis(cursor.x, Screen.width, zone),
            GetEdgeAxis(cursor.y, Screen.height, zone));
    }

    // 0 at the inner side of the zone, full speed from halfway to the edge.
    private static float GetEdgeAxis(float value, float size, float zone)
    {
        float low = Mathf.Clamp01((zone - value) / zone * 2f);
        float high = Mathf.Clamp01((value - (size - 1f - zone)) / zone * 2f);
        return high - low;
    }

    private void ClampToMap()
    {
        if (mapLimit <= 0f) return;

        for (int axis = 0; axis < 2; axis++)
        {
            if (Mathf.Abs(position[axis]) <= mapLimit) continue;
            position[axis] = Mathf.Clamp(position[axis], -mapLimit, mapLimit);
            moveVelocity[axis] = throwVelocity[axis] = pendingDrag[axis] = 0f;
        }
    }

    private void ApplyCamera()
    {
        float fov = FieldOfView;
        float halfView = GetViewHeight(height) * 0.5f;
        // Far enough away for this lens to show exactly the same piece of ground.
        float distance = halfView / CameraMath.GetHalfTangent(fov);

        playerCamera.fieldOfView = fov;
        playerCamera.transform.position =
            new Vector3(position.x, groundHeight + distance, position.y);

        ExtendShadows(new Vector3(halfView * playerCamera.aspect, halfView, distance).magnitude);
    }

    // A confined cursor can sit exactly on the border, so allow a pixel of slack.
    private static bool IsInsideScreen(Vector2 cursor) =>
        cursor.x >= -1f && cursor.y >= -1f &&
        cursor.x <= Screen.width + 1f && cursor.y <= Screen.height + 1f;

    // Meters of ground visible from the bottom to the top of the screen.
    private float GetViewHeight(float cameraHeight) =>
        2f * cameraHeight * CameraMath.GetHalfTangent(baseFOV);

    private float GetMetersPerPixel(float cameraHeight) => GetViewHeight(cameraHeight) / Screen.height;
}
