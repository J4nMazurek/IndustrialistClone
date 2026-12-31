using System.Collections.Generic;
using UnityEngine;

// Shows the copy that hangs on the cursor. What doesn't fit is red.
public class PastePreview
{
    private readonly List<Ghost> ghosts = new();
    private readonly List<BuildGuide> guides = new();
    private readonly List<WireLine> wires = new();
    private readonly FixturePlan fixtures = new();

    public void Show(World world, PlacementPreview preview, XRayView xray, BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        ghosts.Clear();
        guides.Clear();
        FitFixtures(world, copy, origin);
        AddBuilds(world, copy, plan, origin);
        AddPipes(world, copy, plan, origin);
        preview.ShowGhosts(ghosts);
        xray.ShowGuides(guides);

        // Only when it fits, because the wires can't be partly red
        copy.GetWireLines(origin, wires);
        if (plan.Fits) preview.ShowWire(wires, Voltage.Normal, true);
        else preview.HideWire();
    }

    // Against a pipe of a higher tier they are placed as that tier
    private void FitFixtures(World world, BuildCopy copy, Vector2Int origin)
    {
        fixtures.Clear();
        foreach (BuildCopy.CopiedBuild build in copy.Builds)
            if (build.Definition.IsFixture) fixtures.Add(build.Definition, build.Rotation, origin + build.Position);
        fixtures.Fit(world);
    }

    private void AddBuilds(World world, BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        for (int i = 0; i < copy.Builds.Count; i++)
        {
            BuildCopy.CopiedBuild build = copy.Builds[i];
            Vector2Int position = origin + build.Position;
            BuildDefinition definition = build.Definition.IsFixture ? fixtures.Get(position) : build.Definition;
            ghosts.Add(Ghost.Of(definition, build.Rotation, position, plan.DoesBuildFit[i])
                .WithCaps(world, definition, build.Rotation, position, fixtures));
            guides.Add(new BuildGuide(definition, build.Rotation, position));
        }
    }

    private void AddPipes(World world, BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        for (int i = 0; i < copy.Pipes.Count; i++)
        {
            BuildCopy.CopiedPipe pipe = copy.Pipes[i];
            Vector2Int cell = origin + pipe.Position;
            if (!plan.Cells.TryGetValue(cell, out PlannedPipe planned))
                planned = new PlannedPipe(pipe.Definition, pipe.Connections);
            PipePiece piece = world.GetPiece(cell, planned.Definition, planned.Connections, plan.Cells, pipe.Ports);
            ghosts.Add(Ghost.Of(piece, cell, plan.DoesPipeFit[i]));
        }
    }
}
