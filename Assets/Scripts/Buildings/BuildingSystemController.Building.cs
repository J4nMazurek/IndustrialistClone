using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Placing buildings, and what the tools share for pressing and dragging
public partial class BuildingSystemController
{
    private const int MaxRow = 100;   // buildings in one drag

    private readonly List<Vector2Int> row = new();        // where the buildings in the preview go
    private readonly List<Ghost> rowGhosts = new();
    private readonly List<BuildGuide> rowGuides = new();
    private readonly List<(Vector3 from, Vector3 to)> rowStrands = new();
    private Vector2Int rowStart;     // the first one
    private Build rowSource, rowTarget;   // a line of poles can run from and to something that is there already
    private Build lastPlaced;        // shift wires the next one to it
    private (Vector2Int start, Vector2Int pull, int rotation, bool chain, int source, int target, int revision)? shownRow;

    private enum Press { None, Started, Held, Released }
    private Vector3 pressPoint;      // on the ground
    private bool pressEnded;         // the button came up in the same frame it went down

    // Follows the left button from a press in the world until it comes up. A press on the HUD doesn't count,
    // and one that is cut short by a panel or by another window never gets to Released.
    private Press ReadPress()
    {
        if (leftClick.WasPressedThisFrame())
        {
            pressedInWorld = !PointerOverHUD && Time.frameCount != startFrame && TryGetPlacementPoint(out pressPoint);
            pressEnded = !leftClick.IsPressed();
            return pressedInWorld ? Press.Started : Press.None;
        }

        if (!pressedInWorld) return Press.None;
        if (leftClick.IsPressed()) return Press.Held;
        pressedInWorld = false;
        return pressEnded || leftClick.WasReleasedThisFrame() ? Press.Released : Press.None;
    }

