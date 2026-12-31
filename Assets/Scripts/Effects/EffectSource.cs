using UnityEngine;

// One point on a machine where something comes out: smoke from a chimney, or the light of a fire.
public class EffectSource
{
    public BuildAnimator Animator { get; }   // knows whether the machine works
    public BuildEffect Effect { get; }
    public Transform Point { get; }
    public Quaternion Facing { get; }        // of the machine

    public float Waiting { get; set; }       // the part of a particle that still has to come out
    public float Distance { get; set; }      // metres to the middle of the view

    public EffectSource(BuildAnimator animator, BuildEffect effect, Transform point, Quaternion facing)
    {
        Animator = animator;
        Effect = effect;
        Point = point;
        Facing = facing;
        Waiting = Random.value;   // so machines of the same kind don't puff at the same moment
    }

    // Some things only come out during a part of the job, like steam when a mould opens
    public bool IsEmitting
    {
        get
        {
            if (!Animator.IsWorking) return false;
            bool isAlwaysOut = Effect.From <= 0f && Effect.To >= 1f;
            if (isAlwaysOut) return true;
            return Animator.Speed > 0f && Animator.JobPart >= Effect.From && Animator.JobPart <= Effect.To;
        }
    }
}
