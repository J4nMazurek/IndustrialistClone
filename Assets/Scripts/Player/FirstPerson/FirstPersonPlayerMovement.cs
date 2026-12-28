using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
[RequireComponent(typeof(FirstPersonCameraMovement))]
[DefaultExecutionOrder(-100)]
public class FirstPersonPlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 5.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 8.5f;
    [SerializeField, Min(0f)] private float crouchSpeed = 3.5f;
    [SerializeField, Min(0f)] private float sprintCrouchSpeed = 5.5f;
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
    [SerializeField, Min(0f)] private float slideSteering = 160f;
    [SerializeField, Min(0f)] private float slideCooldown = 0.25f;
    [SerializeField, Min(0f)] private float slideBufferTime = 0.15f;
    [SerializeField, Min(0f)] private float momentumDeceleration = 4f;
    [SerializeField] private bool slideSlopeAcceleration = true;

    [Header("Crouching")]
    [SerializeField, Min(0.1f)] private float crouchHeight = 1.1f;
    [SerializeField] private LayerMask headClearanceMask = ~0;

    [Header("Jumping")]
    [SerializeField, Min(0.01f)] private float gravity = 24f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField, Min(0f)] private float groundCheckDistance = 0.08f;
    [SerializeField, Min(0f)] private float groundAdhesion = 30f;
    [SerializeField, Range(0f, 89f)] private float maxSlopeAngle = 50f;

    private Rigidbody rb;
    private CapsuleCollider capsule;
    [SerializeField]
    private PlayerInput playerInput;
    private FirstPersonCameraMovement cameraMovement;

    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction crouchAction;
    private InputAction sprintAction;

    private Vector2 moveInput;
    private bool sprintInput;
    private bool jumpRequested;
    private bool slideRequested;
    private bool crouchInput;

    private float coyoteTimer;
    private float jumpBufferTimer;
    private float slideTimer;
    private float slideCooldownTimer;
    private float slideBufferTimer;

    private float retainedSpeed;

    private float standingHeight;
    private Vector3 standingCenter;
    private Vector3 groundNormal = Vector3.up;

    private readonly RaycastHit[] groundHits = new RaycastHit[12];
    private readonly Collider[] clearanceHits = new Collider[16];
    private readonly System.Collections.Generic.List<ContactPoint> contacts = new();
    private readonly System.Collections.Generic.List<Vector3> wallNormals = new();

    public bool IsGrounded { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsCrouching { get; private set; }

    public float WalkSpeed => walkSpeed;
    public float SprintSpeed => sprintSpeed;
    public float SlideMaxSpeed => slideMaxSpeed;
    public float HeightDifference => standingHeight - capsule.height;

    public Vector3 Velocity => rb.linearVelocity;

    public float Speed => new Vector2(
        rb.linearVelocity.x,
        rb.linearVelocity.z
    ).magnitude;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        cameraMovement = GetComponent<FirstPersonCameraMovement>();

        rb.useGravity = false;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Speculative instead of ContinuousDynamic: sweep-based CCD stops the whole
        // step's motion, including falling, when the body keeps moving into a wall.
        rb.collisionDetectionMode =
            CollisionDetectionMode.ContinuousSpeculative;
        rb.constraints |= RigidbodyConstraints.FreezeRotation;

        standingHeight = capsule.height;
        standingCenter = capsule.center;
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
        if (moveAction == null)
            return;

        ReadInput();
    }

    private void FixedUpdate()
    {
        if (moveAction == null)
            return;

        float dt = Time.fixedDeltaTime;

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

            if (IsSliding)
                EndSlide(false);
        }

        CheckGround();

        HandleJump(dt);

        bool startedSlide = UpdateSlide(dt);

        UpdateCrouch();

        if (!startedSlide)
        {
            if (IsSliding)
                HandleSlideMovement(dt);
            else
                HandleMovement(dt);
        }

        HandleGravity();

        // Contacts come in after this physics step; they're used next FixedUpdate.
        wallNormals.Clear();
    }

    private void OnCollisionEnter(Collision collision) => CollectWalls(collision);
    private void OnCollisionStay(Collision collision) => CollectWalls(collision);

    // Remembers surfaces too steep to stand on that aren't ceilings.
    private void CollectWalls(Collision collision)
    {
        float minGroundDot = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
        int count = collision.GetContacts(contacts);

        for (int i = 0; i < count; i++)
        {
            Vector3 normal = contacts[i].normal;
            if (normal.y < minGroundDot && normal.y > -minGroundDot)
                wallNormals.Add(normal);
        }
    }

    // Removes the part of an air velocity that goes into a wall, so you slide along it.
    private Vector3 RemoveWallPush(Vector3 velocity)
    {
        foreach (Vector3 normal in wallNormals)
        {
            Vector3 flat = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            float into = Vector3.Dot(velocity, flat);

            if (into < 0f)
                velocity -= flat * into;
        }

        return velocity;
    }

    private void ReadInput()
    {
        moveInput = moveAction.enabled
            ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f)
            : Vector2.zero;

        sprintInput =
            moveAction.enabled &&
            sprintAction != null &&
            sprintAction.enabled &&
            sprintAction.IsPressed();

        crouchInput =
            moveAction.enabled &&
            crouchAction.enabled &&
            crouchAction.IsPressed();

        if (moveAction.enabled &&
            crouchAction.enabled &&
            crouchAction.WasPressedThisFrame())
        {
            slideRequested = true;
        }

        if (jumpAction.enabled && jumpAction.WasPressedThisFrame())
            jumpRequested = true;
    }

    private Vector3 GetInputDirection()
    {
        return Quaternion.Euler(0f, cameraMovement.Yaw, 0f) *
            new Vector3(moveInput.x, 0f, moveInput.y);
    }

    private bool WantsSprint =>
        sprintInput && moveInput.y > 0.1f;

    private void HandleMovement(float dt)
    {
        IsSprinting = WantsSprint && !IsCrouching;

        float targetSpeed = WantsSprint ? sprintSpeed : walkSpeed;

        if (IsGrounded && IsCrouching)
            targetSpeed = WantsSprint ? sprintCrouchSpeed : crouchSpeed;

        Vector3 movementPlane = IsGrounded
            ? groundNormal
            : Vector3.up;

        Vector3 currentVelocity = Vector3.ProjectOnPlane(
            rb.linearVelocity, movementPlane
        );

        Vector3 inputDirection = Vector3.ProjectOnPlane(
            GetInputDirection(), movementPlane
        ).normalized;

        if (moveInput.sqrMagnitude < 0.001f ||
            (IsGrounded && IsCrouching))
        {
            retainedSpeed = 0f;
        }
        else if (retainedSpeed > targetSpeed)
        {
            retainedSpeed = Mathf.Max(
                0f,
                Mathf.Min(retainedSpeed, currentVelocity.magnitude)
                - momentumDeceleration * dt
            );

            targetSpeed = Mathf.Max(targetSpeed, retainedSpeed);
        }
        else
        {
            retainedSpeed = 0f;
        }

        Vector3 targetVelocity =
            inputDirection * targetSpeed * moveInput.magnitude;

        if (!IsGrounded)
            targetVelocity = RemoveWallPush(targetVelocity);

        float response;

        if (!IsGrounded)
            response = airAcceleration;
        else if (moveInput.sqrMagnitude < 0.001f ||
                 targetVelocity.sqrMagnitude < currentVelocity.sqrMagnitude)
            response = deceleration;
        else
            response = acceleration;

        Vector3 desiredVelocity = Vector3.MoveTowards(
            currentVelocity,
            targetVelocity,
            response * dt
        );

        rb.AddForce(
            desiredVelocity - currentVelocity,
            ForceMode.VelocityChange
        );
    }

    private bool UpdateSlide(float dt)
    {
        slideCooldownTimer = Mathf.Max(0f, slideCooldownTimer - dt);

        if (slideRequested)
        {
            slideBufferTimer = Mathf.Max(slideBufferTime, dt);
            slideRequested = false;
        }

        if (IsSliding)
        {
            slideTimer = Mathf.Max(0f, slideTimer - dt);
            slideBufferTimer = 0f;

            if (!IsGrounded)
            {
                EndSlide(true);
                return false;
            }

            Vector3 tangentVelocity = Vector3.ProjectOnPlane(
                rb.linearVelocity, groundNormal
            );

            Vector3 wishDirection = Vector3.ProjectOnPlane(
                GetInputDirection(), groundNormal
            ).normalized;

            bool reversing =
                moveInput.sqrMagnitude > 0.01f &&
                Vector3.Dot(tangentVelocity.normalized, wishDirection) < -0.5f;

            if (reversing || tangentVelocity.magnitude < walkSpeed * 0.65f)
                EndSlide(false);
            else if (slideTimer <= 0f)
                EndSlide(true);

            return false;
        }

        if (slideBufferTimer <= 0f)
            return false;

        Vector3 currentVelocity = Vector3.ProjectOnPlane(
            rb.linearVelocity, groundNormal
        );

        bool canSlide =
            IsGrounded &&
            WantsSprint &&
            moveInput.sqrMagnitude > 0.01f &&
            slideCooldownTimer <= 0f &&
            currentVelocity.magnitude >= slideMinStartSpeed;

        if (canSlide)
        {
            StartSlide(currentVelocity);
            return true;
        }

        slideBufferTimer = Mathf.Max(0f, slideBufferTimer - dt);
        return false;
    }

    private void StartSlide(Vector3 currentVelocity)
    {
        float speed = currentVelocity.magnitude;

        float boostedSpeed = Mathf.Max(
            speed, Mathf.Min(speed + slideBoost, slideMaxSpeed)
        );

        IsSliding = true;
        IsSprinting = false;
        slideTimer = slideDuration;
        slideBufferTimer = 0f;
        retainedSpeed = 0f;

        rb.AddForce(
            currentVelocity.normalized * (boostedSpeed - speed),
            ForceMode.VelocityChange
        );
    }

    private void HandleSlideMovement(float dt)
    {
        Vector3 tangentVelocity = Vector3.ProjectOnPlane(
            rb.linearVelocity, groundNormal
        );

        float speed = tangentVelocity.magnitude;
        Vector3 direction = tangentVelocity.normalized;

        Vector3 wishDirection = Vector3.ProjectOnPlane(
            GetInputDirection(), groundNormal
        ).normalized;

        if (moveInput.sqrMagnitude > 0.01f)
        {
            direction = Vector3.RotateTowards(
                direction,
                wishDirection,
                slideSteering * Mathf.Deg2Rad * dt,
                0f
            ).normalized;
        }

        float nextSpeed = Mathf.Max(0f, speed - slideDeceleration * dt);
        nextSpeed = Mathf.Min(nextSpeed, slideMaxSpeed);

        rb.AddForce(
            direction * nextSpeed - tangentVelocity,
            ForceMode.VelocityChange
        );
    }

    private void EndSlide(bool preserveMomentum)
    {
        if (!IsSliding)
            return;

        if (preserveMomentum)
            retainedSpeed = Mathf.Max(retainedSpeed, Speed);
        else
            retainedSpeed = 0f;

        IsSliding = false;
        slideTimer = 0f;
        slideBufferTimer = 0f;
        slideCooldownTimer = slideCooldown;
    }

    private void HandleJump(float dt)
    {
        coyoteTimer = IsGrounded
            ? coyoteTime
            : Mathf.Max(0f, coyoteTimer - dt);

        if (jumpRequested)
        {
            jumpBufferTimer = Mathf.Max(jumpBufferTime, dt);
            jumpRequested = false;
        }

        bool canJump = IsGrounded || coyoteTimer > 0f;

        if (jumpBufferTimer > 0f && canJump)
        {
            if (IsSliding)
                EndSlide(true);

            Vector3 velocity = rb.linearVelocity;
            velocity.y = Mathf.Sqrt(2f * gravity * jumpHeight);
            rb.linearVelocity = velocity;

            IsGrounded = false;
            groundNormal = Vector3.up;

            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            slideBufferTimer = 0f;
            slideRequested = false;
        }
        else
        {
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
        }
    }

    private void UpdateCrouch()
    {
        bool wantsCrouch = crouchInput || IsSliding;

        if (wantsCrouch && !IsCrouching)
        {
            SetCapsuleHeight(
                Mathf.Clamp(crouchHeight, capsule.radius * 2f, standingHeight)
            );

            IsCrouching = true;
        }
        else if (!wantsCrouch && IsCrouching && CanStand())
        {
            SetCapsuleHeight(standingHeight);
            IsCrouching = false;
        }
    }

    private void SetCapsuleHeight(float height)
    {
        capsule.height = height;

        capsule.center = standingCenter +
            Vector3.down * ((standingHeight - height) * 0.5f);
    }

    private bool CanStand()
    {
        float radius = capsule.radius;
        float queryRadius = Mathf.Max(0.01f, radius - 0.015f);

        Vector3 currentTop = rb.position + rb.rotation *
            (capsule.center + Vector3.up * (capsule.height * 0.5f - radius));

        Vector3 standingTop = rb.position + rb.rotation *
            (standingCenter + Vector3.up * (standingHeight * 0.5f - radius));

        int count = Physics.OverlapCapsuleNonAlloc(
            currentTop,
            standingTop,
            queryRadius,
            clearanceHits,
            headClearanceMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < count; i++)
        {
            Collider hit = clearanceHits[i];

            if (hit != null && hit.attachedRigidbody != rb)
                return false;
        }

        return count < clearanceHits.Length;
    }

    // Puts the player on the closest free ground around a point, standing still.
    // Returns false and stays put if everything within the search radius is built over.
    public bool TryTeleport(Vector3 point, float searchRadius)
    {
        for (float ring = 0f; ring <= searchRadius; ring += 1f)
        {
            int spots = Mathf.Max(1, Mathf.CeilToInt(ring * 2f * Mathf.PI));

            for (int i = 0; i < spots; i++)
            {
                float angle = i * 2f * Mathf.PI / spots;
                Vector3 spot = point +
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring;

                if (!CanStandAt(spot, out Vector3 feet))
                    continue;

                SetCapsuleHeight(standingHeight);
                IsCrouching = false;

                Vector3 position = feet - standingCenter +
                    Vector3.up * (standingHeight * 0.5f + 0.01f);

                transform.position = position;
                rb.position = position;
                rb.linearVelocity = Vector3.zero;
                return true;
            }
        }

        return false;
    }

    private bool CanStandAt(Vector3 spot, out Vector3 feet)
    {
        feet = spot;

        // A bit wider than the player, and starting just above the ground so that doesn't count.
        float radius = capsule.radius + 0.1f;
        Vector3 bottom = spot + Vector3.up * (radius + 0.1f);
        Vector3 top = spot + Vector3.up *
            Mathf.Max(radius + 0.1f, standingHeight - capsule.radius);

        int count = Physics.OverlapCapsuleNonAlloc(
            bottom,
            top,
            radius,
            clearanceHits,
            headClearanceMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < count; i++)
        {
            if (clearanceHits[i].attachedRigidbody != rb)
                return false;
        }

        if (!Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down,
                out RaycastHit ground, 1f, groundMask, QueryTriggerInteraction.Ignore))
            return false;

        feet = ground.point;
        return count < clearanceHits.Length;
    }

    private void HandleGravity()
    {
        Vector3 gravityForce = IsGrounded
            ? -groundNormal * groundAdhesion
            : Vector3.down * gravity;

        if (IsSliding && IsGrounded && slideSlopeAcceleration)
        {
            gravityForce += Vector3.ProjectOnPlane(
                Vector3.down * gravity, groundNormal
            );
        }

        rb.AddForce(gravityForce, ForceMode.Acceleration);
    }

    private void CheckGround()
    {
        IsGrounded = false;
        groundNormal = Vector3.up;

        float radius = capsule.radius * 0.9f;
        float halfHeight = capsule.height * 0.5f;
        float probeLift = 0.06f;

        Vector3 capsuleCenter =
            rb.position + rb.rotation * capsule.center;

        Vector3 origin = capsuleCenter
            - Vector3.up * (halfHeight - capsule.radius)
            + Vector3.up * probeLift;

        float distance =
            groundCheckDistance + probeLift + capsule.radius - radius;

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            radius,
            Vector3.down,
            groundHits,
            distance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        float minGroundDot =
            Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

        float closestDistance = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = groundHits[i];

            if (hit.collider == null || hit.collider.attachedRigidbody == rb)
                continue;

            if (Vector3.Dot(hit.normal, Vector3.up) < minGroundDot)
                continue;

            if (Vector3.Dot(rb.linearVelocity, hit.normal) > 0.5f)
                continue;

            if (hit.distance >= closestDistance)
                continue;

            closestDistance = hit.distance;
            groundNormal = hit.normal;
            IsGrounded = true;
        }
    }

    private void OnDisable()
    {
        moveInput = Vector2.zero;
        sprintInput = false;
        crouchInput = false;
        jumpRequested = false;
        slideRequested = false;

        jumpBufferTimer = 0f;
        coyoteTimer = 0f;
        slideTimer = 0f;
        slideBufferTimer = 0f;
        slideCooldownTimer = 0f;
        retainedSpeed = 0f;

        IsSliding = false;
        IsSprinting = false;
    }
}