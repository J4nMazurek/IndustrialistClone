using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Draws what the tools are about to do. Ghosts, highlighted models, the wire, the ring and the box are separate
// layers, so a tool can show any mix of them. Sits on "Construction tools".
public class PlacementPreview : MonoBehaviour
{
    [Header("Colours. Changes count from the next start")]
    [SerializeField] private Material previewMaterial;
    [Tooltip("For what fits, the ring, and what is selected for copying.")]
    [SerializeField, ColorUsage(true, true)] private Color validColor = new(0.2f, 0.7f, 2.5f, 1f);
    [Tooltip("For what doesn't fit.")]
    [SerializeField, ColorUsage(true, true)] private Color invalidColor = new(2.5f, 0.2f, 0.2f, 1f);
    [SerializeField, ColorUsage(true, true)] private Color deleteColor = new(2.5f, 0.2f, 0.2f, 1f);

    [Header("Layers")]
    [SerializeField] private WirePreview wire;
    [SerializeField] private ReachPreview reach;
    [SerializeField] private BoxPreview box;

    private PreviewMaterials materials;
    private GhostPreview ghosts;
    private HighlightPreview highlights;
    private PlacementOutlinePass outlinePass;

    private void Awake()
    {
        materials = new PreviewMaterials(previewMaterial, validColor, invalidColor, deleteColor);
        ghosts = new GhostPreview(materials);
        highlights = new HighlightPreview(materials);
        wire.Prepare(materials);
        reach.Prepare(materials);
        box.Prepare(materials);
        outlinePass = new PlacementOutlinePass(materials.Valid);
    }

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += AddOutline;
    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= AddOutline;
    private void OnDestroy() => materials?.Destroy();

    // Shows any number of buildings and pipes at once. The last one should be the one under the cursor.
    public void ShowGhosts(IReadOnlyList<Ghost> shown) => ghosts.Show(shown);

    // Tints placed models, to mark them for deleting or copying. Replaces the ones from before.
    public void Highlight(IReadOnlyList<GameObject> models, bool isDelete) => highlights.Show(models, isDelete);
    public void HideHighlight() => highlights.Hide();

    // Without any strands the wire is hidden
    public void ShowWire(IReadOnlyList<(Vector3 from, Vector3 to)> strands, Voltage voltage, bool canPlace) =>
        wire.Show(strands, voltage, canPlace);
    public void HideWire() => wire.Hide();

    // A ring on the ground that shows how far a wire can go, in metres
    public void ShowReach(Vector3 center, float radius) => reach.Show(center, radius);
    public void HideReach() => reach.Hide();

    // A rectangle on the ground around these cells
    public void ShowBox(CellBox cells, bool isDelete) => box.Show(cells, isDelete);
    public void HideBox() => box.Hide();

    public void Hide()
    {
        HideHighlight();
        HideWire();
        HideReach();
        HideBox();
        ghosts.Clear();
    }

    // Only costs anything while something is showing
    private void AddOutline(ScriptableRenderContext context, Camera viewer)
    {
        if (viewer.cameraType != CameraType.Game && viewer.cameraType != CameraType.SceneView) return;
        if (!TryGetOutlineCenter(out Vector3 center)) return;
        outlinePass.Center = center;
        viewer.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(outlinePass);
    }

    // Any point will do, it is only for how far away the outline is. False if nothing is showing.
    private bool TryGetOutlineCenter(out Vector3 center) =>
        ghosts.TryGetCenter(out center) || highlights.TryGetCenter(out center) || wire.TryGetCenter(out center) ||
        box.TryGetCenter(out center) || reach.TryGetCenter(out center);
}
