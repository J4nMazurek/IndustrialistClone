using UnityEngine;

// The Capacity of its input is how much it holds, and that of its output how much stands ready at the exit.
[CreateAssetMenu(fileName = "Warehouse", menuName = "Definitions/Tasks/Warehouse")]
public class WarehouseTaskDefinition : BuildTaskDefinition
{
    public override BuildTask Create(Build build) => new WarehouseTask(build);
}
