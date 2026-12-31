using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Walking, sprinting, jumping, crouching and sliding in first person. Sits on the Player.
// Sliding has its own file, FirstPersonPlayerMovement.Sliding.cs. CameraController turns this off in the
// top-down view.
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
[RequireComponent(typeof(FirstPersonCameraMovement))]
[DefaultExecutionOrder(-100)]
public partial class FirstPersonPlayerMovement : MonoBehaviour
{
    private const float LeastInput = 0.001f;   // squared, less counts as none

    [Header("References")]
    [SerializeField] private PlayerInput playerInput;

    [Header("Movement, speeds in m/s")]
    [SerializeField, Min(0f)] private float walkSpeed = 5.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 8.5f;
    [SerializeField, Min(0f)] private float crouchSpeed = 3.5f;
    [SerializeField, Min(0f)] private float sprintCrouchSpeed = 5.5f;
    [Tooltip("m/s², like the other accelerations and decelerations.")]
    [SerializeField, Min(0f)] private float acceleration = 35f;
    [SerializeField, Min(0f)] private float deceleration = 50f;
    [SerializeField, Min(0f)] private float airAcceleration = 35f;

    [Header("Sliding")]
    [Tooltip("Additional speed in m/s, independent of Rigidbody mass.")]
    [SerializeField, Min(0f)] private float slideBoost = 5.5f;
    [SerializeField, Min(0f)] private float slideMaxSpeed = 15f;
    [SerializeField, Min(0f)] private float slideMinStartSpeed = 5.5f;
    [SerializeField, Min(0.01f)] private float slideDuration = 0.85f;
    [SerializeField, Min(0f)] private float slideDeceleration = 5.5f;
    [Tooltip("Degrees per second.")]
    [SerializeField, Min(0f)] private float slideSteering = 160f;
    [SerializeField, Min(0f)] private float slideCooldown = 0.25f;
    [Tooltip("Seconds the crouch key still counts when pressed too early.")]
    [SerializeField, Min(0f)] private float slideBufferTime = 0.15f;
    [Tooltip("For the extra speed that is left after a slide.")]
    [SerializeField, Min(0f)] private float momentumDeceleration = 4f;
    [SerializeField] private bool slideSlopeAcceleration = true;

    [Header("Crouching")]
    [SerializeField, Min(0.1f)] private float crouchHeight = 1.1f;
    [Tooltip("What keeps you from standing up, and from landing somewhere from the top-down view.")]
    [SerializeField] private LayerMask headClearanceMask = ~0;

