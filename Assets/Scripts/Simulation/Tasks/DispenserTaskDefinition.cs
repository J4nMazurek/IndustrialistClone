using UnityEngine;

// The Sandbox Dispenser. It has no settings: how much one port holds is on the BuildDefinition, how hot a fluid is on the resource.
[CreateAssetMenu(fileName = "Dispenser", menuName = "Definitions/Tasks/Dispenser")]
public class DispenserTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new DispenserTask(build);
}
