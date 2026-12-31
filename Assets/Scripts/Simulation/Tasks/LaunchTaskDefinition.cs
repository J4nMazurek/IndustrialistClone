using UnityEngine;

[CreateAssetMenu(fileName = "Launch", menuName = "Definitions/Tasks/Launch")]
public class LaunchTaskDefinition : BuildTaskDefinition
{
    [field: SerializeField] public LaunchSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new LaunchTask(build, Settings);
}
