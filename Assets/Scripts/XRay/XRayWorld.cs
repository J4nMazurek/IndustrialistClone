using System.Collections.Generic;
using UnityEngine;

// Everything that is built, as the x-ray view shows it: pipes with their contents and arrows, wires with their
// pulses and arrows, and the nodes of all buildings. The mesh is only filled again after a change (World.Revision).
// What moves is in two lists of values that the shader looks up, so those are all that is new every frame.
public class XRayWorld
{
    // The states start with one for everything that stands still, then come the pipe networks, then the wires, then the
    // nodes of poles and batteries, and then the ports with a picture that can change.
    // Pipes stay in the mesh when only wires change, so theirs can't depend on how many wires there are.
    private const int FirstNetworkState = 1;

    public const float ShortestWire = 0.05f;    // metres, less has no direction to draw it in
    private const float WirePiece = 3f;         // metres. Wires hang through, so they are drawn in straight pieces.

    public XRayMesh Mesh { get; } = new();

    private readonly XRayLook look;
    private readonly XRayMarkers markers;
    private readonly PipeArrows pipes = new();
    private readonly AllPipeContents networks;
    private readonly WirePulses pulses;
    private readonly List<PowerNode> passingNodes = new();   // the ones that can be full
    private readonly List<DataWire> cables = new();
    private readonly ResourcePictures pictures;
    public PortPictures PortPictures { get; }
    private readonly XRayBuffer states;     // how far things moved, for every network and wire, and which nodes are full
    private readonly XRayBuffer contents;   // what is inside, for every network
    private int shownRevision = -1;
    private int pipeVertices = -1;          // how much of the mesh the pipes are, -1 = they have to be filled in

    private int FirstWireState => FirstNetworkState + networks.All.Count;
    private int FirstNodeState => FirstWireState + pulses.Count;
    private int FirstPortState => FirstNodeState + passingNodes.Count;
    private int FirstCableState => FirstPortState + PortPictures.Count;

    public XRayWorld(Material material, XRayLook look, WirePulseSettings pulseSettings, PipeContentsSettings contentsSettings)
    {
        this.look = look;
        markers = new XRayMarkers(Mesh, look);
        networks = new AllPipeContents(pipes, contentsSettings);
        pulses = new WirePulses(pulseSettings);
        pictures = new ResourcePictures(material);
        PortPictures = new PortPictures(pictures);
        states = new XRayBuffer(material, "_XRayStates", 64);
        contents = new XRayBuffer(material, "_XRayContents", 256);
        material.SetTexture("_Pictures", pictures.Texture);
    }

    public void Dispose()
    {
        Mesh.Dispose();
        pictures.Dispose();
        states.Dispose();
        contents.Dispose();
    }

    // Every frame while it shows
    public void Move(float deltaTime)
    {
        pulses.Update(deltaTime);
        networks.Update(deltaTime);
    }

    // Every frame while it doesn't show
    public void Skip() => networks.Skip();

    // For when the look changed
    public void Refresh() => shownRevision = pipeVertices = -1;

    public void RebuildIfChanged(World world)
    {
        if (shownRevision == world.Revision) return;
        shownRevision = world.Revision;
        pulses.Match(world);
        if (pipes.Rebuild(world))
        {
            networks.Match();
            pipeVertices = -1;
        }

        // What comes first ends up underneath
        if (pipeVertices < 0) FillPipes();
        else Mesh.CutTo(pipeVertices);
        for (int i = 0; i < pulses.Count; i++) AddWire(pulses.GetWire(i), FirstWireState + i);
        for (int i = 0; i < pulses.Count; i++) AddWireArrows(pulses.GetWire(i));
        foreach (Build build in world.Builds.Values)
            markers.AddPorts(world, build.Definition, build.Rotation, build.Position, false);
        foreach (Build build in world.Builds.Values)   // over the ports of machines next to them
            if (build.Fixture != null) markers.AddFixture(build, GetPicture(build));
        passingNodes.Clear();
        foreach (Build build in world.Builds.Values) AddPowerNodes(build);
        PortPictures.Clear();
        foreach (Build build in world.Builds.Values) AddPortPictures(build);
        AddLogic(world);
        Mesh.Upload();
    }

    private void AddLogic(World world)
    {
        cables.Clear();
        foreach (DataWire wire in world.Data.All.Values)
        {
            markers.AddCable(DataRoute.Of(wire), XRayLayer.Data, FirstCableState + cables.Count);
            cables.Add(wire);
        }
        foreach (Build build in world.Builds.Values)
            if (build.Definition.Task is GateTaskDefinition && build.Definition.Icon != null)
                markers.AddSymbol(build, pictures.GetNumber(build.Definition.Icon), XRayLayer.Data);
    }

    // What a filter lets through
    private int GetPicture(Build fixture) =>
        fixture.Definition.HasChoice && fixture.Choice != null ? pictures.GetNumber(fixture.Choice.Icon) : -1;

    private void AddPortPictures(Build build)
    {
        if (build.Definition.HasInnerPipes) return;
        bool canChange = PortPictures.CanChange(build);
        for (int node = 0; node < build.Nodes.Length; node++)
        {
            int number = canChange ? 0 : PortPictures.GetFixed(build, node);
            int state = canChange ? FirstPortState + PortPictures.Add(build, node) : 0;
            if (number >= 0) markers.AddPortPicture(build, node, number, state, XRayLayer.Pipes);
        }
    }

