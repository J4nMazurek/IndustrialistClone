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

// How a power node should light up
public enum NodeLight { Possible, Selected, Refused }

// What the current tool points out in the x-ray view: the nodes of buildings that are about to be placed, and
// power nodes that are lit up, and which way power will go through a wire. The mesh is only made again when one of those or the world changed.
public class XRayToolMarks
{
    public XRayMesh Mesh { get; } = new();

    private readonly XRayLook look;
    private readonly XRayMarkers markers;
    private readonly List<BuildGuide> guides = new();
    private readonly List<(Build build, NodeLight light)> lights = new();
    private readonly List<(Vector3 from, Vector3 to)> directions = new();
    private bool hasChanged;
    private int shownRevision = -1;

    public XRayToolMarks(XRayLook look)
    {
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
        hasChanged = true;
    }

    public void LightUp(IReadOnlyList<(Build build, NodeLight light)> nodes)
    {
        if (AreLit(nodes)) return;
        lights.Clear();
        for (int i = 0; i < (nodes?.Count ?? 0); i++) lights.Add(nodes[i]);
        hasChanged = true;
    }

    public void ShowDirections(IReadOnlyList<(Vector3 from, Vector3 to)> wires)
    {
        if (ArePointedOut(wires)) return;
        directions.Clear();
        for (int i = 0; i < (wires?.Count ?? 0); i++) directions.Add(wires[i]);
        hasChanged = true;
    }

    private bool AreShown(IReadOnlyList<BuildGuide> shown)
    {
        if ((shown?.Count ?? 0) != guides.Count) return false;
        for (int i = 0; i < guides.Count; i++)
            if (!shown[i].IsSame(guides[i])) return false;
        return true;
    }

    private bool AreLit(IReadOnlyList<(Build build, NodeLight light)> nodes)
    {
        if ((nodes?.Count ?? 0) != lights.Count) return false;
        for (int i = 0; i < lights.Count; i++)
            if (nodes[i] != lights[i]) return false;
        return true;
    }

    private bool ArePointedOut(IReadOnlyList<(Vector3 from, Vector3 to)> wires)
    {
        if ((wires?.Count ?? 0) != directions.Count) return false;
        for (int i = 0; i < directions.Count; i++)
            if (wires[i] != directions[i]) return false;
        return true;
    }

    // For when the look changed
    public void Refresh() => hasChanged = true;

    // Changes in the world matter too, because pipes can join a port or be in its way
    public void RebuildIfChanged(World world)
    {
        bool isEmpty = guides.Count == 0 && lights.Count == 0 && directions.Count == 0;
        if (!hasChanged && (isEmpty || shownRevision == world.Revision)) return;
        hasChanged = false;
        shownRevision = world.Revision;

        Mesh.CutTo(0);
        foreach (BuildGuide guide in guides)
        {
            markers.AddPorts(world, guide.Definition, guide.Rotation, guide.Position, true);
            markers.AddPowerNodes(guide.Definition, guide.Rotation, guide.Position, new XRayShape
            {
                Kind = XRayKind.Power, Forward = Vector2.up, Size = look.GuidePowerNodeSize,
                Color = look.PowerColor, Layer = XRayLayer.Guides
            });
        }

        foreach ((Build build, NodeLight light) in lights)
        {
            // Buildings that aren't placed yet have no ID
            if (build == null || (build.InstanceID != 0 && !world.Builds.ContainsKey(build.InstanceID))) continue;
            markers.AddPowerNodes(build.Definition, build.Rotation, build.Position, new XRayShape
            {
                Kind = XRayKind.LitPower, Forward = Vector2.up, Size = look.LitPowerNodeSize,
                Color = look.GetNodeColor(light), Layer = XRayLayer.Guides,
                Number = light switch { NodeLight.Selected => 1f, NodeLight.Refused => -1f, _ => 0f }
            });
        }

        foreach ((Vector3 from, Vector3 to) in directions)
            markers.AddWireArrows(from, to, look.GuideWireArrowSize, XRayLayer.Guides);
        Mesh.Upload();
    }
}
