using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// Top-down camera: WASD + sprint, screen edges, middle mouse drag and wheel zoom to the cursor.
// Zooming out also moves the camera further away with a narrower lens. The view ends up nearly
// orthographic, so tall buildings don't lean over their neighbours, but keeps its depth up close.
// CameraController turns it on and off, and pauses it while the camera flies in or out.
// Moves in Update before the building system, so the placement preview never lags behind the view.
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
    [Tooltip("Heights are what a camera with the normal field of view would need to see the same area.")]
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
    [Tooltip("How far the camera can go from the world centre on X and Z. 0 is unlimited.")]
    [SerializeField, Min(0f)] private float mapLimit = 500f;

    private const float MaxDeltaTime = 0.05f;

    private InputAction moveAction, sprintAction;

    private Vector2 position;       // ground point under the camera (world X, Z)
    private Vector2 moveVelocity;   // keyboard and edges
    private Vector2 throwVelocity;  // left over from a drag
    private Vector2 dragVelocity;   // speed of the current drag, becomes the throw on release
    private Vector2 pendingDrag;    // dragged distance the camera still has to catch up
    private Vector2 lastDragCursor;
    private bool dragging;
    private float height, targetHeight;
    private float baseFOV;

    private UniversalRenderPipelineAsset shadowPipeline;   // set while its shadow distance is changed
    private float originalShadowDistance;

    // While paused something else moves the camera, but the view it will show is already known.
    public bool Paused { get; set; }
    public Vector3 GroundPoint => new(position.x, groundHeight, position.y);
    public float VisibleHeight => ViewHeight(height);
    public float FieldOfView =>
        Mathf.Lerp(closeFOV, farFOV, Mathf.InverseLerp(minHeight, maxHeight, height));

    // Centres the view on a point, as seen from a height above the ground.
    public void SetView(Vector3 point, float newHeight)
    {
        position = new Vector2(point.x, point.z);
        height = targetHeight = Mathf.Clamp(newHeight, minHeight, maxHeight);
        ClampToMap();
        StopMoving();
    }

    private void StopMoving()
    {
        moveVelocity = throwVelocity = dragVelocity = pendingDrag = Vector2.zero;
        targetHeight = height;
        dragging = false;
    }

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

    private void OnDisable()
    {
        if (playerCamera != null)
            playerCamera.fieldOfView = baseFOV;

        if (shadowPipeline != null)
            shadowPipeline.shadowDistance = originalShadowDistance;
        shadowPipeline = null;
    }

    private void Start()
    {
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        sprintAction = playerInput.actions.FindAction("Player/Sprint");
    }

    private void Update()
    {
        if (Paused)
        {
            StopMoving();
            return;
        }

        float dt = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        // The HUD turns the Player map off while a menu is open. Movement then glides to a stop.
        bool hasControl = moveAction.enabled;
        Mouse mouse = hasControl ? Mouse.current : null;
        Vector2 cursor = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        bool cursorInside = mouse != null && Application.isFocused && IsInsideScreen(cursor);

        UpdateZoom(mouse, cursor, cursorInside, dt);
        UpdateDrag(mouse, cursor, cursorInside, dt);
        UpdateMove(hasControl, cursor, cursorInside, dt);

        position += (moveVelocity + throwVelocity) * dt;
        ClampToMap();

        ApplyCamera();
    }

    private void ApplyCamera()
    {
        float fov = FieldOfView;
        float halfView = ViewHeight(height) * 0.5f;
        // Far enough away for this lens to show exactly the same piece of ground.
        float distance = halfView / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

        playerCamera.fieldOfView = fov;
        playerCamera.transform.position =
            new Vector3(position.x, groundHeight + distance, position.y);

        ExtendShadows(new Vector3(halfView * playerCamera.aspect, halfView, distance).magnitude);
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

    private void UpdateZoom(Mouse mouse, Vector2 cursor, bool cursorInside, float dt)
    {
        if (cursorInside)
        {
            float notches = mouse.scroll.ReadValue().y;
            // Depending on the project setting, Windows reports a notch as 1 or as 120.
            if (Mathf.Abs(notches) >= 40f) notches /= 120f;

            targetHeight = Mathf.Clamp(
                targetHeight * Mathf.Pow(1f - zoomStep, Mathf.Clamp(notches, -5f, 5f)),
                minHeight, maxHeight);
        }

        float oldHeight = height;
        height = Mathf.Lerp(height, targetHeight, Ease(zoomResponse, dt));

        // Keep the ground under the cursor where it is.
        if (cursorInside && !dragging)
        {
            Vector2 fromCentre = cursor - new Vector2(Screen.width, Screen.height) * 0.5f;
            position += fromCentre * (MetersPerPixel(oldHeight) - MetersPerPixel(height));
        }
    }

    private void UpdateDrag(Mouse mouse, Vector2 cursor, bool cursorInside, float dt)
    {
        if (mouse == null || !mouse.middleButton.isPressed)
            dragging = false;
        else if (!dragging && cursorInside && mouse.middleButton.wasPressedThisFrame)
        {
            dragging = true;
            lastDragCursor = cursor;
            throwVelocity = Vector2.zero;
        }

        if (dragging)
        {
            pendingDrag -= (cursor - lastDragCursor) * MetersPerPixel(height);
            lastDragCursor = cursor;
        }

        Vector2 step = pendingDrag * Ease(dragResponse, dt);
        pendingDrag -= step;
        position += step;

        if (dragging)
        {
            dragVelocity = Vector2.Lerp(dragVelocity, step / dt, Ease(20f, dt));
        }
        else
        {
            throwVelocity += dragVelocity;
            dragVelocity = Vector2.zero;
            throwVelocity *= 1f - Ease(throwResponse, dt);
        }
    }

    private void UpdateMove(bool hasControl, Vector2 cursor, bool cursorInside, float dt)
    {
        Vector2 input = hasControl ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (edgePan && cursorInside && !dragging)
            input += EdgeInput(cursor);
        input = Vector2.ClampMagnitude(input, 1f);

        float speed = moveSpeed * ViewHeight(height);
        if (hasControl && sprintAction != null && sprintAction.IsPressed())
            speed *= sprintMultiplier;

        bool moving = input.sqrMagnitude > 0.0001f;
        moveVelocity = Vector2.Lerp(moveVelocity, input * speed,
            Ease(moving ? startResponse : stopResponse, dt));

        // Steering takes over from a throw instead of fighting it.
        if (moving) throwVelocity *= 1f - Ease(startResponse, dt);
    }

    private Vector2 EdgeInput(Vector2 cursor)
    {
        float zone = Mathf.Max(2f, edgeSize * Screen.height);
        return new Vector2(
            EdgeAxis(cursor.x, Screen.width, zone),
            EdgeAxis(cursor.y, Screen.height, zone));
    }

    // 0 at the inner side of the zone, full speed from halfway to the edge.
    private static float EdgeAxis(float value, float size, float zone)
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

    // A confined cursor can sit exactly on the border, so allow a pixel of slack.
    private static bool IsInsideScreen(Vector2 cursor) =>
        cursor.x >= -1f && cursor.y >= -1f &&
        cursor.x <= Screen.width + 1f && cursor.y <= Screen.height + 1f;

    // Meters of ground visible from the bottom to the top of the screen.
    private float ViewHeight(float cameraHeight) =>
        2f * cameraHeight * Mathf.Tan(baseFOV * 0.5f * Mathf.Deg2Rad);

    private float MetersPerPixel(float cameraHeight) => ViewHeight(cameraHeight) / Screen.height;

    // Smoothing that behaves the same at every frame rate.
    private static float Ease(float response, float dt) => 1f - Mathf.Exp(-response * dt);

    private void OnValidate() => maxHeight = Mathf.Max(maxHeight, minHeight);
}
