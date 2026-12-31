using UnityEngine;

[CreateAssetMenu(fileName = "Alarm", menuName = "Definitions/Tasks/Alarm")]
public class AlarmTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Metres. It guards every machine that stands at least partly within this circle.")]
    [field: SerializeField, Min(1f)] public float Reach { get; private set; } = 30f;
    [field: Tooltip("Seconds it can sound without power.")]
    [field: SerializeField, Min(0f)] public float ReserveTime { get; private set; } = 120f;
    [field: Tooltip("Seconds with power until that reserve is full again.")]
    [field: SerializeField, Min(0.1f)] public float ChargeTime { get; private set; } = 60f;
    [field: Tooltip("Seconds between two looks at all machines.")]
    [field: SerializeField, Min(0f)] public float SearchTime { get; private set; } = 0.5f;

    public override float ShownReach => Reach;

    public override BuildTask Create(Build build) => new AlarmTask(build, this);
}
