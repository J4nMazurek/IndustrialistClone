using System.Collections.Generic;
using UnityEngine;

// Adds markers to an XRayMesh: the inputs, outputs and power nodes of a building, and the arrows on a wire.
// Used for what is built and for what is about to be placed.
public class XRayMarkers
{
    private const int ShapesPerLight = 4, LightsPerMark = 4;   // color, light and mark share one number, the shader takes them apart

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

    // isGuide = the building isn't placed yet. taken are the cells of everything that would be placed with it.
    public void AddPorts(World world, BuildDefinition definition, int rotation, Vector2Int position, bool isGuide,
        HashSet<Vector2Int> taken = null)
    {
        if (definition.HasInnerPipes && !isGuide) return;   // a placed junction or fixture shows its pipes

        foreach (NodeDefinition node in definition.Nodes)
        {
            Vector2Int nodeCell = GridMath.ToWorldCell(node.GetCell(definition.Size), definition.Size, rotation, position);
            Vector2Int pipeCell = GridMath.ToWorldCell(node.PipeCell, definition.Size, rotation, position);
            // In a row of fixtures only the open ends matter
            if (definition.HasInnerPipes && taken != null && taken.Contains(pipeCell)) continue;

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

    // What belongs at a port, right behind it in the building. state is for one that can change, 0 = it's always number.
    public void AddPortPicture(Build build, int node, int number, int state, XRayLayer layer)
    {
        Vector2Int nodeCell = build.GetNodeCell(node);
        Vector2 outward = build.GetPipeCell(node) - nodeCell;
        float depth = outward.x != 0f ? build.Size.x : build.Size.y;
        float half = look.PortPictureSize * 0.5f;
        float inside = Mathf.Min(look.PortSize * 0.5f + half, depth * 0.5f - half);   // a small one has two ports to fit
        mesh.Add(new XRayShape
        {
            Kind = XRayKind.PortPicture, Position = GetPipeCenter(nodeCell) + ToWorld(outward * (0.5f - inside)),
            Forward = Vector2.up, Size = look.PortPictureSize, Layer = layer, Number = number, State = state,
            Color = build.Definition.Nodes[node].Direction == NodeDirection.Input ? look.InputColor : look.OutputColor
        });
    }

    // The symbol of a pipe fixture. Red means that nothing gets through: it's shut, or nothing is picked for a filter.
    // picture is the place of what a filter lets through in ResourcePictures, -1 = the symbol.
    public void AddFixture(Build build, int picture) => AddFixture(build.Definition, build.Rotation, build.Position,
        build.Fixture.IsClosed || (build.Definition.HasChoice && build.Choice == null), picture, XRayLayer.Pipes);

    // The same for one that isn't placed yet
    public void AddFixture(BuildGuide guide) =>
        AddFixture(guide.Definition, guide.Rotation, guide.Position, false, -1, XRayLayer.Guides);

    private void AddFixture(BuildDefinition definition, int rotation, Vector2Int position, bool isShut, int picture,
        XRayLayer layer)
    {
        // The second port is straight on. A drain only has a way in, and pictures and dials stay upright.
        FixtureKind kind = definition.Fixture.Kind;
        bool isUpright = picture >= 0 || kind is FixtureKind.Meter or FixtureKind.Drain;
        PipeSides straightOn = isUpright ? PipeSides.North : PipeSides.East.Rotate(rotation);
        mesh.Add(new XRayShape
        {
            Kind = XRayKind.Fixture, Position = GetPipeCenter(position), Forward = straightOn.Offset(), Size = look.FixtureSize,
            Color = isShut ? look.RefusedColor : look.FixtureColor, Layer = layer,
            Number = (int)kind | (isShut ? 32 : 0) | (picture + 1) << 6   // the shader takes them apart
        });
    }

    // One node of a building, in its own color and shape. marker is what else it looks like.
    // light is only for a node that a tool points out.
    public void AddPowerNode(WireEnd end, XRayShape marker, NodeLight? light = null)
    {
        NodeColor color = end.Node.Color;
        marker.Position = end.Marker;
        marker.Forward = Vector2.up;
        marker.Color = light == NodeLight.Refused ? look.RefusedColor : look.GetPowerColor(color);
        marker.Number = (int)color + ShapesPerLight * ((light == null ? 0 : 1 + (int)light) + LightsPerMark * GetMark(end));
        mesh.Add(marker);
    }

    // 0 = a bolt, 1 = the way in, 2 and up = output 1 and up
    private static int GetMark(WireEnd end)
    {
        PowerDefinition power = end.Build.Definition.Power;
        return power.HasWays ? 1 + end.Node.Index : 0;
    }

    // All nodes of a building that isn't placed yet
    public void AddPowerNodes(Build build)
    {
        PowerDefinition power = build.Definition.Power;
        if (power.Points.Length == 0) return;
        XRayShape marker = new()
        {
            Kind = XRayKind.Power, Size = FitSize(build, look.GuidePowerNodeSize), Layer = XRayLayer.Guides
        };
        for (int point = 0; point < power.Points.Length; point++)
            AddPowerNode(new WireEnd(build, point), marker);
    }

    // The nodes of a pole are too close together for the big sizes
    public static float FitSize(Build build, float size) =>
        build.PowerNodes.Length > 1 ? Mathf.Min(size, GameRules.Power.NodeSpacing * 0.8f) : size;

    // A data cable. The dashes on it go from its source to its target.
    public void AddCable(DataRoute route, XRayLayer layer, int state)
    {
        XRayShape shape = new() { Kind = XRayKind.Cable, Size = look.DataCable, Color = look.DataColor, Layer = layer, State = state };
        float half = look.DataCable * 0.5f, start = 0f;
        AddStraight(route.From, route.Corner);
        AddStraight(route.Corner, route.To);

        void AddStraight(Vector2 from, Vector2 to)
        {
            float length = (to - from).magnitude;
            if (length < 0.01f) return;
            shape.Forward = (to - from) / length;
            Vector2 end = to + shape.Forward * half;   // so the corner is filled
            mesh.AddWirePiece(shape, ToWorld(from) + Vector3.up * look.PipeHeight, ToWorld(end) + Vector3.up * look.PipeHeight, start, start + length + half);
            start += length;
        }
    }

    // The symbol of a gate, over all of it
    public void AddSymbol(Build build, int number, XRayLayer layer) => mesh.Add(new XRayShape
    {
        Kind = XRayKind.PortPicture, Position = GridMath.GetCenter(build.Position, build.Size) + Vector3.up * look.PipeHeight,
        Forward = Vector2.up, Size = Mathf.Min(build.Size.x, build.Size.y) * look.PortPictureSize, Layer = layer, Number = number, Color = look.DataColor
    });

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
