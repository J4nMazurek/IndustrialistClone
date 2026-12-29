using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Drawing pipes
public partial class BuildingSystemController
{
    public void StartPiping()
    {
        StopAll();
        IsPiping = true;
        CancelLine();
    }

    // Which pipe to place. Lines that start or end at a port or pipe take over its kind.
    public void SetPipe(ResourceKind kind, int tier)
    {
        pipeKind = kind;
        pipeTier = tier;
        shownLine = null;
    }

    // Two ways to place, both start by pressing on the first cell:
    // hold and drag to draw the line, or let go and click a second cell to connect the two.
    // Clicking a pipe of a lower tier upgrades it instead.
    // With shift held every further click is a checkpoint. Letting go of shift places the whole line.
    void UpdatePiping()
    {
        if (RightClicked())
        {
            if (pipePath.Count == 0) { Finished?.Invoke(); return; }
            CancelLine();
        }
        if (isDrawing && !pressedInWorld) CancelLine();   // a panel or another window cut it short
        if (RotatePressed()) flipRoute = !flipRoute;

        bool hasCell = TryGetPipeCell(out Vector2Int cell, out bool usable);
        bool pressed = leftClick.WasPressedThisFrame() && !PointerOverHUD;
        bool released = isDrawing ? !leftClick.IsPressed() : leftClick.WasReleasedThisFrame();
        if (leftClick.WasPressedThisFrame()) pressedInWorld = pressed;

        if (pipePath.Count == 0)
        {
            Hint = "Click where the pipe starts, or hold and drag to draw it";
            if (!hasCell || PointerOverHUD) { HideLine(); return; }

            FindLine(cell, cell);
            // Without a way out there is no line to start. The cell can still close a gap on its own.
            bool boxedIn = usable && worldController.world.IsBoxedIn(cell, GetPipe(lineKind));
            if (boxedIn) usable = ConnectsAlone(cell);
            ShowLine(cell, cell, usable);
            Hint = DescribeStart(cell, usable, boxedIn);

            if (pressed && usable && boxedIn) PlaceLine(shownLineValid);
            else if (pressed && usable)
            {
                pipePath.Add(cell);
                isDrawing = true;
                pressTime = Time.unscaledTime;
            }
            else if (pressed) worldController.Effects.Refuse();
        }
        else if (isDrawing)
        {
            if (hasCell && usable && !PointerOverHUD) ExtendPath(cell);

            // A quick click may slip into the next cell, that still counts as a click
            bool isClick = !hasDrawn || (pipePath.Count <= 2 && Time.unscaledTime - pressTime < clickTime);
            if (released && isClick)
            {
                pipePath.RemoveRange(1, pipePath.Count - 1);
                isDrawing = hasDrawn = false;
                if (!ChainHeld() && worldController.world.TryGetPipe(pipePath[0], out Pipe pipe) &&
                    pipe.CanUpgradeTo(GetPipe(pipe.Kind)))
                {
                    line.Clear();
                    line.Add(pipePath[0]);
                    PlaceLine(PlanLine());
                }
            }
            else if (released && pipePath.Count == 1) CancelLine();   // dragged back to the start
            else
            {
                Vector2Int last = pipePath[pipePath.Count - 1];
                line.Clear();
                line.AddRange(pipePath);
                shownLineValid = PlanLine();
                ShowLine(pipePath[0], last, shownLineValid || pipePath.Count == 1);
                Hint = pipePath.Count == 1 ? "Drag to draw, or let go and click where it ends"
                    : shownLineValid ? "Let go to place, right click to cancel"
                    : "This line can't go here, right click to cancel";
                if (released) PlaceLine(shownLineValid);
            }
        }
        else if (pipePath.Count > 1 && !ChainHeld())
        {
            // Let go of shift, so the line ends at the last checkpoint
            line.Clear();
            line.AddRange(pipePath);
            if (PlanLine()) PlaceLine(true);
            else CancelLine();
        }
        else if (hasCell)
        {
            Vector2Int last = pipePath[pipePath.Count - 1];
            bool valid = usable && FindLine(last, cell);
            bool isLast = cell == last;
            ShowLine(last, cell, valid || isLast);
            Hint = DescribeEnd(cell, valid, isLast);
            if (!released || !pressedInWorld || PointerOverHUD) return;

            if (isLast && !valid) CancelLine();   // clicked the same pipe again
            else if (valid && !isLast && ChainHeld())
            {
                pipePath.Clear();
                pipePath.AddRange(line);
                shownLine = null;
            }
            else PlaceLine(valid);
        }
    }

    private string DescribeStart(Vector2Int cell, bool usable, bool boxedIn)
    {
        World world = worldController.world;
        if (usable)
            return boxedIn ? "Click to fill this gap"
                : world.TryGetPipe(cell, out Pipe pipe) && pipe.CanUpgradeTo(GetPipe(pipe.Kind)) ? "Click to upgrade this pipe, or drag to carry on from it"
                : "Click where the pipe starts, or hold and drag to draw it";
        return world.TryGetBuild(cell, out Build build) ? $"The {build.Definition.Title} has no free port here"
            : "There is no room for a pipe here";
    }

