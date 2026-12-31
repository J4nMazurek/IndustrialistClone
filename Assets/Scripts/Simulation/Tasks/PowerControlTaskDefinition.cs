using UnityEngine;

// The most that each output can get is the Kilowatts of the building.
[CreateAssetMenu(fileName = "PowerControl", menuName = "Definitions/Tasks/Power Control")]
public class PowerControlTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new PowerControlTask(build);
}
