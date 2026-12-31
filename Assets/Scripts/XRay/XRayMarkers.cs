using UnityEngine;

// Adds markers to an XRayMesh: the inputs, outputs and power nodes of a building, and the arrows on a wire.
// Used for what is built and for what is about to be placed.
public class XRayMarkers
{
    private const int ShapesPerLight = 4;   // color and light share one number, the shader takes them apart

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
        if (definition.HasInnerPipes && !isGuide) return;   // a placed junction or fixture shows its pipes

        foreach (NodeDefinition node in definition.Nodes)
        {
            Vector2Int nodeCell = GridMath.ToWorldCell(node.GetCell(definition.Size), definition.Size, rotation, position);
            Vector2Int pipeCell = GridMath.ToWorldCell(node.PipeCell, definition.Size, rotation, position);
            bool isThrough = node.Direction == NodeDirection.Through;
            bool isInput = node.Direction == NodeDirection.Input;
            bool isTouching = world.TryGetTouchingPort(node, nodeCell, pipeCell, out _, out _);
            if (isTouching && isInput && !isGuide) continue;   // the output it touches is drawn in the same spot

            bool isJoined = isTouching ||
                (world.TryGetPipe(pipeCell, nodeCell.Towards(pipeCell), out Pipe pipe) && pipe.Kind == node.Kind);
            Color32 color = isThrough ? look.GetPipeColor(node.Kind, 0) : isInput ? look.InputColor : look.OutputColor;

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

    // A frame around a pipe fixture. It is red if the player shut it.
    public void AddFixture(Build build) => mesh.Add(new XRayShape
    {
        Kind = XRayKind.Tile, Position = GetPipeCenter(build.Position), Forward = Vector2.up, Size = look.FixtureSize,
        Color = build.Fixture.IsClosed ? look.RefusedColor : look.FixtureColor,
        Layer = XRayLayer.Pipes, Number = build.Fixture.IsClosed ? 1f : 0f
    });

    // One node of a building, in its own color and shape. marker is what else it looks like.
    // light is only for a node that a tool points out.
    public void AddPowerNode(WireEnd end, XRayShape marker, NodeLight? light = null)
    {
        NodeColor color = end.Node.Color;
        marker.Position = end.Marker;
        marker.Forward = Vector2.up;
        marker.Color = light == NodeLight.Refused ? look.RefusedColor : look.GetPowerColor(color);
        marker.Number = (int)color + ShapesPerLight * (light == null ? 0 : 1 + (int)light);
        mesh.Add(marker);
    }

    // All nodes of a building that isn't placed yet
    public void AddPowerNodes(BuildGuide guide)
    {
        if (guide.Definition.Power.Points.Length == 0) return;
        Build build = Build.NotInWorld(guide.Definition, guide.Position, guide.Rotation);
        XRayShape marker = new()
        {
            Kind = XRayKind.Power, Size = FitSize(build, look.GuidePowerNodeSize), Layer = XRayLayer.Guides
        };
        for (int point = 0; point < guide.Definition.Power.Points.Length; point++)
            AddPowerNode(new WireEnd(build, point), marker);
    }

    // The nodes of a pole are too close together for the big sizes
    public static float FitSize(Build build, float size) =>
        build.PowerNodes.Length > 1 ? Mathf.Min(size, GameRules.Power.NodeSpacing * 0.8f) : size;

    // Which way power goes through a wire. One in the middle, or more if it's long.
    public void AddWireArrows(WireArrows wire, float size, XRayLayer layer)
    {
        WireLine line = wire.Line;
        float length = Wire.GetDistance(line.From, line.To);
        if (length < XRayWorld.ShortestWire) return;

        XRayShape arrow = new()
        {
            Kind = XRayKind.Arrow, Size = size, Color = look.GetPowerColor(wire.Color), Layer = layer
        };
        int count = Mathf.Max(1, Mathf.RoundToInt(length / look.WireArrowSpacing));
        for (int i = 0; i < count; i++)
        {
            float place = (i + 0.5f) / count;
            Vector3 along = line.GetPoint(place + 0.05f) - line.GetPoint(place - 0.05f);
            arrow.Position = line.GetPoint(place);
            arrow.Forward = new Vector2(along.x, along.z).normalized;
            arrow.Number = i;   // from far away only every other one shows
            mesh.Add(arrow);
        }
    }
}