    private string DescribeEnd(Vector2Int cell, bool valid, bool isLast)
    {
        World world = worldController.world;
        if (isLast && pipePath.Count > 1) return "Click the next corner, or let go of Shift to place";
        if (isLast) return "Click where it ends, right click to cancel";
        if (valid)
            return ChainHeld() ? "Click to add a corner, let go of Shift to place"
                : "Click to place, R to bend the other way, Shift+click for a corner";
        if (world.TryGetPipe(cell, out Pipe pipe) && GetFixedKind() is ResourceKind kind && kind != pipe.Kind)
            return "Item pipes and fluid pipes can't be joined";
        return world.TryGetBuild(cell, out Build build) ? $"The {build.Definition.Title} has no free port that fits"
            : "There is no way to get there";
    }

    // True if a single pipe in this cell would join a port or another pipe
    private bool ConnectsAlone(Vector2Int cell) =>
        (linePlan.TryGetValue(cell, out PlannedPipe planned) && planned.Connections != PipeSides.None) ||
        worldController.world.GetPortSides(cell, lineKind) != PipeSides.None;

    // Makes the drawn path follow the cursor. Moving back over it takes pieces away again,
    // but coming back to the start from another side closes the loop.
    private void ExtendPath(Vector2Int target)
    {
        while (pipePath[pipePath.Count - 1] != target)
        {
            hasDrawn = true;
            Vector2Int last = pipePath[pipePath.Count - 1];
            Vector2Int gap = target - last;
            Vector2Int next = last + (Mathf.Abs(gap.x) >= Mathf.Abs(gap.y)
                ? new Vector2Int(Math.Sign(gap.x), 0)
                : new Vector2Int(0, Math.Sign(gap.y)));

            int visited = pipePath.LastIndexOf(next);
            bool closesLoop = visited == 0 && pipePath.Count > 3 && last != pipePath[1];
            if (closesLoop) pipePath.Add(next);
            else if (visited >= 0) pipePath.RemoveRange(visited + 1, pipePath.Count - visited - 1);
            else if (CanCross(next)) pipePath.Add(next);
            else
            {
                // Something is in the way: go around it, or wait until the cursor is somewhere reachable
                PipeDefinition definition = GetPipe(GetLineKind(target));
                if (definition == null || !PipeRouter.TryFindRoute(worldController.world, last, target,
                    definition, flipRoute, new HashSet<Vector2Int>(pipePath), line)) return;
                pipePath.AddRange(line.GetRange(1, line.Count - 1));
            }
        }
    }

    // Free ground, or a pipe the line can join
    private bool CanCross(Vector2Int cell)
    {
        if (worldController.world.IsFree(cell)) return true;
        return worldController.world.TryGetPipe(cell, out Pipe pipe) &&
            (GetFixedKind() ?? pipe.Kind) == pipe.Kind;
    }

    // What the line has to carry because of where it started or a pipe it joined. Null = still open.
    private ResourceKind? GetFixedKind()
    {
        if (pipePath.Count == 0) return null;
        ResourceKind? kind = worldController.world.GetPipeKind(pipePath[0], pipeKind);
        for (int i = 1; i < pipePath.Count && kind == null; i++)
            if (worldController.world.TryGetPipe(pipePath[i], out Pipe pipe)) kind = pipe.Kind;
        return kind;
    }

    private ResourceKind GetLineKind(Vector2Int end) =>
        GetFixedKind() ?? worldController.world.GetPipeKind(end, pipeKind) ?? pipeKind;

    // The selected tier for this kind, null if there is none
    private PipeDefinition GetPipe(ResourceKind kind) => worldController.buildRegistry.GetPipe(kind, pipeTier);

    // Fills line and linePlan with the automatic route between two cells, after what is in pipePath already
    private bool FindLine(Vector2Int start, Vector2Int end)
    {
        var key = (start, end, flipRoute);
        if (shownLine == key) return shownLineValid;   // the cursor is still in the same cell

        PipeDefinition definition = GetPipe(GetLineKind(end));
        bool hasCheckpoints = pipePath.Count > 1;
        PipeSides heading = hasCheckpoints ? pipePath[pipePath.Count - 2].Towards(start) : PipeSides.None;
        shownLineValid = definition != null && PipeRouter.TryFindRoute(worldController.world, start, end,
            definition, flipRoute, hasCheckpoints ? new HashSet<Vector2Int>(pipePath) : null, line, heading);
        if (!shownLineValid) return false;

        if (hasCheckpoints) line.InsertRange(0, pipePath.GetRange(0, pipePath.Count - 1));
        shownLineValid = PlanLine();
        return shownLineValid;
    }

    private bool PlanLine()
    {
        lineKind = GetLineKind(line[line.Count - 1]);
        PipeDefinition definition = GetPipe(lineKind);
        return definition != null && worldController.world.PlanPipes(line, definition, linePlan);
    }

