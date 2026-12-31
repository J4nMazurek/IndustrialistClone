using UnityEngine;

[CreateAssetMenu(fileName = "HotCell", menuName = "Definitions/Tasks/Hot Cell")]
public class HotCellTaskDefinition : BuildTaskDefinition
{
    [field: SerializeField] public HotCellSettings Settings { get; private set; } = new();

    public override BuildTask Create(Build build) => new HotCellTask(build, Settings);
}
