using UnityEngine;

// One placed pipe cell. Shares its instance IDs with the buildings. InnerPipes have the ID of their building.
public class Pipe
{
    public int InstanceID { get; }
    public PipeDefinition Definition { get; internal set; }   // changes when it is upgraded
    public ResourceKind Kind => Definition.Kind;
    public Vector2Int Position { get; }

    // Sides joined to a neighbouring pipe. Machine ports aren't stored, see PipeSurroundings.GetPortSides.
    public PipeSides Connections { get; internal set; }

    // 0 for a normal pipe. In a junction 1 is the lower line and 2 the upper one, and in a fixture every end has its
    // own. Those are joined to whatever is in front of them.
    public int Level { get; }
    public bool IsInBuild => Level > 0;

    // Holds what is inside, shared with every pipe this one is joined to. Null until the next world tick.
    public PipeNetwork Network { get; internal set; }

    public Pipe(int instanceID, PipeDefinition definition, Vector2Int position, int level = 0)
    {
        InstanceID = instanceID;
        Definition = definition;
        Position = position;
        Level = level;
    }

    public bool CanUpgradeTo(PipeDefinition definition) =>
        definition != null && definition.Kind == Kind && definition.Tier > Definition.Tier;
}

// How one pipe cell is going to be. PipePlanner makes one for every cell a new line touches.
public readonly struct PlannedPipe
{
    public readonly PipeDefinition Definition;
    public readonly PipeSides Connections;

    public PlannedPipe(PipeDefinition definition, PipeSides connections)
    {
        Definition = definition;
        Connections = connections;
    }

    public PlannedPipe With(PipeSides side) => new(Definition, Connections | side);
}