    private void AddPowerNodes(Build build)
    {
        PowerDefinition power = build.Definition.Power;
        if (power.Points.Length == 0) return;

        int firstState = FirstNodeState + passingNodes.Count;
        if (power.CanPassOn) passingNodes.AddRange(build.PowerNodes);
        XRayShape marker = new()
        {
            Kind = XRayKind.Power, Size = XRayMarkers.FitSize(build, look.PowerNodeSize), Layer = XRayLayer.Power
        };
        for (int point = 0; point < power.Points.Length; point++)
        {
            WireEnd end = new(build, point);
            marker.State = power.CanPassOn ? firstState + end.Node.Index : 0;
            markers.AddPowerNode(end, marker);
        }
    }

    private void FillPipes()
    {
        Mesh.CutTo(0);
        XRayShape shape = new() { Kind = XRayKind.Pipe, Forward = Vector2.up, Size = 1f, Layer = XRayLayer.Pipes };
        foreach (PipeCell cell in pipes.Cells)
        {
            shape.Position = markers.GetPipeCenter(cell.Pipe.Position);
            shape.Color = look.GetPipeColor(cell.Pipe.Kind, pipes.Groups[cell.Group].Tint);
            shape.State = FirstNetworkState + cell.Group;
            shape.Number = PackPipe(cell);
            Mesh.Add(shape);
        }

        XRayShape arrow = new() { Kind = XRayKind.Arrow, Size = look.ArrowSize, Layer = XRayLayer.Pipes };
        foreach (PipeCell cell in pipes.Cells)
        {
            if (cell.ArrowsOut == PipeSides.None) continue;
            Vector3 center = markers.GetPipeCenter(cell.Pipe.Position);
            arrow.Color = look.GetPipeColor(cell.Pipe.Kind, pipes.Groups[cell.Group].Tint);
            arrow.Number = cell.Step;
            foreach (PipeSides side in PipeSidesExtensions.Each)
            {
                if (!cell.ArrowsOut.Has(side)) continue;
                arrow.Forward = side.Offset();
                arrow.Position = center + XRayMarkers.ToWorld(arrow.Forward * 0.5f);
                Mesh.Add(arrow);
            }
        }
        pipeVertices = Mesh.Count;
    }

    // What the shader has to know about a pipe, as bits: the open sides, the sides things come in and go out,
    // its place along the arrows and whether it's for fluids
    private static int PackPipe(PipeCell cell) =>
        (int)cell.OpenSides | (int)cell.MovesIn << 4 | (int)cell.MovesOut << 8 |
        ((int)cell.Step & (ItemPlaces.Count - 1)) << 12 | (cell.Pipe.Kind == ResourceKind.Fluid ? 1 << 16 : 0);

    private void AddWire(Wire wire, int state)
    {
        WireLine line = wire.XRayLine;
        Vector2 along = new(line.To.x - line.From.x, line.To.z - line.From.z);
        float length = along.magnitude;
        if (length < ShortestWire) return;

        XRayShape shape = new()
        {
            Kind = XRayKind.Wire, Forward = along / length, Size = look.GetWireThickness(wire.Voltage),
            Color = look.GetPowerColor(wire.Color), Layer = XRayLayer.Power, State = state
        };
        int pieces = Mathf.Clamp(Mathf.CeilToInt(length / WirePiece), 2, 16);
        Vector3 last = line.From;
        for (int i = 1; i <= pieces; i++)
        {
            Vector3 next = line.GetPoint(i / (float)pieces);
            shape.Forward = new Vector2(next.x - last.x, next.z - last.z).normalized;
            Mesh.AddWirePiece(shape, last, next, length * (i - 1) / pieces, length * i / pieces);
            last = next;
        }
    }

    private void AddWireArrows(Wire wire) =>
        markers.AddWireArrows(WireArrows.Of(wire), look.WireArrowSize, XRayLayer.Power);

    // Sends what moved to the graphics card
    public void UploadValues()
    {
        int stateCount = FirstCableState + cables.Count;
        int contentsCount = 0;
        foreach (PipeContents inside in networks.All) contentsCount += inside.ValueCount;
        states.MakeRoom(stateCount);
        contents.MakeRoom(contentsCount);

        int state = FirstNetworkState, start = 0;
        foreach (PipeContents inside in networks.All)
        {
            states.Values[state++] = new Vector4(inside.Phase, inside.Strength, start);
            inside.Write(contents.Values, start, pictures);
            start += inside.ValueCount;
        }
        for (int i = 0; i < pulses.Count; i++) states.Values[state++] = pulses.GetState(i);
        foreach (PowerNode node in passingNodes) states.Values[state++] = new Vector4(node.IsFull ? 1f : 0f, 0f);
        int turn = look.PictureTurn;
        for (int i = 0; i < PortPictures.Count; i++) states.Values[state++] = new Vector4(PortPictures.GetNow(i, turn), 0f);

        foreach (DataWire wire in cables) states.Values[state++] = new Vector4(wire.Value != 0f ? 1f : 0f, 0f);

        states.Upload(stateCount);
        contents.Upload(contentsCount);
        pictures.DrawNew();
    }
}
