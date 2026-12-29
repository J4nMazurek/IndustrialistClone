using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Copying a piece of the factory and pasting it, or moving it.
// First something is selected with a box or a click, then the copy hangs on the cursor.
public partial class BuildingSystemController
{
    private BuildCopy copied;       // stays when the tool stops, so it can be pasted again later
    private bool holdsCopy;         // the copy hangs on the cursor
    private bool isMoving;          // the originals go away when the copy is placed
    private bool cameToPaste;       // nothing was selected, so there is no step to go back to
    private string copyResult;      // what the last move did, until the next selection

    // Selecting
    private readonly List<Build> selectedBuilds = new();   // while moving, these are the originals
    private readonly List<Pipe> selectedPipes = new();
    private readonly HashSet<int> selectedIDs = new();
    private readonly List<GameObject> selectedModels = new();
    private Vector2Int boxStart, boxEnd;
    private (Vector2Int start, Vector2Int end, int pointedID, int revision)? shownSelection;

    // Pasting
    private readonly PastePlan pastePlan = new();
    private readonly List<Ghost> pasteGhosts = new();
    private readonly List<BuildGuide> pasteGuides = new();
    private readonly List<(Vector3 from, Vector3 to)> pasteStrands = new();
    private (Vector2Int origin, BuildCopy copy, int revision)? shownPaste;
    private (Vector2Int origin, BuildCopy copy)? lastPaste;   // nothing hangs on the cursor until it moves on

    public bool HasCopy => copied != null;

    public void StartCopying() => StartCopyTool(false, false);

    // The same tool, but the originals are removed when the copy is placed
    public void StartMoving() => StartCopyTool(true, false);

    // Straight to pasting the last copy, or to selecting something if there is none
    public void StartPasting() => StartCopyTool(false, HasCopy);

    private void StartCopyTool(bool move, bool paste)
    {
        StopAll();
        IsCopying = true;
        isMoving = move;
        cameToPaste = paste;
        copyResult = null;
        startFrame = Time.frameCount;
        if (paste) HoldCopy();
        else StartSelecting();
    }

    private void UpdateCopying()
    {
        if (holdsCopy) UpdatePasting();
        else UpdateSelecting();
    }

    public void StopCopying()
    {
        IsCopying = holdsCopy = isMoving = pressedInWorld = false;
        ForgetSelection();
        if (PP) PP.Hide();
    }

    // ---- Selecting ----

    private void StartSelecting()
    {
        holdsCopy = pressedInWorld = false;
        ForgetSelection();
        PP.Hide();
        Blueprint?.ShowGuides(null);
    }

    private void ForgetSelection()
    {
        selectedBuilds.Clear();
        selectedPipes.Clear();
        selectedIDs.Clear();
        selectedModels.Clear();
        shownSelection = null;
        shownPaste = null;
        lastPaste = null;
    }

    private void UpdateSelecting()
    {
        if (RightClicked())
        {
            if (!pressedInWorld) { Finished?.Invoke(); return; }
            pressedInWorld = false;   // only drops the box
        }

        if (TryGetPlacementPoint(out Vector3 point))
            boxEnd = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
        if (leftClick.WasPressedThisFrame() && !PointerOverHUD && Time.frameCount != startFrame)
        {
            pressedInWorld = true;
            boxStart = boxEnd;
            pressTime = Time.unscaledTime;
            copyResult = null;
            shownSelection = null;   // for the hint
        }

        // Staying in one cell is a click, and picks what the cursor is on. So is a quick one that slips into the
        // next cell. A box may end over the HUD. Opening a panel resets pressedInWorld, which drops the box.
        CellBox? box = pressedInWorld && boxStart != boxEnd ? new CellBox(boxStart, boxEnd) : null;
        if (box != null && box.Value.Size.x <= 2 && box.Value.Size.y <= 2 &&
            Time.unscaledTime - pressTime < clickTime) box = null;
        int pointedID = 0;
        if (box == null && !PointerOverHUD && TryGetHit(out RaycastHit hit) &&
            worldController.TryGetBuild(hit, out int instanceID, out _)) pointedID = instanceID;
        ShowSelection(box, pointedID);

        if (!pressedInWorld || leftClick.IsPressed()) return;
        pressedInWorld = false;
        if (selectedIDs.Count == 0) return;
        copied = new BuildCopy(worldController.world, selectedBuilds, selectedPipes);
        HoldCopy();
    }

