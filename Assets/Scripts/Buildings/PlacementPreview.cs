using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Something that would be placed: a building or a piece of pipe
public readonly struct Ghost
{
    public readonly GameObject Model;
    public readonly Pose Pose;
    public readonly Vector3 Scale;
    public readonly bool IsValid;

    public Ghost(GameObject model, Pose pose, Vector3 scale, bool isValid)
    {
        Model = model;
        Pose = pose;
        Scale = scale;
        IsValid = isValid;
    }
}

// Draws what the tools are about to do. Ghosts, highlighted models, the wire, the reach and the box don't
// touch each other, so a tool can show any mix of them. Hide clears everything.
public class PlacementPreview : MonoBehaviour
{
    [SerializeField] Material previewMaterial;
    [SerializeField, ColorUsage(true, true)] Color validColor   = new Color(0.2f, 0.7f, 2.5f, 1f);
    [SerializeField, ColorUsage(true, true)] Color invalidColor = new Color(2.5f, 0.2f, 0.2f, 1f);
    [SerializeField, ColorUsage(true, true)] Color deleteColor = new Color(2.5f, 0.2f, 0.2f, 1f);

    static readonly int ColorId = Shader.PropertyToID("_Color");

    // A see-through copy of a prefab
    class GhostModel
    {
        public GameObject Prefab, Instance;
        public Renderer[] Renderers;
        public Material Material;
        public bool IsShown;
    }

    readonly List<GhostModel> ghosts = new();                           // showing now
    readonly Dictionary<GameObject, Stack<GhostModel>> spares = new();  // not needed now, by prefab
    readonly List<Ghost> pipeGhosts = new();

    readonly Dictionary<GameObject, List<(Renderer renderer, Material[] materials)>> highlighted = new();   // with their own materials
    readonly HashSet<GameObject> wanted = new();
    readonly List<GameObject> unwanted = new();
    readonly List<GameObject> single = new();
    Material highlightMaterial;

    GameObject wire, reach, box, boxFill;
    Mesh wireMesh, reachMesh, boxMesh, boxFillMesh;
    Vector3 wireEnd;
    (CellBox box, bool isDelete)? shownBox;

    Material valid, invalid, delete;          // models and wires
    Material reachLine, boxLine, boxInside;   // lie on the ground, but show through what stands on them
    readonly Dictionary<(Material, int), Material[]> materialLists = new();

    PlacementOutlinePass outlinePass;

    void Awake()
    {
        valid = CreateMaterial(validColor);
        invalid = CreateMaterial(invalidColor);
        delete = CreateMaterial(deleteColor);
        reachLine = CreateGroundMaterial(validColor);
        boxLine = CreateGroundMaterial(validColor);
        boxInside = CreateGroundMaterial(validColor);
        // Everything in the box would count as covered, and lose its own outline
        boxInside.SetShaderPassEnabled("PlacementOutlineMask", false);
        boxInside.SetFloat("_LineStrength", 0f);
        boxInside.SetFloat("_PulseSpeed", 0f);
        outlinePass = new PlacementOutlinePass(valid);
    }

    Material CreateMaterial(Color color)
    {
        var material = new Material(previewMaterial);
        material.SetColor(ColorId, color);
        return material;
    }

