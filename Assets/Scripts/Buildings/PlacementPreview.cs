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
    readonly List<(GameObject model, GameObject ghost)> pipeGhosts = new();        // showing now
    readonly Dictionary<GameObject, Stack<GameObject>> sparePipeGhosts = new();   // hidden, by model
    Material runtimeMat;
    bool? lastValid;

    GameObject highlighted;
    readonly List<(Renderer renderer, Material[] materials)> originals = new();

    PlacementOutlinePass outlinePass;
    Vector3 localCenter;   // middle of the ghost or highlighted model, relative to its root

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
        if (!ghost && !highlighted && pipeGhosts.Count == 0) return;
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        // A line of pipes uses its last piece, which is the one under the cursor
        outlinePass.Center = pipeGhosts.Count > 0
            ? pipeGhosts[pipeGhosts.Count - 1].ghost.transform.position + Vector3.up * 0.5f
            : (ghost ? ghost : highlighted).transform.TransformPoint(localCenter);
        cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(outlinePass);
    }

    public void Show(BuildDefinition build)
    {
        Hide();
        ghost = CreateGhost(build.Prefab);
        localCenter = GetLocalCenter(ghost);
        lastValid = null;
    }

    GameObject CreateGhost(GameObject prefab)
    {
        var model = Instantiate(prefab);
        foreach (var c in model.GetComponentsInChildren<Collider>()) c.enabled = false;   // don't block raycasts
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            UsePreviewMaterial(r);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return model;
    }

    static Vector3 GetLocalCenter(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return Vector3.zero;

        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        return model.transform.InverseTransformPoint(bounds.center);
    }

    public void UpdatePreview(Pose pose, bool canPlace)
    {
        if (!ghost) return;
        ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        SetValid(canPlace);
    }

    void SetValid(bool valid)
    {
        if (lastValid == valid) return;
        runtimeMat.SetColor(ColorId, valid ? validColor : invalidColor);
        lastValid = valid;
    }

    // Shows a whole line of pipes. The last one should be the one under the cursor.
    // Reuses the ghosts of the line before, because this changes with every cell the cursor moves.
    public void UpdatePipePreview(IReadOnlyList<(Vector2Int cell, PipePiece piece)> pipes, bool canPlace)
    {
        if (ghost || highlighted) Hide();

        foreach (var (model, pipe) in pipeGhosts)
        {
            if (!sparePipeGhosts.TryGetValue(model, out var spares))
                sparePipeGhosts[model] = spares = new Stack<GameObject>();
            spares.Push(pipe);
        }
        pipeGhosts.Clear();

        foreach (var (cell, piece) in pipes)
        {
            GameObject pipe = sparePipeGhosts.TryGetValue(piece.Model, out var spares) && spares.Count > 0
                ? spares.Pop() : CreateGhost(piece.Model);
            Pose pose = piece.GetPose(cell);
            pipe.transform.SetPositionAndRotation(pose.position, pose.rotation);
            pipe.transform.localScale = piece.Scale;
            pipe.SetActive(true);
            pipeGhosts.Add((piece.Model, pipe));
        }

        foreach (var spares in sparePipeGhosts.Values)
            foreach (var pipe in spares) pipe.SetActive(false);
        SetValid(canPlace);
    }

    // Tints a placed model with the invalid color to mark it for deletion. Pass null to clear.
    public void Highlight(GameObject model)
    {
        if (model == highlighted) return;
        Hide();
        if (!model) return;

        highlighted = model;
        localCenter = GetLocalCenter(model);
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

        foreach (var (_, pipe) in pipeGhosts) Destroy(pipe);
        foreach (var spares in sparePipeGhosts.Values)
            foreach (var pipe in spares) Destroy(pipe);
        pipeGhosts.Clear();
        sparePipeGhosts.Clear();
        lastValid = null;
    }
}