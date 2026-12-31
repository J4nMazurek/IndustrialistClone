using UnityEngine;

[CreateAssetMenu(fileName = "Crane", menuName = "Definitions/Tasks/Crane")]
public class CraneTaskDefinition : BuildTaskDefinition
{
    [field: SerializeField] public CraneSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new CraneTask(build, Settings);
}
