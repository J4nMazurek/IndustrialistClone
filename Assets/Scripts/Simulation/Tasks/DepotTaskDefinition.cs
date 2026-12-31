using UnityEngine;

// One asset per depot. The Capacity of its input is how much can wait on the platform while the vehicle is away.
[CreateAssetMenu(fileName = "Depot", menuName = "Definitions/Tasks/Depot")]
public class DepotTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("What drives, for the texts. Like van or train.")]
    [field: SerializeField] public string Vehicle { get; private set; } = "truck";
    [field: Tooltip("How much it takes along.")]
    [field: SerializeField, Min(1)] public int Carries { get; private set; } = 100;

    [field: Header("Seconds")]
    [field: Tooltip("It leaves when it is full, or this long after the first thing was loaded.")]
    [field: SerializeField, Min(0f)] public float LongestWait { get; private set; } = 60f;
    [field: Tooltip("Filling it takes at least this long.")]
    [field: SerializeField, Min(0.1f)] public float LoadTime { get; private set; } = 5f;
    [field: Tooltip("Driving away. The Leave clip stretches along, so change it only a little.")]
    [field: SerializeField, Min(0.1f)] public float LeaveTime { get; private set; } = 7f;
    [field: SerializeField, Min(0f)] public float AwayTime { get; private set; } = 10f;
    [field: Tooltip("Coming back. The Return clip stretches along.")]
    [field: SerializeField, Min(0.1f)] public float ReturnTime { get; private set; } = 8f;

    public override BuildTask Create(Build build) => new DepotTask(build, this);
}
