using UnityEngine;

// The settings of the Nuclear Reactor, in Definitions/Tasks
[CreateAssetMenu(fileName = "NewReactor", menuName = "Definitions/Tasks/Reactor")]
public class ReactorDefinition : BuildTaskDefinition
{
    [field: SerializeField] public ReactorSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new ReactorTask(build, Settings);
}