    [Header("Jumping")]
    [SerializeField, Min(0.01f)] private float gravity = 24f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [Tooltip("Seconds you can still jump after walking off an edge.")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
    [Tooltip("Seconds the jump key still counts when pressed before landing.")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField, Min(0f)] private float groundCheckDistance = 0.08f;
    [Tooltip("m/s², pulls you onto the ground so you don't fly off a slope.")]
    [SerializeField, Min(0f)] private float groundAdhesion = 30f;
    [SerializeField, Range(0f, 89f)] private float maxSlopeAngle = 50f;

    public bool IsGrounded => ground != null && ground.IsGrounded;
    public bool IsSprinting { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsCrouching { get; private set; }

    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;
    public float SlideMaxSpeed => slideMaxSpeed;
    public float HeightDifference => height.Difference;   // how much lower than when standing, in metres

    public Vector3 Velocity => body.linearVelocity;
    public float Speed => new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;   // over the ground

    private Rigidbody body;
    private FirstPersonCameraMovement cameraMovement;
    private PlayerGround ground;
    private PlayerHeight height;

    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction crouchAction;
    private InputAction sprintAction;

    private readonly List<ContactPoint> contacts = new();
    private readonly List<Vector3> wallNormals = new();   // touched in the last physics step

    // Read every frame, used in the next physics step
    private Vector2 moveInput;
    private bool sprintInput;
    private bool crouchInput;
    private bool jumpRequested;
    private bool slideRequested;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private float retainedSpeed;   // above walking speed, left over from a slide

    private bool WantsSprint => sprintInput && moveInput.y > 0.1f;   // only forwards

    // How much the normal of the steepest slope you can stand on points up
    private float MinGroundNormalY => Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        cameraMovement = GetComponent<FirstPersonCameraMovement>();
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        ground = new PlayerGround(body, capsule);
        height = new PlayerHeight(body, capsule);

        body.useGravity = false;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        // Speculative instead of ContinuousDynamic: sweep-based CCD stops the whole
        // step's motion, including falling, when the body keeps moving into a wall.
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.constraints |= RigidbodyConstraints.FreezeRotation;
    }

    private void Start()
    {
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        jumpAction = playerInput.actions.FindAction("Player/Jump", true);
        crouchAction = playerInput.actions.FindAction("Player/Crouch", true);
        sprintAction = playerInput.actions.FindAction("Player/Sprint", false);
    }

    private void Update()
    {
        if (moveAction != null) ReadInput();
    }

    // The order of these steps matters for how it feels
    private void FixedUpdate()
    {
        if (moveAction == null) return;
        float deltaTime = Time.fixedDeltaTime;

        ForgetBlockedInput();
        ground.Check(groundMask, groundCheckDistance, MinGroundNormalY);
        UpdateJump(deltaTime);
        bool hasStartedSlide = UpdateSlide(deltaTime);
        UpdateCrouch();

        if (!hasStartedSlide)
        {
            if (IsSliding) MoveSliding(deltaTime);
            else MoveWalking(deltaTime);
        }

        ApplyGravity();

        // Contacts come in after this physics step; they're used next FixedUpdate.
        wallNormals.Clear();
    }

    private void OnCollisionEnter(Collision collision) => CollectWalls(collision);
    private void OnCollisionStay(Collision collision) => CollectWalls(collision);

    private void OnDisable()
    {
        moveInput = Vector2.zero;
        sprintInput = false;
        crouchInput = false;
        jumpRequested = false;

        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        retainedSpeed = 0f;
        IsSprinting = false;
        ForgetSlide();
    }

    // Puts the player on the closest free ground around a point, standing still.
    // Returns false and stays put if everything within the search radius is built over.
    // isForbidden says where it can't be, like in a room.
    public bool TryTeleport(Vector3 point, float searchRadius, Predicate<Vector3> isForbidden)
    {
        if (!height.TryFindFreeGround(point, searchRadius, headClearanceMask, groundMask, isForbidden, out Vector3 position))
            return false;

        height.StandUp();
        IsCrouching = false;

        transform.position = position;
        body.position = position;
        body.linearVelocity = Vector3.zero;
        return true;
    }

    private void ReadInput()
    {
        bool canMove = moveAction.enabled;
        bool canCrouch = canMove && crouchAction.enabled;

        moveInput = canMove ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) : Vector2.zero;
        sprintInput = canMove && sprintAction != null && sprintAction.enabled && sprintAction.IsPressed();
        crouchInput = canCrouch && crouchAction.IsPressed();

        // These stay true until the next physics step has seen them
        if (canCrouch && crouchAction.WasPressedThisFrame()) slideRequested = true;
        if (jumpAction.enabled && jumpAction.WasPressedThisFrame()) jumpRequested = true;
    }

    // The HUD turns the actions off while a menu is open
    private void ForgetBlockedInput()
    {
        if (!moveAction.enabled)
        {
            moveInput = Vector2.zero;
            sprintInput = false;
            retainedSpeed = 0f;
        }

        if (!jumpAction.enabled)
        {
            jumpRequested = false;
            jumpBufferTimer = 0f;
        }

        if (!crouchAction.enabled || !moveAction.enabled)
        {
            crouchInput = false;
            slideRequested = false;
            slideBufferTimer = 0f;
            EndSlide(false);
        }
    }

    // Where the player wants to go along a surface. The length is 1, or 0 without input.
    private Vector3 GetInputDirection(Vector3 surfaceNormal)
    {
        Vector3 direction = Quaternion.Euler(0f, cameraMovement.Yaw, 0f) * new Vector3(moveInput.x, 0f, moveInput.y);
        return Vector3.ProjectOnPlane(direction, surfaceNormal).normalized;
    }

    private Vector3 GetVelocityAlong(Vector3 surfaceNormal) =>
        Vector3.ProjectOnPlane(body.linearVelocity, surfaceNormal);

    private void UpdateJump(float deltaTime)
    {
        coyoteTimer = IsGrounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - deltaTime);

        if (jumpRequested)
        {
            jumpBufferTimer = Mathf.Max(jumpBufferTime, deltaTime);
            jumpRequested = false;
        }

