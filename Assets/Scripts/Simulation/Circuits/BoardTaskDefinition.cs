using UnityEngine;

[CreateAssetMenu(fileName = "CircuitBoard", menuName = "Definitions/Tasks/Circuit Board")]
public class BoardTaskDefinition : BuildTaskDefinition
{
    [field: Tooltip("Cells from side to side. A small gate fits in one.")]
    [field: SerializeField, Range(1, 256)] public int Size { get; private set; } = 4;

    [field: Tooltip("How many gates a signal can go through in one step of the world.")]
    [field: SerializeField, Range(1, 4096)] public int Rounds { get; private set; } = 64;

    [field: Tooltip("Gates that fit on it, with everything in its chips.")]
    [field: SerializeField, Range(1, 20000)] public int MostGates { get; private set; } = 16;

    [field: Tooltip("The board one size bigger, that this one can be made into. Empty for the biggest.")]
    [field: SerializeField] public BuildDefinition Bigger { get; private set; }

    public override BuildTask Create(Build build) => new BoardTask(build, this);
}
