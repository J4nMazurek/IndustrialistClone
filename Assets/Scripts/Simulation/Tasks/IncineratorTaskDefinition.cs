using UnityEngine;

[CreateAssetMenu(fileName = "Incinerator", menuName = "Definitions/Tasks/Incinerator")]
public class IncineratorTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("The most items that go into the fire together.")]
    [field: SerializeField, Min(1)] public int ItemsPerFire { get; private set; } = 40;
    [field: Tooltip("Seconds until they are gone.")]
    [field: SerializeField, Min(0.1f)] public float BurnTime { get; private set; } = 8f;

    public override BuildTask Create(Build build) => new IncineratorTask(build, this);
}
