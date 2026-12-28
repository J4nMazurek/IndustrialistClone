using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class BuildingSystemController : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private WorldController worldController;
    [SerializeField] private PlacementPreview PP;
    [Tooltip("Slides the preview next to a building instead of overlapping it, as long as the cursor is on free ground.")]
    [SerializeField] private bool slideBesideBuildings = true;
    [Tooltip("Letting go of the mouse sooner than this counts as a click instead of drawing a pipe.")]
    [SerializeField] private float clickTime = 0.2f;
    [Tooltip("While drawing a pipe over a machine, only ports this close to the cursor are used.")]
    [SerializeField] private float portSnapDistance = 1.5f;
    [Tooltip("How far away you can read what is inside a machine or pipe in first person.")]
    [SerializeField] private float inspectDistance = 12f;

    private InputAction leftClick, rotateBuild, chainPipes;
    private BuildDefinition current;   // null = not building
    private int rotation;
    private int startFrame = -1;

    private ResourceKind pipeKind = ResourceKind.Item;
    private int pipeTier = 1;
    private bool flipRoute;                              // which way an automatic corner bends
    private readonly List<Vector2Int> pipePath = new();  // the start, plus what was drawn or led through checkpoints
    private bool isDrawing, hasDrawn, pressedInWorld;    // isDrawing = button still held since the start
    private float pressTime;

    // The line in the preview, and the cells it would change
    private readonly List<Vector2Int> line = new();
    private readonly Dictionary<Vector2Int, PlannedPipe> linePlan = new();
    private readonly List<(Vector2Int cell, PipePiece piece)> linePieces = new();
    private ResourceKind lineKind;
    private (Vector2Int start, Vector2Int end, bool flip)? shownLine;
    private bool shownLineValid;

    public bool IsBuilding { get; private set; }
    public bool IsDeleting { get; private set; }
    public bool IsPiping  {get; private set; }
    public bool IsWiring  {get; private set; }

    // Set by the HUD, so clicking a button doesn't also place a pipe behind it
    public bool PointerOverHUD { get; set; }

    public BuildRegistry Registry => worldController.buildRegistry;

    // Set by the HUD while a panel is open. The tool stays as it is and carries on afterwards.
    public bool Paused
    {
        get => paused;
        set
        {
            if (paused == value) return;
            paused = value;
            startFrame = Time.frameCount;   // the click that closed the panel isn't for the tool
            pressedInWorld = false;
        }
    }
    private bool paused;

    void Start()
    {
        leftClick = playerInput.actions.FindAction("Construction/PlaceBuild", true);
        rotateBuild = playerInput.actions.FindAction("Construction/Rotate"); // optional, falls back to R
        chainPipes = playerInput.actions.FindAction("Construction/ChainPipes"); // optional, falls back to Shift
    }

    void Update()
    {
        if (paused) return;
        if (IsDeleting) UpdateDelete();
        if (IsBuilding) UpdateBuilding();
        if (IsPiping) UpdatePiping();
        if (IsWiring) UpdateWiring(); 
    }

    private void UpdateDelete()
    {
        GameObject model = null;
        int instanceID = 0;
        bool hasTarget = TryGetHit(out RaycastHit hit) &&
            worldController.TryGetBuild(hit, out instanceID, out model);
        PP.Highlight(model);

        // Ignore the click that pressed the delete button.
        if (!hasTarget || Time.frameCount == startFrame || !leftClick.WasReleasedThisFrame()) return;

        PP.Hide();
        worldController.Remove(instanceID);
    }

    public void StartDeleting()
    {
        StopAll();
        IsDeleting = true;
        startFrame = Time.frameCount;
    }
    
    public void StopDeleting()
    {
        IsDeleting = false;
        if (PP) PP.Hide();
    }

    public void StartBuildPreview(BuildDefinition build)
    {
        StopAll();
        if (build == null) { StopBuildPreview(); return; }
        IsBuilding = true;
        current = build;
        startFrame = Time.frameCount;
        PP.Show(build);
    }

    void UpdateBuilding()
    {
        if (RotatePressed()) rotation = (rotation + 1) % 4;

        bool hasCell = TryGetHoveredOrigin(out Vector2Int origin, out _);
        if (hasCell)
            PP.UpdatePreview(worldController.GetBuildPose(current, rotation, origin),
                worldController.CanPlace(current, rotation, origin));

        // Ignore the click that selected the building in the menu.
        if (Time.frameCount == startFrame || !leftClick.WasReleasedThisFrame()) return;

        if (!hasCell || !worldController.TryPlace(current, rotation, origin, out _))
            Debug.Log("Couldn't place " + current.DisplayName);
    }

    // Leaves build mode
    public void StopBuildPreview()
    {
        IsBuilding = false;
        current = null;
        if (PP) PP.Hide();
    }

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
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) CancelLine();
        if (RotatePressed()) flipRoute = !flipRoute;

        bool hasCell = TryGetPipeCell(out Vector2Int cell, out bool usable);
        bool pressed = leftClick.WasPressedThisFrame() && !PointerOverHUD;
        bool released = isDrawing ? !leftClick.IsPressed() : leftClick.WasReleasedThisFrame();
        if (leftClick.WasPressedThisFrame()) pressedInWorld = pressed;

        if (pipePath.Count == 0)
        {
            if (!hasCell || PointerOverHUD) { HideLine(); return; }

            FindLine(cell, cell);
            // Without a way out there is no line to start. The cell can still close a gap on its own.
            bool boxedIn = usable && worldController.world.IsBoxedIn(cell, GetPipe(lineKind));
            if (boxedIn) usable = ConnectsAlone(cell);
            ShowLine(cell, cell, usable);

            if (pressed && usable && boxedIn) PlaceLine(shownLineValid);
            else if (pressed && usable)
            {
                pipePath.Add(cell);
                isDrawing = true;
                pressTime = Time.unscaledTime;
            }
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
            linePieces.Add((cell, shown.GetPiece(connections, world.GetPortSides(cell, shown.Kind))));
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
            Debug.Log("Couldn't place pipes");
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

    public void StartWiring()
    {
        StopAll();
    }

    void UpdateWiring()
    {
        
    }

    public void StopWiring()
    {
        IsWiring = false;
    }

    //Stops any oncurring actions
    public void StopAll()
    {
        if(IsDeleting) StopDeleting();
        if(IsBuilding) StopBuildPreview();
        if(IsPiping) StopPiping();
    }

    private bool ChainHeld() => chainPipes != null
        ? chainPipes.IsPressed()
        : Keyboard.current != null && Keyboard.current.shiftKey.isPressed;

    private bool RotatePressed() => rotateBuild != null
        ? rotateBuild.WasPressedThisFrame()
        : Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;

    // Bottom-left cell of the footprint, chosen so the footprint is centred on the cursor.
    private bool TryGetHoveredOrigin(out Vector2Int origin, out Vector3 hitPosition)
    {
        origin = Vector2Int.zero;
        hitPosition = Vector3.zero;
        if (!TryGetPlacementPoint(out hitPosition)) return false;

        Vector2Int size = current.GetSize(rotation);
        origin = new Vector2Int(
            Mathf.FloorToInt(hitPosition.x - size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(hitPosition.z - size.y * 0.5f + 0.5f));

        if (slideBesideBuildings)
            origin = SlideToFreeOrigin(origin, size, hitPosition);
        return true;
    }

    // Closest free spot that still covers the cursor's cell. Returns the same origin if there is none.
    private Vector2Int SlideToFreeOrigin(Vector2Int origin, Vector2Int size, Vector3 cursor)
    {
        if (worldController.CanPlace(current, rotation, origin)) return origin;

        Vector2Int best = origin;
        float bestDistance = float.MaxValue;
        // Half the footprint is enough to clear a neighbour when the cursor is on free ground.
        Vector2Int range = size / 2;

        for (int x = -range.x; x <= range.x; x++)
            for (int y = -range.y; y <= range.y; y++)
            {
                Vector2Int candidate = origin + new Vector2Int(x, y);
                Vector2 offset = candidate + (Vector2)size * 0.5f - new Vector2(cursor.x, cursor.z);
                if (offset.sqrMagnitude >= bestDistance ||
                    !worldController.CanPlace(current, rotation, candidate)) continue;
                best = candidate;
                bestDistance = offset.sqrMagnitude;
            }

        return best;
    }

    // Construction only works from the top-down view (see GameHUD.Change). There the cursor points at
    // the ground, straight through any building in between.
    private static bool TryGetPlacementPoint(out Vector3 point)
    {
        point = Vector3.zero;
        if (!TryGetCursorRay(out Ray ray) ||
            !new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance);
        return true;
    }

    private static bool TryGetHit(out RaycastHit hit)
    {
        hit = default;
        return TryGetCursorRay(out Ray ray) && Physics.Raycast(ray, out hit, Mathf.Infinity);
    }

    private static bool TryGetCursorRay(out Ray ray)
    {
        ray = default;
        if (Mouse.current == null || Camera.main == null) return false;

        ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        return true;
    }

    // For the HUD: what the cursor points at, or what is straight ahead in first person
    public bool TryGetPointedAt(out Build build, out Pipe pipe)
    {
        build = null;
        pipe = null;
        RaycastHit hit;
        if (CameraController.IsTopDown)
        {
            if (PointerOverHUD || !TryGetHit(out hit)) return false;
        }
        else
        {
            if (Camera.main == null) return false;
            Transform eye = Camera.main.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out hit, inspectDistance)) return false;
        }

        if (!worldController.TryGetBuild(hit, out int instanceID, out _)) return false;
        return worldController.world.BuildInstances.TryGetValue(instanceID, out build) ||
            worldController.world.Pipes.TryGetValue(instanceID, out pipe);
    }

    void OnDrawGizmos()
    {
        if(IsBuilding && TryGetHoveredOrigin(out Vector2Int origin, out Vector3 pos)) 
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(new Vector3(origin.x,0,origin.y),0.1f);
            Gizmos.color = Color.blue;
            Gizmos.DrawSphere(pos, 0.05f);
            Gizmos.DrawLine(Camera.main.transform.position+Camera.main.transform.right,pos);
        }  
    }
}
