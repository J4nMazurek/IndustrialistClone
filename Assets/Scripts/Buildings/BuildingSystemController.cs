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
    public bool IsDeleting { get; private set; }

    void Start()
    {
        placeBuild = playerInput.actions.FindAction("Construction/PlaceBuild", true);
        rotateBuild = playerInput.actions.FindAction("Construction/Rotate"); // optional, falls back to R
    }

    void Update()
    {
        if (IsDeleting) { UpdateDelete(); return; }
        if (!IsBuilding) return;

        if (RotatePressed()) rotation = (rotation + 1) % 4;

        bool hasCell = TryGetHoveredOrigin(out Vector2Int origin, out _);
        if (hasCell)
            PP.UpdatePreview(worldController.GetBuildPose(current, rotation, origin),
                worldController.CanPlace(current, rotation, origin));

        // Ignore the click that selected the building in the menu.
        if (Time.frameCount == startFrame || !placeBuild.WasReleasedThisFrame()) return;

        if (!hasCell || !worldController.TryPlace(current, rotation, origin, out _))
            Debug.Log("Couldn't place " + current.DisplayName);
    }

    private void UpdateDelete()
    {
        GameObject model = null;
        int instanceID = 0;
        bool hasTarget = TryGetHit(out RaycastHit hit) &&
            worldController.TryGetBuild(hit, out instanceID, out model);
        PP.Highlight(model);

        // Ignore the click that pressed the delete button.
        if (!hasTarget || Time.frameCount == startFrame || !placeBuild.WasReleasedThisFrame()) return;

        PP.Hide();
        worldController.Remove(instanceID);
    }

    public void StartDeleting()
    {
        StopBuildPreview();
        IsDeleting = true;
        startFrame = Time.frameCount;
    }

    public void StartBuildPreview(BuildDefinition build)
    {
        if (build == null) { StopBuildPreview(); return; }
        IsDeleting = false;
        current = build;
        startFrame = Time.frameCount;
        PP.Show(build);
    }

    // Leaves build and delete mode.
    public void StopBuildPreview()
    {
        IsDeleting = false;
        current = null;
        if (PP) PP.Hide();
    }

    private bool RotatePressed() => rotateBuild != null
        ? rotateBuild.WasPressedThisFrame()
        : Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;

    // Bottom-left cell of the footprint, chosen so the footprint is centred on the cursor.
    private bool TryGetHoveredOrigin(out Vector2Int origin, out Vector3 hitPosition)
    {
        origin = Vector2Int.zero;
        hitPosition = Vector3.zero;
        if (!TryGetHit(out RaycastHit hit)) return false;

        Vector2Int size = current.GetSize(rotation);
        origin = new Vector2Int(
            Mathf.FloorToInt(hit.point.x - size.x * 0.5f + 0.5f),
            Mathf.FloorToInt(hit.point.z - size.y * 0.5f + 0.5f));
        hitPosition = hit.point;
        return true;
    }

    private bool TryGetHit(out RaycastHit hit)
    {
        hit = default;
        if (Mouse.current == null || Camera.main == null) return false;

        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
        return Physics.Raycast(ray, out hit, maxBuildDistance);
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
