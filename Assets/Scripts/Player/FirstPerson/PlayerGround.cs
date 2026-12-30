using UnityEngine;

// Looks for the ground right under the player's feet.
public class PlayerGround
{
    private const float ProbeLift = 0.06f;       // metres, because a cast misses what it already touches
    private const float ProbeWidth = 0.9f;       // of the player's radius, so it doesn't catch on walls
    private const float MostRisingSpeed = 0.5f;  // m/s away from the ground, any faster and the player has left it

    public bool IsGrounded { get; private set; }
    public Vector3 Normal { get; private set; } = Vector3.up;   // straight up while in the air

    private readonly Rigidbody body;
    private readonly CapsuleCollider capsule;
    private readonly RaycastHit[] hits = new RaycastHit[12];

    public PlayerGround(Rigidbody body, CapsuleCollider capsule)
    {
        this.body = body;
        this.capsule = capsule;
    }

    public void Leave()
    {
        IsGrounded = false;
        Normal = Vector3.up;
    }

    // Takes the closest surface that is flat enough. minNormalY is how much the steepest one points up.
    public void Check(LayerMask mask, float checkDistance, float minNormalY)
    {
        Leave();

        float radius = capsule.radius * ProbeWidth;
        Vector3 capsuleCenter = body.position + body.rotation * capsule.center;
        Vector3 origin = capsuleCenter
            - Vector3.up * (capsule.height * 0.5f - capsule.radius)
            + Vector3.up * ProbeLift;
        float distance = checkDistance + ProbeLift + capsule.radius - radius;
        int count = Physics.SphereCastNonAlloc(
            origin, radius, Vector3.down, hits, distance, mask, QueryTriggerInteraction.Ignore);

        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null || hit.collider.attachedRigidbody == body) continue;
            if (Vector3.Dot(hit.normal, Vector3.up) < minNormalY) continue;
            if (Vector3.Dot(body.linearVelocity, hit.normal) > MostRisingSpeed) continue;
            if (hit.distance >= closestDistance) continue;

            closestDistance = hit.distance;
            Normal = hit.normal;
            IsGrounded = true;
        }
    }
}
