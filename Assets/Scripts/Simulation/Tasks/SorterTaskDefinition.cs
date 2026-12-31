using UnityEngine;

// Its first output is for what the player picked, the others are for the rest.
[CreateAssetMenu(fileName = "Sorter", menuName = "Definitions/Tasks/Sorter")]
public class SorterTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Items per second with enough power.")]
    [field: SerializeField, Min(1f)] public float Speed { get; private set; } = 200f;

    public override BuildTask Create(Build build) => new SorterTask(build, this);
}
