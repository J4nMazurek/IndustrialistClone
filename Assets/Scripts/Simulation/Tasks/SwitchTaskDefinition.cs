using UnityEngine;

// Has no settings: how much power fits through is the Kilowatts of the building.
[CreateAssetMenu(fileName = "PowerSwitch", menuName = "Definitions/Tasks/Power Switch")]
public class SwitchTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new SwitchTask(build);
}
