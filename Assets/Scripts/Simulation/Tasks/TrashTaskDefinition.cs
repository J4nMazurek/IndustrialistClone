using UnityEngine;

// The Sandbox Trash Can. It has no settings.
[CreateAssetMenu(fileName = "Trash", menuName = "Definitions/Tasks/Trash")]
public class TrashTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new TrashTask(build);
}
