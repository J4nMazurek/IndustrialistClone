using UnityEngine;

// One placed pipe cell. Shares its instance IDs with the buildings.
public class Pipe
{
    public int InstanceID { get; }
    public PipeDefinition Definition { get; }
    public ResourceKind Kind => Definition.Kind;
    public Vector2Int Position { get; }

    // Sides joined to a neighbouring pipe. Machine ports aren't stored, see World.GetPortSides.
    public PipeSides Connections { get; internal set; }

    public Pipe(int instanceID, PipeDefinition definition, Vector2Int position)
    {
        InstanceID = instanceID;
        Definition = definition;
        Position = position;
    }
}
