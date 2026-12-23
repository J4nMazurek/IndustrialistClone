using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PlacementPreview : MonoBehaviour
{
    [SerializeField] Material previewMaterial;
    [SerializeField, ColorUsage(true, true)] Color validColor   = new Color(0.2f, 0.7f, 2.5f, 1f);
    [SerializeField, ColorUsage(true, true)] Color invalidColor = new Color(2.5f, 0.2f, 0.2f, 1f);
    [SerializeField, ColorUsage(true, true)] Color deleteColor = new Color(2.5f, 0.2f, 0.2f, 1f);

    static readonly int ColorId = Shader.PropertyToID("_Color");

    GameObject ghost;
    Material runtimeMat;
    bool? lastValid;

    GameObject highlighted;
    readonly List<(Renderer renderer, Material[] materials)> originals = new();

    PlacementOutlinePass outlinePass;

    void Awake()
    {
        runtimeMat = new Material(previewMaterial);
        outlinePass = new PlacementOutlinePass(runtimeMat);
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += AddOutline;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= AddOutline;

    void OnDestroy() => Destroy(runtimeMat);

    // Only costs anything while a ghost or a delete highlight is showing
    void AddOutline(ScriptableRenderContext context, Camera cam)
    {
        if (!ghost && !highlighted) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(outlinePass);
    }

    public void Show(BuildDefinition build)
    {
        Hide();
        ghost = Instantiate(build.Prefab);
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) c.enabled = false;   // don't block raycasts
        foreach (var r in ghost.GetComponentsInChildren<Renderer>())
        {
            UsePreviewMaterial(r);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        lastValid = null;
    }

    public void UpdatePreview(Pose pose, bool canPlace)
    {
        if (!ghost) return;
        ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (lastValid != canPlace)
        {
            runtimeMat.SetColor(ColorId, canPlace ? validColor : invalidColor);
            lastValid = canPlace;
        }
    }

    // Tints a placed model with the invalid color to mark it for deletion. Pass null to clear.
    public void Highlight(GameObject model)
    {
        if (model == highlighted) return;
        Hide();
        if (!model) return;

        highlighted = model;
        runtimeMat.SetColor(ColorId, deleteColor);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            originals.Add((r, r.sharedMaterials));
            UsePreviewMaterial(r);
        }
    }

    void UsePreviewMaterial(Renderer r)
    {
        var mats = new Material[r.sharedMaterials.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = runtimeMat;
        r.sharedMaterials = mats;
    }

    public void Hide()
    {
        foreach (var (r, materials) in originals)
            if (r) r.sharedMaterials = materials;
        originals.Clear();
        highlighted = null;

        if (ghost) Destroy(ghost);
        ghost = null;
    }
}