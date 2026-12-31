using UnityEngine;

// Silos, tanks and the gas holder. How much one holds is the Capacity of its output, on the BuildDefinition.
[CreateAssetMenu(fileName = "Storage", menuName = "Definitions/Tasks/Storage")]
public class StorageTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Doesn't take liquids and molten metal.")]
    [field: SerializeField] public bool OnlyGas { get; private set; }

    public override BuildTask Create(Build build) => new StorageTask(build, this);
}