        bool canJump = IsGrounded || coyoteTimer > 0f;
        if (jumpBufferTimer > 0f && canJump) Jump();
        else jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - deltaTime);
    }

    private void Jump()
    {
        EndSlide(true);

        Vector3 velocity = body.linearVelocity;
        velocity.y = Mathf.Sqrt(2f * gravity * jumpHeight);
        body.linearVelocity = velocity;
        ground.Leave();

        coyoteTimer = 0f;
        jumpBufferTimer = 0f;
        slideBufferTimer = 0f;
        slideRequested = false;
    }

    private void UpdateCrouch()
    {
        bool wantsCrouch = crouchInput || IsSliding;

        if (wantsCrouch && !IsCrouching)
        {
            height.Crouch(crouchHeight);
            IsCrouching = true;
        }
        else if (!wantsCrouch && IsCrouching && height.HasRoomToStandUp(headClearanceMask))
        {
            height.StandUp();
            IsCrouching = false;
        }
    }

    private void MoveWalking(float deltaTime)
    {
        IsSprinting = WantsSprint && !IsCrouching;

        Vector3 currentVelocity = GetVelocityAlong(ground.Normal);
        Vector3 inputDirection = GetInputDirection(ground.Normal);
        float targetSpeed = KeepMomentum(GetWalkingSpeed(), currentVelocity.magnitude, deltaTime);

        Vector3 targetVelocity = inputDirection * targetSpeed * moveInput.magnitude;
        if (!IsGrounded) targetVelocity = RemoveWallPush(targetVelocity);

        Vector3 desiredVelocity = Vector3.MoveTowards(
            currentVelocity,
            targetVelocity,
            GetAcceleration(currentVelocity, targetVelocity) * deltaTime);
        body.AddForce(desiredVelocity - currentVelocity, ForceMode.VelocityChange);
    }

    private float GetWalkingSpeed()
    {
        if (IsGrounded && IsCrouching) return WantsSprint ? sprintCrouchSpeed : crouchSpeed;
        return WantsSprint ? sprintSpeed : walkSpeed;
    }

    // The extra speed after a slide goes away slowly. Returns the speed to go for.
    private float KeepMomentum(float targetSpeed, float currentSpeed, float deltaTime)
    {
        bool isBraking = moveInput.sqrMagnitude < LeastInput || (IsGrounded && IsCrouching);
        if (isBraking || retainedSpeed <= targetSpeed)
        {
            retainedSpeed = 0f;
            return targetSpeed;
        }

        retainedSpeed = Mathf.Max(0f, Mathf.Min(retainedSpeed, currentSpeed) - momentumDeceleration * deltaTime);
        return Mathf.Max(targetSpeed, retainedSpeed);
    }

    private float GetAcceleration(Vector3 currentVelocity, Vector3 targetVelocity)
    {
        if (!IsGrounded) return airAcceleration;
        bool isSlowingDown = moveInput.sqrMagnitude < LeastInput ||
            targetVelocity.sqrMagnitude < currentVelocity.sqrMagnitude;
        return isSlowingDown ? deceleration : acceleration;
    }

    // Remembers surfaces too steep to stand on that aren't ceilings.
    private void CollectWalls(Collision collision)
    {
        float minGroundNormalY = MinGroundNormalY;
        int count = collision.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            Vector3 normal = contacts[i].normal;
            if (normal.y < minGroundNormalY && normal.y > -minGroundNormalY) wallNormals.Add(normal);
        }
    }

    // Removes the part of an air velocity that goes into a wall, so you slide along it.
    private Vector3 RemoveWallPush(Vector3 velocity)
    {
        foreach (Vector3 normal in wallNormals)
        {
            Vector3 flat = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            float into = Vector3.Dot(velocity, flat);
            if (into < 0f) velocity -= flat * into;
        }
        return velocity;
    }

    private void ApplyGravity()
    {
        Vector3 pull = IsGrounded ? -ground.Normal * groundAdhesion : Vector3.down * gravity;

        if (IsSliding && IsGrounded && slideSlopeAcceleration)
            pull += Vector3.ProjectOnPlane(Vector3.down * gravity, ground.Normal);

        body.AddForce(pull, ForceMode.Acceleration);
    }
}