    private void ShowLine(Vector2Int start, Vector2Int end, bool valid)
    {
        var key = (start, end, flipRoute);
        if (shownLine == key && !isDrawing) return;
        shownLine = key;

        // Nothing fits between them, so only show the two ends in red, and what leads up to the last checkpoint
        if (!valid)
        {
            PipeDefinition definition = GetPipe(GetLineKind(end));
            linePlan.Clear();
            if (!isDrawing && pipePath.Count > 1 && definition != null)
                worldController.world.PlanPipes(pipePath, definition, linePlan);
            linePlan.TryAdd(start, new PlannedPipe(definition, PipeSides.None));
            linePlan.TryAdd(end, new PlannedPipe(definition, PipeSides.None));
        }

        World world = worldController.world;
        linePieces.Clear();
        foreach ((Vector2Int cell, PlannedPipe planned) in linePlan)
        {
            PipeDefinition shown = planned.Definition;
            PipeSides connections = planned.Connections;
            if (world.TryGetPipe(cell, out Pipe pipe))
            {
                // Only gets a ghost under the cursor or when it is upgraded. That ghost keeps the shape
                // of the old pipe, because the slimmer tier 2 would be hidden inside it.
                if (cell != end && (valid || cell != start) && pipe.Definition == shown) continue;
                shown = pipe.Definition;
                connections |= pipe.Connections;
            }
            if (shown == null) continue;
            linePieces.Add((cell, shown.GetPiece(connections, world.GetPortSides(cell, shown.Kind),
                world.GetThinnerSides(cell, shown, connections, linePlan))));
        }

        // The preview wants the piece under the cursor last
        int index = linePieces.FindIndex(piece => piece.cell == end);
        if (index >= 0)
        {
            var piece = linePieces[index];
            linePieces.RemoveAt(index);
            linePieces.Add(piece);
        }
        PP.UpdatePipePreview(linePieces, valid);
    }

    private void PlaceLine(bool valid)
    {
        if (!valid)
        {
            worldController.Effects.Refuse();
            return;   // keeps the start, so another end can be picked
        }

        worldController.PlacePipes(linePlan);
        CancelLine();
    }

    private void CancelLine()
    {
        pipePath.Clear();
        isDrawing = hasDrawn = pressedInWorld = false;
        shownLine = null;
    }

    private void HideLine()
    {
        if (shownLine == null) return;
        shownLine = null;
        PP.Hide();
    }

    // The cell under the cursor. On a machine that is the cell in front of the closest port that fits.
    private bool TryGetPipeCell(out Vector2Int cell, out bool usable)
    {
        cell = Vector2Int.zero;
        usable = false;
        if (!TryGetPlacementPoint(out Vector3 point)) return false;

        World world = worldController.world;
        cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
        ResourceKind? kind = GetFixedKind();

        if (world.TryGetBuild(cell, out Build build))
            usable = TryGetPortCell(build, point, kind, ref cell);
        else
            usable = !world.TryGetPipe(cell, out Pipe pipe) || kind == null || pipe.Kind == kind;
        return true;
    }

    private bool TryGetPortCell(Build build, Vector3 point, ResourceKind? kind, ref Vector2Int cell)
    {
        World world = worldController.world;
        // Passing over a machine while drawing shouldn't pull the line to a port on its far side
        float bestScore = isDrawing ? portSnapDistance * portSnapDistance : float.MaxValue;
        if (!isDrawing && pipePath.Count == 1 && IsStartMachine(build))
        {
            cell = pipePath[0];   // still on the machine the line starts at
            return true;
        }

        bool fromOutput = pipePath.Count > 0 && StartsAt(NodeDirection.Output);
        bool fromInput = pipePath.Count > 0 && StartsAt(NodeDirection.Input);
        bool found = false;

        for (int i = 0; i < build.Nodes.Length; i++)
        {
            NodeDefinition node = build.Definition.Nodes[i];
            if (kind != null && node.Kind != kind) continue;

            Vector2Int port = build.GetPipeCell(i);
            bool hasPipe = world.TryGetPipe(port, out Pipe pipe);
            if (hasPipe ? pipe.Kind != node.Kind : !world.IsFree(port)) continue;

            float score = (new Vector2(port.x + 0.5f, port.y + 0.5f) - new Vector2(point.x, point.z)).sqrMagnitude;
            if (!isDrawing)
            {
                // Prefer ports that are still free, and connect outputs to inputs
                if (hasPipe) score += 1000f;
                if (node.Direction == NodeDirection.Output ? fromOutput : fromInput) score += 10000f;
            }
            if (score >= bestScore) continue;

            bestScore = score;
            cell = port;
            found = true;
        }
        return found;
    }

    private bool IsStartMachine(Build build)
    {
        for (int i = 0; i < build.Nodes.Length; i++)
            if (build.GetPipeCell(i) == pipePath[0]) return true;
        return false;
    }

    private bool StartsAt(NodeDirection direction)
    {
        World world = worldController.world;
        ResourceKind kind = GetLineKind(pipePath[0]);
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (world.TryGetPort(pipePath[0], side, out NodeDefinition node, kind) && node.Direction == direction)
                return true;
        return false;
    }

    public void StopPiping()
    {
        IsPiping = false;
        CancelLine();
        if (PP) PP.Hide();
    }
}
