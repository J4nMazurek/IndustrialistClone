using UnityEngine;

[CreateAssetMenu(fileName = "PowerMeter", menuName = "Definitions/Tasks/Power Meter")]
public class MeterTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Seconds that fit on the paper of its recorder.")]
    [field: SerializeField, Min(10f)] public float GraphTime { get; private set; } = 300f;

    public override BuildTask Create(Build build) => new MeterTask(build, this);
}
