using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The tools of construction mode. Each tool has its own file, BuildingSystemController.Wiring.cs and so on.
// This one has what they share.
public partial class BuildingSystemController : MonoBehaviour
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

    [Tooltip("How far away you can turn a hand crank.")]
    [SerializeField] private float crankDistance = 4f;

    private InputAction leftClick, rotateBuild, chainPipes, interact;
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

    private Build wireStart;     // null = nothing picked yet
    private bool wireChained;    // it was the end of the wire before, because shift is held

    public bool IsBuilding { get; private set; }
    public bool IsDeleting { get; private set; }
    public bool IsPiping  {get; private set; }
    public bool IsWiring  {get; private set; }
    public bool IsCopying { get; private set; }

    // For the HUD: what a click does with the current tool, or why it can't. Every tool keeps this up to date.
    public string Hint { get; private set; } = "";

    // A tool raises this when the player is done with it, like a right click with nothing left to cancel.
    // The HUD then leaves the mode, so return right after raising it.
    public event Action Finished;

    // The x-ray look of construction mode. The tools use it to light up nodes.
    public BlueprintView Blueprint { get; private set; }

    // Set by the HUD, so clicking a button doesn't also place a pipe behind it
    public bool PointerOverHUD { get; set; }

    public BuildRegistry Registry => worldController.buildRegistry;
    public Weather Weather => worldController.world.Weather;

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
        interact = playerInput.actions.FindAction("Player/Interact");
        Blueprint = new BlueprintView(worldController);
    }

    void OnDestroy() => Blueprint?.Dispose();

    void Update()
    {
        Blueprint.Update(CameraController.IsTopDown, Focus);
        worldController.Effects.InXRay = CameraController.IsTopDown && Blueprint.IsEnabled;
        if (paused) return;
        if (IsDeleting) UpdateDelete();
        if (IsBuilding) UpdateBuilding();
        if (IsPiping) UpdatePiping();
        if (IsWiring) UpdateWiring();
        if (IsCopying) UpdateCopying();
        if (!CameraController.IsTopDown) UpdateCrank();
    }

    // Holding the interact key turns the hand crank straight ahead
    private void UpdateCrank()
    {
        if (interact == null || !interact.IsPressed() ||
            !TryGetPointedAt(out Build build, out _, crankDistance) || build == null) return;
        PowerDefinition power = build.Definition.Power;
        if (power.Role == PowerRole.Generator && power.Source == PowerSource.Hand) build.Crank();
    }

    //Stops any oncurring actions
    public void StopAll()
    {
        if(IsDeleting) StopDeleting();
        if(IsBuilding) StopBuildPreview();
        if(IsPiping) StopPiping();
        if(IsWiring) StopWiring();
        if(IsCopying) StopCopying();
        Hint = "";
        Blueprint?.ShowGuides(null);
        Blueprint?.LightUp(null);
    }

    // What the x-ray look should bring out
    private BlueprintFocus Focus => IsWiring ? BlueprintFocus.Power : IsPiping ? BlueprintFocus.Pipes : BlueprintFocus.All;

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
    public bool TryGetPointedAt(out Build build, out Pipe pipe) => TryGetPointedAt(out build, out pipe, inspectDistance);

    private bool TryGetPointedAt(out Build build, out Pipe pipe, float maxDistance)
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
            if (!Physics.Raycast(eye.position, eye.forward, out hit, maxDistance)) return false;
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
