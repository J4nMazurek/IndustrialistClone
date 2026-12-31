using UnityEngine;

[CreateAssetMenu(fileName = "Launch", menuName = "Definitions/Tasks/Launch")]
public class LaunchTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Money for every launch.")]
    [field: SerializeField, Min(0)] public int Pays { get; private set; } = 30000;

    public override BuildTask Create(Build build) => new LaunchTask(build, this);
}
