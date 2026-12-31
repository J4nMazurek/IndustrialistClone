using UnityEngine;

[CreateAssetMenu(fileName = "OpenPit", menuName = "Definitions/Tasks/Open Pit")]
public class PitTaskDefinition : BuildTaskDefinition
{
    [field: SerializeField] public PitSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new PitTask(build, Settings);
}
