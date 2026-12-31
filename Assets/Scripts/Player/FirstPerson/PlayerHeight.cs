using System;
using UnityEngine;

// How tall the player's capsule is, and whether there is room for it: above the head to stand up,
// and on the ground to land there from the top-down view.
public class PlayerHeight
{
    private const float HeadSlack = 0.015f;    // metres, so walls beside the head don't count
    private const float LandingRoom = 0.1f;    // metres of free space around the player
    private const float LandingGap = 0.01f;    // metres above the ground, so the player doesn't start inside it
    private const float RingStep = 1f;         // metres between the circles that are searched

    private readonly Rigidbody body;
    private readonly CapsuleCollider capsule;
    private readonly float standingHeight;
    private readonly Vector3 standingCenter;
    private readonly Collider[] hits = new Collider[16];

    // How much lower the player is than when standing
    public float Difference => standingHeight - capsule.height;

    // The capsule has to be at its full height when this is made
    public PlayerHeight(Rigidbody body, CapsuleCollider capsule)
    {
        this.body = body;
        this.capsule = capsule;
        standingHeight = capsule.height;
        standingCenter = capsule.center;
    }

    public void StandUp() => SetHeight(standingHeight);

    public void Crouch(float height) => SetHeight(Mathf.Clamp(height, capsule.radius * 2f, standingHeight));

    // The feet stay where they are
    private void SetHeight(float height)
    {
        capsule.height = height;
        capsule.center = standingCenter + Vector3.down * ((standingHeight - height) * 0.5f);
    }

    public bool HasRoomToStandUp(LayerMask obstacles)
    {
        float radius = capsule.radius;
        float queryRadius = Mathf.Max(0.01f, radius - HeadSlack);

        Vector3 currentTop = body.position + body.rotation *
            (capsule.center + Vector3.up * (capsule.height * 0.5f - radius));
        Vector3 standingTop = body.position + body.rotation *
            (standingCenter + Vector3.up * (standingHeight * 0.5f - radius));

        return IsFree(currentTop, standingTop, queryRadius, obstacles);
    }

    // Looks in wider and wider circles for the closest spot with room to stand.
    // position is where the player's object has to be for that.
    public bool TryFindFreeGround(Vector3 point, float searchRadius, LayerMask obstacles, LayerMask ground,
        Predicate<Vector3> isForbidden, out Vector3 position)
    {
        for (float ring = 0f; ring <= searchRadius; ring += RingStep)
        {
            int spots = Mathf.Max(1, Mathf.CeilToInt(ring * 2f * Mathf.PI));
            for (int i = 0; i < spots; i++)
            {
                float angle = i * 2f * Mathf.PI / spots;
                Vector3 spot = point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring;
                if (isForbidden(spot) || !HasRoomAt(spot, obstacles) || !TryFindGround(spot, ground, out Vector3 feet)) continue;

                position = feet - standingCenter + Vector3.up * (standingHeight * 0.5f + LandingGap);
                return true;
            }
        }

        position = point;
        return false;
    }

    private bool HasRoomAt(Vector3 spot, LayerMask obstacles)
    {
        // A bit wider than the player, and starting just above the ground so that doesn't count.
        float radius = capsule.radius + LandingRoom;
        Vector3 bottom = spot + Vector3.up * (radius + LandingRoom);
        Vector3 top = spot + Vector3.up * Mathf.Max(radius + LandingRoom, standingHeight - capsule.radius);
        return IsFree(bottom, top, radius, obstacles);
    }

    private static bool TryFindGround(Vector3 spot, LayerMask ground, out Vector3 feet)
    {
        bool isFound = Physics.Raycast(spot + Vector3.up * 0.5f, Vector3.down,
            out RaycastHit hit, 1f, ground, QueryTriggerInteraction.Ignore);
        feet = hit.point;
        return isFound;
    }

    // Whether nothing but the player is in a capsule between these two points
    private bool IsFree(Vector3 from, Vector3 to, float radius, LayerMask obstacles)
    {
        int count = Physics.OverlapCapsuleNonAlloc(
            from,
            to,
            radius,
            hits,
            obstacles,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
            if (hits[i] != null && hits[i].attachedRigidbody != body) return false;

        return count < hits.Length;   // with a full list there may be more that didn't fit
    }
}
