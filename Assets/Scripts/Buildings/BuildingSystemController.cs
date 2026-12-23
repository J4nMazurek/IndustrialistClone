using UnityEngine;
using UnityEngine.InputSystem;

public class BuildingSystemController : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private WorldController worldController;
    [SerializeField] private PlacementPreview PP;
    [SerializeField] private float maxBuildDistance = 100f;

    private InputAction placeBuild, rotateBuild;
    private BuildDefinition current;   // null = not building
    private int rotation;
    private int startFrame = -1;

    public bool IsBuilding => current != null;

    void Start()
    {
        placeBuild = playerInput.actions.FindAction("Construction/PlaceBuild", true);
        rotateBuild = playerInput.actions.FindAction("Construction/Rotate"); // optional, falls back to R
    }

    void Update()
    {
        if (!IsBuilding) return;

        if (RotatePressed()) rotation = (rotation + 1) % 4;

        bool hasCell = TryGetHoveredOrigin(out Vector2Int origin);
        if (hasCell)
            PP.UpdatePreview(worldController.GetBuildPose(current, rotation, origin),
                worldController.CanPlace(current, rotation, origin));

        // Ignore the click that selected the building in the menu.
        if (Time.frameCount == startFrame || !placeBuild.WasReleasedThisFrame()) return;

        if (!hasCell || !worldController.TryPlace(current, rotation, origin, out _))
            Debug.Log("Couldn't place " + current.DisplayName);
    }

    public void StartBuildPreview(BuildDefinition build)
    {
        if (build == null) { StopBuildPreview(); return; }
        current = build;
        startFrame = Time.frameCount;
        PP.Show(build);
    }

    public void StopBuildPreview()
    {
        current = null;
        if (PP) PP.Hide();
    }

    private bool RotatePressed() => rotateBuild != null
        ? rotateBuild.WasPressedThisFrame()
        : Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;

    // Bottom-left cell of the footprint, chosen so the footprint is centred on the cursor.
    private bool TryGetHoveredOrigin(out Vector2Int origin)
    {
        origin = Vector2Int.zero;
        if (Mouse.current == null || Camera.main == null) return false;

        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, maxBuildDistance)) return false;

        Vector2Int size = current.GetSize(rotation);
        origin = new Vector2Int(
            Mathf.FloorToInt(hit.point.x - size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(hit.point.z - size.y * 0.5f + 0.5f));
        return true;
    }
}
