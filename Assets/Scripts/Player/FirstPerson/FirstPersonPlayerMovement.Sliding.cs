using UnityEngine;

// Sliding: press crouch while sprinting. It gives a boost, slows down, and can be steered a little.
// The settings are with the others in FirstPersonPlayerMovement.cs.
public partial class FirstPersonPlayerMovement
{
    private const float LeastSteering = 0.01f;    // squared input, less doesn't steer
    private const float ReversingDot = -0.5f;     // pulling back at least this much ends a slide, -1 = straight back
    private const float TooSlowPart = 0.65f;      // of the walking speed, slower than this ends a slide

    private float slideTimer;           // seconds left of this slide
    private float slideCooldownTimer;
    private float slideBufferTimer;

    // Returns true if a slide starts in this step. It then has its speed already.
    private bool UpdateSlide(float deltaTime)
    {
        slideCooldownTimer = Mathf.Max(0f, slideCooldownTimer - deltaTime);

        if (slideRequested)
        {
            slideBufferTimer = Mathf.Max(slideBufferTime, deltaTime);
            slideRequested = false;
        }

        if (!IsSliding) return TryStartSlide(deltaTime);
        CheckSlideEnd(deltaTime);
        return false;
    }

    private void CheckSlideEnd(float deltaTime)
    {
        slideTimer = Mathf.Max(0f, slideTimer - deltaTime);
        slideBufferTimer = 0f;

        if (!IsGrounded)
        {
            EndSlide(true);
            return;
        }

        Vector3 velocity = GetVelocityAlong(ground.Normal);
        bool isReversing = moveInput.sqrMagnitude > LeastSteering &&
            Vector3.Dot(velocity.normalized, GetInputDirection(ground.Normal)) < ReversingDot;

        if (isReversing || velocity.magnitude < walkSpeed * TooSlowPart) EndSlide(false);
        else if (slideTimer <= 0f) EndSlide(true);
    }

    private bool TryStartSlide(float deltaTime)
    {
        if (slideBufferTimer <= 0f) return false;

        Vector3 velocity = GetVelocityAlong(ground.Normal);
        bool canSlide =
            IsGrounded &&
            WantsSprint &&
            moveInput.sqrMagnitude > LeastSteering &&
            slideCooldownTimer <= 0f &&
            velocity.magnitude >= slideMinStartSpeed;

        if (canSlide)
        {
            StartSlide(velocity);
            return true;
        }

        slideBufferTimer = Mathf.Max(0f, slideBufferTimer - deltaTime);
        return false;
    }

    private void StartSlide(Vector3 velocity)
    {
        IsSliding = true;
        IsSprinting = false;
        slideTimer = slideDuration;
        slideBufferTimer = 0f;
        retainedSpeed = 0f;

        // Never slower than it already goes, even above the highest speed
        float speed = velocity.magnitude;
        float boostedSpeed = Mathf.Max(speed, Mathf.Min(speed + slideBoost, slideMaxSpeed));
        body.AddForce(velocity.normalized * (boostedSpeed - speed), ForceMode.VelocityChange);
    }

    private void MoveSliding(float deltaTime)
    {
        Vector3 velocity = GetVelocityAlong(ground.Normal);
        Vector3 direction = velocity.normalized;

        if (moveInput.sqrMagnitude > LeastSteering)
        {
            direction = Vector3.RotateTowards(
                direction,
                GetInputDirection(ground.Normal),
                slideSteering * Mathf.Deg2Rad * deltaTime,
                0f).normalized;
        }

        float speed = Mathf.Max(0f, velocity.magnitude - slideDeceleration * deltaTime);
        speed = Mathf.Min(speed, slideMaxSpeed);
        body.AddForce(direction * speed - velocity, ForceMode.VelocityChange);
    }

    // With momentum the player keeps the extra speed for a while. Does nothing without a slide.
    private void EndSlide(bool keepsMomentum)
    {
        if (!IsSliding) return;
        retainedSpeed = keepsMomentum ? Mathf.Max(retainedSpeed, Speed) : 0f;
        IsSliding = false;
        slideTimer = 0f;
        slideBufferTimer = 0f;
        slideCooldownTimer = slideCooldown;
    }

    // Without what the end of a slide leaves behind
    private void ForgetSlide()
    {
        IsSliding = false;
        slideRequested = false;
        slideTimer = 0f;
        slideBufferTimer = 0f;
        slideCooldownTimer = 0f;
    }
}
