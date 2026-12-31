using UnityEngine;

// One point on a machine where something comes out: smoke from a chimney, or the light of a fire.
public class EffectSource
{
    public BuildAnimator Animator { get; }   // knows whether the machine works
    public BuildEffect Effect { get; }
    public Transform Point { get; }
    public Quaternion Facing { get; }        // of the machine
    public Vector3 Push { get; }             // see BuildEffect, in the world

    private readonly System.Func<float> getAmount;   // null = it follows the machine
    private readonly System.Func<Color> getColor;    // null = always that of the effect

    public float Waiting { get; set; }       // the part of a particle that still has to come out
    public float Distance { get; set; }      // metres to the middle of the view
    public Vector3 Moved { get; private set; }   // since the last frame, for a trail without gaps

    private Vector3 lastPosition;

    public EffectSource(BuildAnimator animator, BuildEffect effect, Transform point, Quaternion facing,
        System.Func<float> getAmount = null, System.Func<Color> getColor = null)
    {
        Animator = animator;
        Effect = effect;
        Point = point;
        Facing = facing;
        this.getAmount = getAmount;
        this.getColor = getColor;
        Push = facing * effect.Push;
        lastPosition = point.position;
        Waiting = Random.value;   // so machines of the same kind don't puff at the same moment
    }

    // Call it once a frame
    public void Follow()
    {
        Moved = Point.position - lastPosition;
        lastPosition = Point.position;
    }

    public bool HasOwnColor => getColor != null;
    public Color Color => getColor?.Invoke() ?? Effect.Color;

    // 1 = the normal amount
    public float Amount => getAmount?.Invoke() ?? 1f;

    // Some things only come out during a part of the job, like steam when a mould opens
    public bool IsEmitting
    {
        get
        {
            if (getAmount != null) return getAmount() > 0.01f;
            if (!Animator.IsWorking) return false;
            bool isAlwaysOut = Effect.From <= 0f && Effect.To >= 1f;
            if (isAlwaysOut) return true;
            return Animator.Speed > 0f && Animator.JobPart >= Effect.From && Animator.JobPart <= Effect.To;
        }
    }
}