    Material CreateGroundMaterial(Color color)
    {
        Material material = CreateMaterial(color);
        material.SetFloat("_ZTest", (float)CompareFunction.Always);
        material.SetShaderPassEnabled("SRPDefaultUnlit", false);   // no depth, or it would hide what is below it
        material.renderQueue = (int)RenderQueue.Transparent + 50;
        return material;
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += AddOutline;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= AddOutline;

    void OnDestroy()
    {
        foreach (var material in new[] { valid, invalid, delete, reachLine, boxLine, boxInside }) Destroy(material);
        foreach (var mesh in new[] { wireMesh, reachMesh, boxMesh, boxFillMesh }) Destroy(mesh);
    }

    // Only costs anything while something is showing
    void AddOutline(ScriptableRenderContext context, Camera cam)
    {
        if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
        if (!TryGetOutlineCenter(out Vector3 center)) return;
        outlinePass.Center = center;
        cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(outlinePass);
    }

    // Any point will do, it is only for how far away the outline is. False if nothing is showing.
    bool TryGetOutlineCenter(out Vector3 center)
    {
        center = Vector3.zero;
        // The last ghost is the one under the cursor
        if (ghosts.Count > 0 && ghosts[ghosts.Count - 1].Instance)
        {
            center = ghosts[ghosts.Count - 1].Instance.transform.position + Vector3.up * 0.5f;
            return true;
        }
        foreach (var model in highlighted.Keys)
        {
            if (!model) continue;
            center = GetCenter(model);
            return true;
        }
        if (IsShown(wire)) center = wireEnd;
        else if (IsShown(box)) center = box.GetComponent<Renderer>().bounds.center;
        else if (IsShown(reach)) center = reach.transform.position;
        else return false;
        return true;
    }

    // Not its position, because that is always zero for a wire
    static Vector3 GetCenter(GameObject model)
    {
        var part = model.GetComponentInChildren<Renderer>();
        return part ? part.bounds.center : model.transform.position;
    }

    static bool IsShown(GameObject model) => model && model.activeSelf;

    // Shows any number of buildings and pipes at once, blue or red. The last one should be the one under the
    // cursor. Reuses the ghosts of the call before, because this can change every frame. Null or empty clears them.
    public void ShowGhosts(IReadOnlyList<Ghost> wantedGhosts)
    {
        // Backwards, so everyone gets the same model again and nothing has to move
        for (int i = ghosts.Count - 1; i >= 0; i--)
        {
            if (!spares.TryGetValue(ghosts[i].Prefab, out var stack))
                spares[ghosts[i].Prefab] = stack = new Stack<GhostModel>();
            stack.Push(ghosts[i]);
        }
        ghosts.Clear();

        for (int i = 0; wantedGhosts != null && i < wantedGhosts.Count; i++)
        {
            Ghost ghost = wantedGhosts[i];
            GhostModel model = spares.TryGetValue(ghost.Model, out var stack) && stack.Count > 0
                ? stack.Pop() : CreateGhost(ghost.Model);
            Transform place = model.Instance.transform;
            place.SetPositionAndRotation(ghost.Pose.position, ghost.Pose.rotation);
            place.localScale = ghost.Scale;
            SetMaterial(model, ghost.IsValid ? valid : invalid);
            SetShown(model, true);
            ghosts.Add(model);
        }

        foreach (var stack in spares.Values)
            foreach (var model in stack) SetShown(model, false);

        static void SetShown(GhostModel model, bool shown)
        {
            if (model.IsShown == shown) return;
            model.IsShown = shown;
            model.Instance.SetActive(shown);
        }
    }

    // Shows a whole line of pipes. The last one should be the one under the cursor.
    public void UpdatePipePreview(IReadOnlyList<(Vector2Int cell, PipePiece piece)> pipes, bool canPlace)
    {
        pipeGhosts.Clear();
        for (int i = 0; i < pipes.Count; i++)
        {
            (Vector2Int cell, PipePiece piece) = pipes[i];
            pipeGhosts.Add(new Ghost(piece.Model, piece.GetPose(cell), piece.Scale, canPlace));
        }
        ShowGhosts(pipeGhosts);
    }

    GhostModel CreateGhost(GameObject prefab)
    {
        var instance = Instantiate(prefab);
        foreach (var c in instance.GetComponentsInChildren<Collider>()) c.enabled = false;   // don't block raycasts
        var renderers = instance.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.Off;
        return new GhostModel { Prefab = prefab, Instance = instance, Renderers = renderers, IsShown = true };
    }

    void SetMaterial(GhostModel model, Material material)
    {
        if (model.Material == material) return;
        model.Material = material;
        foreach (var r in model.Renderers) SetMaterial(r, material);
    }

    // The same material on every part of a mesh
    void SetMaterial(Renderer r, Material material)
    {
        int count = r.sharedMaterials.Length;
        if (!materialLists.TryGetValue((material, count), out var list))
        {
            materialLists[(material, count)] = list = new Material[count];
            for (int i = 0; i < count; i++) list[i] = material;
        }
        r.sharedMaterials = list;
    }

    // Tints a placed model, to mark it for deletion or as the one a click would pick. Pass null to clear.
    public void Highlight(GameObject model, bool valid = false)
    {
        single.Clear();
        if (model) single.Add(model);
        HighlightAll(single, valid);
    }

    // Tints several placed models. Null or empty clears it. What was tinted already is left alone,
    // so a box can grow over a big factory without touching everything again.
    public void HighlightAll(IReadOnlyList<GameObject> models, bool valid = false)
    {
        wanted.Clear();
        for (int i = 0; models != null && i < models.Count; i++)
            if (models[i]) wanted.Add(models[i]);

        unwanted.Clear();
        foreach (var model in highlighted.Keys)
            if (!wanted.Contains(model)) unwanted.Add(model);   // also when it was destroyed meanwhile
        foreach (var model in unwanted)
        {
            Restore(highlighted[model]);
            highlighted.Remove(model);
        }

        Material material = valid ? this.valid : delete;
        foreach (var model in wanted)
        {
            // Pipes swap the model inside them when a neighbour changes. The new one isn't tinted yet.
            bool known = highlighted.TryGetValue(model, out var parts) && (parts.Count == 0 || parts[0].renderer);
            if (known && highlightMaterial == material) continue;
            if (!known)
            {
                highlighted[model] = parts = new List<(Renderer, Material[])>();
                foreach (var r in model.GetComponentsInChildren<Renderer>()) parts.Add((r, r.sharedMaterials));
            }
            foreach (var (r, _) in parts)
                if (r) SetMaterial(r, material);
        }
        highlightMaterial = material;
    }

    static void Restore(List<(Renderer renderer, Material[] materials)> parts)
    {
        foreach (var (r, materials) in parts)
            if (r) r.sharedMaterials = materials;
    }

    // The wire that would be placed. Without any strands it is hidden.
    public void ShowWire(IReadOnlyList<(Vector3 from, Vector3 to)> strands, float radius, bool canPlace)
    {
        if (strands == null || strands.Count == 0)
        {
            if (wire) wire.SetActive(false);
            return;
        }

        if (!wireMesh) wireMesh = new Mesh();
        if (!wire) wire = CreateMeshObject("Wire preview", wireMesh, valid);
        WireModels.Fill(wireMesh, strands, radius);
        wireEnd = strands[strands.Count - 1].to;
        wire.GetComponent<Renderer>().sharedMaterial = canPlace ? valid : invalid;
        wire.SetActive(true);
    }

    // A ring on the ground. A radius of 0 hides it.
    public void ShowReach(Vector3 center, float radius)
    {
        if (radius <= 0f)
        {
            if (reach) reach.SetActive(false);
            return;
        }

        if (!reachMesh) reachMesh = CreateRing();
        if (!reach) reach = CreateMeshObject("Reach", reachMesh, reachLine);
        reach.transform.position = new Vector3(center.x, 0.08f, center.z);
        reach.transform.localScale = new Vector3(radius, 1f, radius);
        reach.SetActive(true);
    }

    // A rectangle on the ground around these cells. Null hides it.
    public void ShowBox(CellBox? cells, bool isDelete = false)
    {
        if (cells is not CellBox shown)
        {
            if (box) box.SetActive(false);
            if (boxFill) boxFill.SetActive(false);
            shownBox = null;
            return;
        }
        if (shownBox is (CellBox last, bool wasDelete) && wasDelete == isDelete &&
            last.Min == shown.Min && last.Max == shown.Max) return;
        shownBox = (shown, isDelete);

        if (!boxMesh) boxMesh = new Mesh();
        if (!boxFillMesh) boxFillMesh = new Mesh();
        if (!box) box = CreateMeshObject("Selection", boxMesh, boxLine);
        if (!boxFill) boxFill = CreateMeshObject("Selection inside", boxFillMesh, boxInside);

        const float border = 0.15f;   // the outline keeps it visible from far away
        Vector2 min = shown.Min, max = shown.Max + Vector2Int.one;
        FillRectangles(boxMesh,
            (min, new Vector2(max.x, min.y + border)),
            (new Vector2(min.x, max.y - border), max),
            (new Vector2(min.x, min.y + border), new Vector2(min.x + border, max.y - border)),
            (new Vector2(max.x - border, min.y + border), new Vector2(max.x, max.y - border)));
        FillRectangles(boxFillMesh, (min + Vector2.one * border, max - Vector2.one * border));

        Color color = isDelete ? deleteColor : validColor;
        boxLine.SetColor(ColorId, color);
        color.a = Mathf.Clamp01(0.3f / Mathf.Max(color.maxColorComponent, 0.01f));   // faint, however bright the colour is
        boxInside.SetColor(ColorId, color);
        box.SetActive(true);
        boxFill.SetActive(true);
    }

    static void FillRectangles(Mesh mesh, params (Vector2 min, Vector2 max)[] rectangles)
    {
        const float height = 0.08f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var (min, max) in rectangles)
        {
            int first = vertices.Count;
            vertices.Add(new Vector3(min.x, height, min.y));
            vertices.Add(new Vector3(min.x, height, max.y));
            vertices.Add(new Vector3(max.x, height, max.y));
            vertices.Add(new Vector3(max.x, height, min.y));
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
    }

    static GameObject CreateMeshObject(string title, Mesh mesh, Material material)
    {
        var model = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
        model.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = model.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return model;
    }

    // Flat dashes on a circle with a radius of 1
    static Mesh CreateRing()
    {
        const int steps = 144;
        const float width = 0.008f;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < steps; i++)
        {
            if (i % 3 == 2) continue;   // the gap
            int first = vertices.Count;
            for (int j = i; j <= i + 1; j++)
            {
                float angle = j * Mathf.PI * 2f / steps;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                vertices.Add(direction * (1f - width));
                vertices.Add(direction);
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first + 1, first + 3, first + 2 });
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    public void Hide()
    {
        HighlightAll(null);
        ShowWire(null, 0f, true);
        ShowReach(Vector3.zero, 0f);
        ShowBox(null);

        foreach (var model in ghosts) Destroy(model.Instance);
        foreach (var stack in spares.Values)
            foreach (var model in stack) Destroy(model.Instance);
        ghosts.Clear();
        spares.Clear();
    }
}
