using UnityEngine;

[CreateAssetMenu(fileName = "Gate", menuName = "Definitions/Tasks/Gate")]
public class GateTaskDefinition : BuildTaskDefinition
{
    [Tooltip("The key of the kind of gate in GateTypes.cs.")]
    [SerializeField] private string gate = "And";
    [Tooltip("How many inputs, for the kinds where that can be chosen.")]
    [SerializeField, Range(2, 8)] private int pins = 4;

    public GateType Type => GateTypes.TryFind(gate, out GateType type) ? type
        : throw new System.InvalidOperationException($"{name}: there is no gate \"{gate}\" in GateTypes.cs");

    public override BuildTask Create(Build build) => new GateTask(build, Type, pins);
}