    private void ShowSelection(CellBox? box, int pointedID)
    {
        World world = worldController.world;
        var key = (box?.Min ?? default, box?.Max ?? default, pointedID, world.Revision);
        if (shownSelection == key) return;
        shownSelection = key;

        selectedBuilds.Clear();
        selectedPipes.Clear();
        if (box != null) box.Value.Collect(world, selectedBuilds, selectedPipes);
        else if (world.BuildInstances.TryGetValue(pointedID, out Build build)) selectedBuilds.Add(build);
        else if (world.Pipes.TryGetValue(pointedID, out Pipe pipe)) selectedPipes.Add(pipe);

        selectedIDs.Clear();
        selectedModels.Clear();
        foreach (Build build in selectedBuilds) Add(build.InstanceID);
        foreach (Pipe pipe in selectedPipes) Add(pipe.InstanceID);
        PP.HighlightAll(selectedModels, true);
        PP.ShowBox(box);
        Hint = DescribeSelection(box != null);

        void Add(int id)
        {
            selectedIDs.Add(id);
            if (worldController.TryGetModel(id, out GameObject model)) selectedModels.Add(model);
        }
    }

    private string DescribeSelection(bool isBox)
    {
        if (isBox && selectedIDs.Count == 0) return "Nothing in this box yet";
        if (isBox)
        {
            string text = selectedBuilds.Count > 0 ? Count(selectedBuilds.Count, "building") : "";
            if (selectedPipes.Count > 0) text += (text.Length > 0 ? " and " : "") + Count(selectedPipes.Count, "pipe");
            return text + (isMoving ? ", let go to pick them up" : ", let go to copy");
        }
        if (selectedIDs.Count > 0)
            return isMoving ? "Click to pick this up, or drag a box over more" : "Click to copy this, or drag a box over more";
        return copyResult ?? (isMoving
            ? "Click something or drag a box to pick it up and move it"
            : "Click something or drag a box to copy it. Ctrl X moves things instead");
    }

    // ---- Pasting ----

    private void HoldCopy()
    {
        holdsCopy = true;
        pressedInWorld = false;
        shownPaste = null;
        lastPaste = null;
        PP.Hide();
    }

