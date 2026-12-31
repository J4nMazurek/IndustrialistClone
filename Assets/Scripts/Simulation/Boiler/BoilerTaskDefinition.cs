using UnityEngine;

[CreateAssetMenu(fileName = "Boiler", menuName = "Definitions/Tasks/Boiler")]
public class BoilerTaskDefinition : BuildTaskDefinition
{
    [field: SerializeField] public BoilerSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new BoilerTask(build, Settings);
}
