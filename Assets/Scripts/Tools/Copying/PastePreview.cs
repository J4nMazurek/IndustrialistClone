using System.Collections.Generic;
using UnityEngine;

// Shows the copy that hangs on the cursor. What doesn't fit is red.
public class PastePreview
{
    private readonly List<Ghost> ghosts = new();
    private readonly List<BuildGuide> guides = new();
    private readonly List<(Vector3 from, Vector3 to)> strands = new();

    public void Show(World world, PlacementPreview preview, XRayView xray, BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        ghosts.Clear();
        guides.Clear();
        AddBuilds(copy, plan, origin);
        AddPipes(world, copy, plan, origin);
        preview.ShowGhosts(ghosts);
        xray.ShowGuides(guides);

        // Only when it fits, because the wires can't be partly red
        copy.GetStrands(origin, strands);
        if (plan.Fits) preview.ShowWire(strands, Voltage.Low, true);
        else preview.HideWire();
    }

    private void AddBuilds(BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        for (int i = 0; i < copy.Builds.Count; i++)
        {
            BuildCopy.CopiedBuild build = copy.Builds[i];
            Vector2Int position = origin + build.Position;
            ghosts.Add(Ghost.Of(build.Definition, build.Rotation, position, plan.DoesBuildFit[i]));
            guides.Add(new BuildGuide(build.Definition, build.Rotation, position));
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
            PipePiece piece = planned.Definition.GetPiece(planned.Connections,
                pipe.Ports | world.GetPortSides(cell, planned.Definition.Kind),
                world.GetThinnerSides(cell, planned.Definition, planned.Connections, plan.Cells));
            ghosts.Add(Ghost.Of(piece, cell, plan.DoesPipeFit[i]));
        }
    }
}
