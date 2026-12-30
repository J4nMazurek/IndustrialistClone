using UnityEngine;

// Adds the markers for the nodes of one building to an XRayMesh: its inputs, outputs and power nodes.
// Used for what is built and for what is about to be placed.
public class XRayMarkers
{
    private static readonly Voltage[] Voltages = { Voltage.Low, Voltage.Medium, Voltage.High };

    private readonly XRayMesh mesh;
    private readonly XRayLook look;

    public XRayMarkers(XRayMesh mesh, XRayLook look)
    {
        this.mesh = mesh;
        this.look = look;
    }

    public Vector3 GetPipeCenter(Vector2Int cell) =>
        GridMath.GetCenter(cell) + Vector3.up * look.PipeHeight;

    public static Vector3 ToWorld(Vector2 direction) => new(direction.x, 0f, direction.y);

    // isGuide = the building isn't placed yet
    public void AddPorts(World world, BuildDefinition definition, int rotation, Vector2Int position, bool isGuide)
    {
        foreach (NodeDefinition node in definition.Nodes)
        {
            Vector2Int nodeCell = GridMath.ToWorldCell(node.GetCell(definition.Size), definition.Size, rotation, position);
            Vector2Int pipeCell = GridMath.ToWorldCell(node.PipeCell, definition.Size, rotation, position);
            bool isJoined = world.TryGetPipe(pipeCell, out Pipe pipe) && pipe.Kind == node.Kind;

            bool isInput = node.Direction == NodeDirection.Input;
            Color32 color = isInput ? look.InputColor : look.OutputColor;

            if (isGuide)   // the cell a pipe has to go
                mesh.Add(new XRayShape
                {
                    Kind = XRayKind.Tile, Position = GetPipeCenter(pipeCell), Forward = Vector2.up, Size = 1f,
                    Color = isJoined || world.IsFree(pipeCell) ? color : look.RefusedColor,
                    Layer = XRayLayer.Guides, Number = isJoined ? 1f : 0f
                });

            // On the edge of the building. The point shows which way things go.
            Vector2 outward = pipeCell - nodeCell;
            mesh.Add(new XRayShape
            {
                Kind = node.Kind == ResourceKind.Item ? XRayKind.ItemPort : XRayKind.FluidPort,
                Position = GetPipeCenter(pipeCell) - ToWorld(outward * 0.5f),
                Forward = isInput ? -outward : outward,
                Size = isGuide ? look.GuidePortSize : look.PortSize,
                Color = color,
                Layer = isGuide ? XRayLayer.Guides : XRayLayer.Pipes,
                Number = isGuide ? look.GuidePortGlow : isJoined ? look.JoinedPortGlow : look.LoosePortGlow
            });
        }
    }

    // One marker for every voltage, in the middle of its wire points.
    // marker is what it looks like, only the position is filled in here.
    public void AddPowerNodes(BuildDefinition definition, int rotation, Vector2Int position, XRayShape marker)
    {
        if (definition.Power.Points.Length == 0) return;
        Vector3 middle = GridMath.GetCenter(position, definition.GetSize(rotation));
        Quaternion turn = GridMath.GetTurn(rotation);

        foreach (Voltage voltage in Voltages)
        {
            if (!TryGetCenter(definition.Power.Points, voltage, out Vector3 center)) continue;
            marker.Position = middle + turn * center;
            mesh.Add(marker);
        }
    }

    private static bool TryGetCenter(WirePoint[] points, Voltage voltage, out Vector3 center)
    {
        center = Vector3.zero;
        int count = 0;
        foreach (WirePoint point in points)
        {
            if (point.Voltage != voltage) continue;
            center += point.Position;
            count++;
        }
        if (count > 0) center /= count;
        return count > 0;
    }
}