    private void UpdatePasting()
    {
        if (RightClicked())
        {
            if (cameToPaste) Finished?.Invoke();
            else StartSelecting();
            return;
        }
        if (RotatePressed()) copied = copied.Rotate();
        if (leftClick.WasPressedThisFrame()) pressedInWorld = !PointerOverHUD && Time.frameCount != startFrame;
        if (!TryGetPlacementPoint(out Vector3 point)) return;

        Vector2Int origin = new(
            Mathf.FloorToInt(point.x - copied.Size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(point.z - copied.Size.y * 0.5f + 0.5f));
        ShowPaste(origin);

        if (!pressedInWorld || !leftClick.WasReleasedThisFrame()) return;
        pressedInWorld = false;
        if (PointerOverHUD || lastPaste != null) return;
        if (!pastePlan.Fits)
        {
            worldController.Effects.Refuse();
            return;
        }

        if (IsOldPlace(origin)) StartSelecting();
        else if (isMoving) Move(origin);
        else
        {
            Paste(origin);
            // Otherwise the new buildings are covered by a red copy of themselves right away
            lastPaste = (origin, copied);
            shownPaste = null;
            PP.Hide();
            Blueprint.ShowGuides(null);
            Hint = "Pasted. Move the cursor to paste another one";
        }
    }

    // Putting something back where it was shouldn't empty it
    private bool IsOldPlace(Vector2Int origin) => isMoving && copied.Turns == 0 && origin == copied.Origin;

    private void ShowPaste(Vector2Int origin)
    {
        if (lastPaste == (origin, copied)) return;
        lastPaste = null;
        World world = worldController.world;
        var key = (origin, copied, world.Revision);
        if (shownPaste == key) return;
        shownPaste = key;

        copied.Plan(world, origin, isMoving ? selectedIDs : null, pastePlan);
        pasteGhosts.Clear();
        pasteGuides.Clear();
        for (int i = 0; i < copied.Builds.Count; i++)
        {
            BuildCopy.CopiedBuild build = copied.Builds[i];
            Vector2Int position = origin + build.Position;
            pasteGhosts.Add(new Ghost(build.Definition.Prefab,
                worldController.GetBuildPose(build.Definition, build.Rotation, position),
                build.Definition.Prefab.transform.localScale, pastePlan.Builds[i]));
            pasteGuides.Add(new BuildGuide(build.Definition, build.Rotation, position));
        }
        for (int i = 0; i < copied.Pipes.Count; i++)
        {
            BuildCopy.CopiedPipe pipe = copied.Pipes[i];
            Vector2Int cell = origin + pipe.Position;
            if (!pastePlan.Cells.TryGetValue(cell, out PlannedPipe planned))
                planned = new PlannedPipe(pipe.Definition, pipe.Connections);
            PipePiece piece = planned.Definition.GetPiece(planned.Connections,
                pipe.Ports | world.GetPortSides(cell, planned.Definition.Kind),
                world.GetThinnerSides(cell, planned.Definition, planned.Connections, pastePlan.Cells));
            pasteGhosts.Add(new Ghost(piece.Model, piece.GetPose(cell), piece.Scale, pastePlan.Pipes[i]));
        }
        PP.ShowGhosts(pasteGhosts);
        Blueprint.ShowGuides(pasteGuides);

        // Only when it fits, because the wires can't be partly red
        copied.GetStrands(origin, pasteStrands);
        PP.ShowWire(pastePlan.Fits ? pasteStrands : null, WireModels.GetRadius(Voltage.Low), true);
        Hint = DescribePaste(origin);
    }

    private string DescribePaste(Vector2Int origin)
    {
        string cancel = cameToPaste ? "right click to stop" : "right click to select something else";
        if (!pastePlan.Fits) return $"The red parts don't fit here. R to rotate, {cancel}";
        if (IsOldPlace(origin)) return "Click to leave it where it was";
        return $"Click to {(isMoving ? "move it here" : "paste")}, R to rotate, {cancel}";
    }

    // Only if pastePlan fits. Returns the new buildings, in the order of the copy.
    private Build[] Paste(Vector2Int origin)
    {
        Build[] placed = new Build[copied.Builds.Count];
        for (int i = 0; i < placed.Length; i++)
        {
            BuildCopy.CopiedBuild build = copied.Builds[i];
            worldController.TryPlace(build.Definition, build.Rotation, origin + build.Position, out placed[i]);
        }
        if (pastePlan.Cells.Count > 0) worldController.PlacePipes(pastePlan.Cells);
        for (int i = 0; i < copied.WireCount; i++)
        {
            (int a, int b) = copied.GetWire(i);
            worldController.TryConnect(placed[a], placed[b]);
        }
        return placed;
    }

    // Keeps the charge and the wires to the rest of the factory. What was in the machines and pipes is lost,
    // the same as when they are deleted.
    private void Move(Vector2Int origin)
    {
        List<(int index, Build other)> outside = new();
        for (int i = 0; i < selectedBuilds.Count; i++)
            foreach (Wire wire in selectedBuilds[i].Wires)
            {
                Build other = wire.GetOther(selectedBuilds[i]);
                if (!selectedIDs.Contains(other.InstanceID)) outside.Add((i, other));
            }

        foreach (int id in selectedIDs) worldController.Remove(id);
        copied.Plan(worldController.world, origin, null, pastePlan);   // the pipes around it have changed
        Build[] placed = Paste(origin);

        for (int i = 0; i < placed.Length; i++) placed[i].Stored = selectedBuilds[i].Stored;
        int tooShort = 0;
        foreach ((int index, Build other) in outside)
            if (!worldController.TryConnect(placed[index], other)) tooShort++;

        copyResult = tooShort == 0 ? "Moved. Click or drag a box to move something else"
            : $"Moved, but {Count(tooShort, "wire")} couldn't reach that far and came off";
        StartSelecting();
    }
}
