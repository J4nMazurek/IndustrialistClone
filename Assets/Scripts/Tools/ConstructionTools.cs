using System;
using UnityEngine;

// Decides which construction tool is active, and is what the HUD talks to.
// Sits on "Construction tools" in the Hierarchy, with the tools as components next to it.
public class ConstructionTools : MonoBehaviour
{
    [Header("Shared by all tools")]
    [SerializeField] private WorldController worldController;
    [SerializeField] private ToolPointer pointer;
    [SerializeField] private PlacementPreview preview;
    [SerializeField] private PlacementEffects effects;
    [SerializeField] private XRayView xray;

    [Header("The tools")]
    [SerializeField] private BuildTool buildTool;
    [SerializeField] private WireTool wireTool;
    [SerializeField] private PipeTool pipeTool;
    [SerializeField] private DeleteTool deleteTool;
    [SerializeField] private CopyTool copyTool;
    [SerializeField] private DataTool dataTool;

    [Header("First person")]
    [Tooltip("How far away you can read what is inside a machine or pipe, and use the interact key on it, in metres.")]
    [SerializeField, Min(0f)] private float inspectDistance = 12f;

    // A tool is done, like after a right click with nothing left to cancel. The HUD then leaves the mode.
    public event Action Finished;

    public ConstructionTool ActiveTool { get; private set; }   // null = none

    public string Hint => ActiveTool != null ? ActiveTool.Hint : "";
    public long Cost => ActiveTool != null ? ActiveTool.Cost : 0;

    public WorldController WorldController => worldController;
    public World World => worldController.World;
    public BuildRegistry Registry => worldController.Registry;
    public ToolPointer Pointer => pointer;
    public PlacementPreview Preview => preview;
    public PlacementEffects Effects => effects;
    public XRayView XRay => xray;

    public DataTool DataTool => dataTool;
    public BuildTool BuildTool => buildTool;

    public bool HasCopy => copyTool.HasCopy;
    public bool CanUndo => worldController.History.CanUndo;
    public bool CanRedo => worldController.History.CanRedo;

    // Set by the HUD, so clicking a button doesn't also place a pipe behind it
    public bool IsPointerOverHUD
    {
        get => pointer.IsOverHUD;
        set => pointer.IsOverHUD = value;
    }

    // Set by the HUD while a panel is open. The tool stays as it is and carries on afterwards.
    public bool IsPaused
    {
        get => isPaused;
        set
        {
            if (isPaused == value) return;
            isPaused = value;
            pointer.IgnoreClicksThisFrame();   // the click that closed the panel isn't for the tool
            pointer.DropPress();
        }
    }
    private bool isPaused;

    private void Update()
    {
        if (!isPaused && ActiveTool != null) ActiveTool.UpdateTool();
    }

    // None, and Build without a building, stop everything
    public void StartMode(ConstructionMode mode, BuildDefinition building = null)
    {
        StopActiveTool();
        ActiveTool = PrepareTool(mode, building);
        if (ActiveTool == null) return;
        xray.Focus = ActiveTool.Focus;
        ActiveTool.StartTool();
    }

    private void StopActiveTool()
    {
        if (ActiveTool == null) return;
        ActiveTool.StopTool();
        ActiveTool = null;
        xray.Focus = XRayFocus.All;
    }

    private ConstructionTool PrepareTool(ConstructionMode mode, BuildDefinition building)
    {
        switch (mode)
        {
            case ConstructionMode.Build:
                buildTool.Building = building;
                return building != null ? buildTool : null;
            case ConstructionMode.Wiring:
                return wireTool;
            case ConstructionMode.Piping:
                return pipeTool;
            case ConstructionMode.Delete:
                return deleteTool;
            case ConstructionMode.Data:
                return dataTool;
            case ConstructionMode.Copy:
            case ConstructionMode.Paste:
            case ConstructionMode.Move:
                copyTool.Mode = mode;
                return copyTool;
            default:
                return null;
        }
    }

    public void SetPipe(ResourceKind kind, int tier)
    {
        pipeTool.SetPipe(kind, tier);
        buildTool.SetPipe(kind, tier);
    }

    // Only for the tools. The HUD stops the tool right away, so return after calling it.
    public void Finish() => Finished?.Invoke();

    // Both return what happened, for the HUD. Null if there was nothing to do.
    public string Undo()
    {
        // Something half done is the last thing the player did, so only that goes
        bool isBusy = ActiveTool != null && ActiveTool.IsBusy;
        if (!isBusy && !CanUndo) return null;
        RestartActiveTool();
        return isBusy ? "Cancelled what you were doing" : worldController.Undo();
    }

    public string Redo()
    {
        if (!CanRedo) return null;
        RestartActiveTool();
        return worldController.Redo();
    }

    // The tools remember buildings and models that may be gone after undoing. What is in hand stays.
    private void RestartActiveTool()
    {
        if (ActiveTool != null) ActiveTool.RestartTool();
    }

    // The building with a port in the cell under the cursor, which is where a pipe to it goes. Null = none.
    public Build FindPortAtCursor()
    {
        if (pointer.IsOverHUD || !pointer.TryGetGroundPoint(out Vector3 point)) return null;
        Vector2Int cell = new(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!World.TryGetBuild(cell + side.Offset(), out Build build)) continue;
            for (int i = 0; i < build.Nodes.Length; i++)
                if (build.GetPipeCell(i) == cell) return build;
        }
        return null;
    }

    // Under the cursor, or straight ahead in first person
    public bool TryGetPointedAt(out Build build, out Pipe pipe) =>
        pointer.TryGetPointedAt(inspectDistance, out build, out pipe);
}
