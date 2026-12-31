using System;
using System.Collections.Generic;
using UnityEngine;

// A building that would be placed, for the guides that show where its nodes are
public readonly struct BuildGuide
{
    public readonly BuildDefinition Definition;
    public readonly int Rotation;
    public readonly Vector2Int Position;

    public BuildGuide(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Definition = definition;
        Rotation = rotation;
        Position = position;
    }

    public bool IsSame(BuildGuide other) =>
        Definition == other.Definition && Rotation == other.Rotation && Position == other.Position;
}

// How a power node should light up. The shader has the same order.
public enum NodeLight { Possible, Selected, Refused }

public readonly struct LitNode : IEquatable<LitNode>
{
    public readonly WireEnd End;
    public readonly NodeLight Light;

    public LitNode(WireEnd end, NodeLight light)
    {
        End = end;
        Light = light;
    }

    public bool Equals(LitNode other) => End.Equals(other.End) && Light == other.Light;
}

// The arrows along a wire
public readonly struct WireArrows : IEquatable<WireArrows>
{
    public readonly WireLine Line;
    public readonly NodeColor Color;

    private WireArrows(WireLine line, NodeColor color)
    {
        Line = line;
        Color = color;
    }

    public static WireArrows Of(Wire wire) => new(wire.XRayLine, wire.Color);
    public static WireArrows Between(WireEnd from, WireEnd to) =>
        new(WireLine.BetweenMarkers(from, to), Wire.GetColor(from.Node, to.Node));

    public bool Equals(WireArrows other) => Line.Equals(other.Line) && Color == other.Color;
}

// What the current tool points out in the x-ray view: the nodes of buildings that are about to be placed, power nodes
// that are lit up, and which way power will go through a wire. The mesh is only made again when one of those or the
// world changed.
public class XRayToolMarks
{
    public XRayMesh Mesh { get; } = new();

    private readonly XRayLook look;
    private readonly XRayMarkers markers;
    private readonly List<BuildGuide> guides = new();
    private readonly HashSet<Vector2Int> taken = new();   // the cells of the guides
    private readonly List<LitNode> lights = new();
    private readonly List<WireArrows> directions = new();
    private DataRoute? cable;
    private bool hasChanged;
    private int shownRevision = -1;
    private int shownTurn = -1;    // of the pictures at the ports, -1 = they all stay the same
    private readonly PortPictures pictures;

    // The building that is about to be placed, if it is only one
    public Build Guided { get; private set; }

    public XRayToolMarks(XRayLook look, PortPictures pictures)
    {
        this.pictures = pictures;
        this.look = look;
        markers = new XRayMarkers(Mesh, look);
    }

    public void Dispose() => Mesh.Dispose();

    // The tools call this every frame, mostly with the same as before
    public void ShowGuides(IReadOnlyList<BuildGuide> shown)
    {
        if (AreShown(shown)) return;
        guides.Clear();
        for (int i = 0; i < (shown?.Count ?? 0); i++) guides.Add(shown[i]);
        Guided = guides.Count == 1 ? Build.NotInWorld(guides[0].Definition, guides[0].Position, guides[0].Rotation) : null;
        hasChanged = true;
    }

    public void LightUp(IReadOnlyList<LitNode> nodes)
    {
        if (AreSame(nodes, lights)) return;
        lights.Clear();
        for (int i = 0; i < (nodes?.Count ?? 0); i++) lights.Add(nodes[i]);
        hasChanged = true;
    }

    public void ShowDirections(IReadOnlyList<WireArrows> wires)
    {
        if (AreSame(wires, directions)) return;
        directions.Clear();
        for (int i = 0; i < (wires?.Count ?? 0); i++) directions.Add(wires[i]);
        hasChanged = true;
    }

    public void ShowCable(DataRoute? route)
    {
        if (Nullable.Equals(route, cable)) return;
        cable = route;
        hasChanged = true;
    }

    private bool AreShown(IReadOnlyList<BuildGuide> shown)
    {
        if ((shown?.Count ?? 0) != guides.Count) return false;
        for (int i = 0; i < guides.Count; i++)
            if (!shown[i].IsSame(guides[i])) return false;
        return true;
    }

    private static bool AreSame<T>(IReadOnlyList<T> wanted, List<T> shown) where T : IEquatable<T>
    {
        if ((wanted?.Count ?? 0) != shown.Count) return false;
        for (int i = 0; i < shown.Count; i++)
            if (!wanted[i].Equals(shown[i])) return false;
        return true;
    }

    private void FindTakenCells()
    {
        taken.Clear();
        foreach (BuildGuide guide in guides)
        {
            Vector2Int size = guide.Definition.GetSize(guide.Rotation);
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++) taken.Add(guide.Position + new Vector2Int(x, y));
        }
    }

    private void AddPortPictures(Build build, int turn)
    {
        if (build.Definition.HasInnerPipes) return;
        for (int node = 0; node < build.Nodes.Length; node++)
        {
            int number = pictures.GetNow(build, node, turn, out bool takesTurns);
            if (takesTurns) shownTurn = turn;
            if (number >= 0) markers.AddPortPicture(build, node, number, 0, XRayLayer.Guides);
        }
    }

    // For when the look changed
    public void Refresh() => hasChanged = true;

    // Changes in the world matter too, because pipes can join a port or be in its way
    public void RebuildIfChanged(World world)
    {
        bool isEmpty = guides.Count == 0 && lights.Count == 0 && directions.Count == 0 && cable == null;
        int turn = look.PictureTurn;
        bool isNextTurn = shownTurn >= 0 && shownTurn != turn;
        if (!hasChanged && !isNextTurn && (isEmpty || shownRevision == world.Revision)) return;
        hasChanged = false;
        shownTurn = -1;
        shownRevision = world.Revision;

        Mesh.CutTo(0);
        FindTakenCells();
        foreach (BuildGuide guide in guides)
        {
            markers.AddPorts(world, guide.Definition, guide.Rotation, guide.Position, true, taken);
            Build build = Build.NotInWorld(guide.Definition, guide.Position, guide.Rotation);
            AddPortPictures(build, turn);
            markers.AddPowerNodes(build);
        }
        foreach (BuildGuide guide in guides)
            if (guide.Definition.IsFixture) markers.AddFixture(guide);

        foreach (LitNode node in lights)
        {
            Build build = node.End.Build;
            if (!world.Builds.ContainsKey(build.InstanceID)) continue;
            markers.AddPowerNode(node.End, new XRayShape
            {
                Kind = XRayKind.LitPower, Size = XRayMarkers.FitSize(build, look.LitPowerNodeSize), Layer = XRayLayer.Guides
            }, node.Light);
        }

        foreach (WireArrows wire in directions)
            markers.AddWireArrows(wire, look.GuideWireArrowSize, XRayLayer.Guides);
        if (cable is DataRoute route) markers.AddCable(route, XRayLayer.Guides, 0);
        Mesh.Upload();
    }
}