    // Switching to another window cuts a press short. The button may come up over there, unseen.
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) pressedInWorld = false;
    }

    // Far enough from the pressed spot to mean it. In pixels, so a shaky click stays a click at every zoom,
    // but from the spot on the ground, so moving the camera counts as dragging too.
    private bool HasDragged() => Vector2.Distance(Camera.main.WorldToScreenPoint(pressPoint),
        Mouse.current.position.ReadValue()) > 12f * Screen.height / 1080f;

    private static Vector2Int GetCell(Vector3 point) => new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));

    private static bool RightClicked() => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;

    public void StartBuildPreview(BuildDefinition build)
    {
        StopAll();
        if (build == null) return;
        IsBuilding = true;
        current = build;
        startFrame = Time.frameCount;
    }

    // Click to place one, or press and drag for a row
    void UpdateBuilding()
    {
        Press press = ReadPress();
        if (RightClicked())
        {
            if (press == Press.None) { Finished?.Invoke(); return; }
            pressedInWorld = false;
            press = Press.None;
        }

        Vector2Int oldSize = current.GetSize(rotation);
        if (RotatePressed()) rotation = (rotation + 1) % 4;

        Vector2Int pull = Vector2Int.zero;
        rowTarget = null;
        if (press is Press.None or Press.Started)
        {
            if (PointerOverHUD || !TryGetHoveredOrigin(out rowStart, out Vector3 point))
            {
                HideRow();
                return;
            }
            FindRowSource(GetCell(point));
        }
        else
        {
            rowStart += (oldSize - current.GetSize(rotation)) / 2;   // turns around its middle
            if (HasDragged() && TryGetPlacementPoint(out Vector3 point)) pull = GetPull(point - pressPoint);
            if (pull != Vector2Int.zero && TryGetWired(rowStart + pull + current.GetSize(rotation) / 2, out Build end) &&
                end != rowSource) rowTarget = end;
        }

        ShowRow(pull, ChainHeld());
        if (press == Press.Released) PlaceRow(pull, ChainHeld());
    }

    // Rows only go along one axis, the one that was dragged furthest
    private static Vector2Int GetPull(Vector3 dragged) => Mathf.Abs(dragged.x) >= Mathf.Abs(dragged.z)
        ? new Vector2Int(Mathf.RoundToInt(dragged.x), 0)
        : new Vector2Int(0, Mathf.RoundToInt(dragged.z));

    private bool IsPole => current.Power.Role == PowerRole.Pole;
    private bool HasWires => current.Power.Points.Length > 0;

    private void FindRowSource(Vector2Int cell)
    {
        rowSource = TryGetWired(cell, out Build source) ? source : null;
        // Dragging away from one of the same kind carries on its row, so line up with it
        if (worldController.world.TryGetBuild(cell, out Build build) && build.Definition == current &&
            build.Size == current.GetSize(rotation) &&
            (IsPole || !worldController.CanPlace(current, rotation, rowStart))) rowStart = build.Position;
    }

    // Something in this cell that the pole in hand could be wired to
    private bool TryGetWired(Vector2Int cell, out Build build)
    {
        build = null;
        return IsPole && worldController.world.TryGetBuild(cell, out build) &&
            worldController.world.CheckWire(build, new Build(0, current, cell, rotation), out _, out _)
                is WireProblem.None or WireProblem.TooFar;
    }

    // What the first building of the row gets a wire to, if anything
    private Build GetRowLink(Vector2Int pull, bool chain)
    {
        if (rowSource != null && pull != Vector2Int.zero) return rowSource;
        if (lastPlaced != null && !worldController.world.BuildInstances.ContainsKey(lastPlaced.InstanceID)) lastPlaced = null;
        return chain && HasWires ? lastPlaced : null;
    }

    private void FillRow(Vector2Int pull)
    {
        row.Clear();
        int axis = pull.x != 0 ? 0 : 1, cells = Mathf.Abs(pull[axis]);
        int size = current.GetSize(rotation)[axis];
        Vector2Int direction = new(Math.Sign(pull.x), Math.Sign(pull.y));

        if (IsPole && cells > 0)
        {
            FillPoles(direction, cells, size);
            if (row.Count > 0 || rowTarget != null) return;
        }

        // The next one shows up once the cursor is over half of it
        int count = IsPole ? 1 : Mathf.Min(1 + (cells + size / 2) / size, MaxRow);
        for (int i = 0; i < count; i++) row.Add(rowStart + direction * (size * i));
    }

    // As far apart as their wires allow, and the last one at the cursor. A pole that would stand
    // in something moves back towards the one before. Stops as soon as a wire can reach the target.
    private void FillPoles(Vector2Int direction, int cells, int size)
    {
        int step = Mathf.Max(size, Mathf.FloorToInt(current.Power.Range - 0.01f));
        Build previous = rowSource;
        if (previous == null)
        {
            row.Add(rowStart);
            previous = new Build(0, current, rowStart, rotation);
        }

        for (int last = 0; row.Count < MaxRow;)
        {
            if (rowTarget != null && CanWire(previous, rowTarget)) break;

            // Close to the last one another pole adds nothing
            int left = cells - last;
            if (left < (row.Count == 0 ? size : Mathf.Max(size, step / 4))) break;

            int furthest = last + Mathf.Min(step, left), next = furthest;
            while (next >= last + size && !Fits(next)) next--;
            if (next < last + size) next = furthest;   // no room at all, so show where it is blocked

            row.Add(rowStart + direction * next);
            previous = new Build(0, current, rowStart + direction * next, rotation);
            last = next;
        }

        bool Fits(int distance)
        {
            Vector2Int origin = rowStart + direction * distance;
            return worldController.CanPlace(current, rotation, origin) &&
                CanWire(previous, new Build(0, current, origin, rotation));
        }
    }

    private bool CanWire(Build a, Build b) => worldController.world.CheckWire(a, b, out _, out _) == WireProblem.None;

    // Works out the preview, but only when something about it changed
    private void ShowRow(Vector2Int pull, bool chain)
    {
        var key = (rowStart, pull, rotation, chain, rowSource?.InstanceID ?? 0,
            rowTarget?.InstanceID ?? 0, worldController.world.Revision);
        if (shownRow != key)
        {
            shownRow = key;
            FillRow(pull);
            UpdateRowPreview(pull, chain);
        }
        Blueprint.ShowGuides(rowGuides);
    }

    private void UpdateRowPreview(Vector2Int pull, bool chain)
    {
        rowGhosts.Clear();
        rowGuides.Clear();
        rowStrands.Clear();
        Build previous = GetRowLink(pull, chain), last = null;
        Voltage voltage = Voltage.Low;
        WireProblem problem = WireProblem.None;
        int blocked = 0;

        foreach (Vector2Int origin in row)
        {
            bool fits = worldController.CanPlace(current, rotation, origin);
            GameObject prefab = current.Prefab;
            rowGhosts.Add(new Ghost(prefab, worldController.GetBuildPose(current, rotation, origin),
                prefab.transform.localScale, fits));
            rowGuides.Add(new BuildGuide(current, rotation, origin));
            if (!fits) blocked++;
            if (!HasWires) continue;

            last = new Build(0, current, origin, rotation);
            if (!fits) continue;
            if (previous != null) problem = AddStrands(previous, last);
            previous = IsPole || chain ? last : null;
        }
        if (rowTarget != null && previous != null && CanWire(previous, rowTarget)) AddStrands(previous, rowTarget);

        PP.ShowGhosts(rowGhosts);
        PP.ShowWire(rowStrands, WireModels.GetRadius(voltage), row.Count > 1 || problem == WireProblem.None);
        if (IsPole && last != null) PP.ShowReach(GetAnyWirePoint(last), current.Power.Range);
        else PP.ShowReach(Vector3.zero, 0f);
        Hint = DescribeRow(pull, chain, blocked, problem);

        WireProblem AddStrands(Build a, Build b)
        {
            WireProblem found = worldController.world.CheckWire(a, b, out Voltage atA, out Voltage atB);
            // A single one also shows the wire that is too long
            if (found != WireProblem.None && (found != WireProblem.TooFar || row.Count != 1)) return found;
            rowStrands.AddRange(Wire.GetStrands(a.GetWirePoints(atA), b.GetWirePoints(atB)));
            voltage = (Voltage)Mathf.Max((int)atA, (int)atB);
            return found;
        }
    }

    private string DescribeRow(Vector2Int pull, bool chain, int blocked, WireProblem problem)
    {
        bool dragged = row.Count > 1 || (pull != Vector2Int.zero && (rowSource != null || rowTarget != null));
        if (row.Count == 0) return "Let go to hang a wire between them, no poles needed";
        if (dragged)
        {
            int fitting = row.Count - blocked;
            string text = !IsPole ? $"{fitting} in a row" : fitting == 1 ? "1 pole" : $"{fitting} poles";
            if (row.Count == MaxRow) text += ", the most at once";
            if (blocked > 0) text += blocked == 1 ? ", 1 doesn't fit" : $", {blocked} don't fit";
            if (HasWires && !IsPole && !chain) text += ", Shift to wire them together";
            return text + ", right click to cancel";
        }

        if (rowSource != null) return $"Hold and drag to run poles from the {rowSource.Definition.Title}";
        if (blocked > 0) return "Something is in the way";
        if (chain && lastPlaced != null && HasWires)
            return problem == WireProblem.TooFar
                ? $"Too far for a wire to the last one, it can be {current.Power.Range:0} m"
                : "Click to place it with a wire to the last one";
        if (!IsPole) return "R to rotate, hold and drag to build a row";
        return lastPlaced == null ? "Click to place, hold and drag for a line of poles"
            : "Hold and drag for a line, or Shift+click to wire it to the last one";
    }

    private void PlaceRow(Vector2Int pull, bool chain)
    {
        Build previous = GetRowLink(pull, chain);
        bool fits = row.Count == 0;   // then it is only a wire
        foreach (Vector2Int origin in row)
        {
            if (!worldController.TryPlace(current, rotation, origin, out Build placed)) continue;
            fits = true;
            if (previous != null) worldController.TryConnect(previous, placed);
            previous = IsPole || chain ? placed : null;
            lastPlaced = placed;
        }
        if (rowTarget != null && previous != null) worldController.TryConnect(previous, rowTarget);
        if (!fits) worldController.Effects.Refuse();
    }

    private void HideRow()
    {
        if (shownRow == null) return;
        shownRow = null;
        PP.Hide();
        Blueprint.ShowGuides(null);
    }

    // Leaves build mode
    public void StopBuildPreview()
    {
        IsBuilding = pressedInWorld = false;
        current = null;
        rowSource = rowTarget = lastPlaced = null;
        shownRow = null;
        if (PP) PP.Hide();
    }
}
