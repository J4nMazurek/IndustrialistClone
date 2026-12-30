using System.Collections.Generic;
using UnityEngine;

// The rectangle on the ground around the cells that are being selected: a border and a faint inside.
// On an object of its own below PlacementPreview, and the inside is an object below that.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class BoxPreview : MonoBehaviour
{
    [SerializeField] private MeshRenderer inside;
    [Tooltip("Metres. The outline keeps it visible from far away.")]
    [SerializeField, Range(0.01f, 0.5f)] private float borderWidth = 0.15f;
    [Tooltip("How strong the colour of the inside is, compared to the border.")]
    [SerializeField, Range(0f, 1f)] private float insideStrength = 0.3f;
    [Tooltip("Metres above the ground, so it doesn't flicker against the floor.")]
    [SerializeField, Min(0f)] private float height = 0.08f;

    private readonly List<Vector3> vertices = new();
    private readonly List<int> triangles = new();
    private PreviewMaterials materials;
    private MeshRenderer border;
    private Material borderMaterial;
    private Material insideMaterial;
    private Mesh borderMesh;
    private Mesh insideMesh;

    private CellBox shownCells;
    private bool shownAsDelete;

    public void Prepare(PreviewMaterials previewMaterials)
    {
        materials = previewMaterials;
        border = GetComponent<MeshRenderer>();
        borderMaterial = materials.CreateForGround(materials.ValidColor);
        insideMaterial = CreateInsideMaterial();
        borderMesh = SetUp(border, borderMaterial);
        insideMesh = SetUp(inside, insideMaterial);
        Hide();
    }

    private Material CreateInsideMaterial()
    {
        Material material = materials.CreateForGround(materials.ValidColor);
        // Everything in the box would count as covered, and lose its own outline
        material.SetShaderPassEnabled("PlacementOutlineMask", false);
        material.SetFloat("_LineStrength", 0f);
        material.SetFloat("_PulseSpeed", 0f);
        return material;
    }

    private static Mesh SetUp(MeshRenderer part, Material material)
    {
        Mesh mesh = new();
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.sharedMaterial = material;
        part.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the mesh is in world space
        return mesh;
    }

    private void OnDestroy()
    {
        Destroy(borderMesh);
        Destroy(insideMesh);
    }

    public void Show(CellBox cells, bool isDelete)
    {
        if (border.enabled && shownAsDelete == isDelete && shownCells.IsSameAs(cells)) return;
        shownCells = cells;
        shownAsDelete = isDelete;

        FillMeshes(cells.Min, cells.Max + Vector2Int.one);
        SetColor(isDelete ? materials.DeleteColor : materials.ValidColor);
        SetShown(true);
    }

    public void Hide() => SetShown(false);

    private void SetShown(bool isShown)
    {
        border.enabled = isShown;
        inside.enabled = isShown;
    }

    private void SetColor(Color color)
    {
        PreviewMaterials.SetColor(borderMaterial, color);
        color.a = Mathf.Clamp01(insideStrength / Mathf.Max(color.maxColorComponent, 0.01f));   // faint, however bright the colour is
        PreviewMaterials.SetColor(insideMaterial, color);
    }

    private void FillMeshes(Vector2 min, Vector2 max)
    {
        Vector2 innerMin = min + Vector2.one * borderWidth;
        Vector2 innerMax = max - Vector2.one * borderWidth;

        AddRectangle(min, new Vector2(max.x, innerMin.y));
        AddRectangle(new Vector2(min.x, innerMax.y), max);
        AddRectangle(new Vector2(min.x, innerMin.y), new Vector2(innerMin.x, innerMax.y));
        AddRectangle(new Vector2(innerMax.x, innerMin.y), new Vector2(max.x, innerMax.y));
        FinishMesh(borderMesh);

        AddRectangle(innerMin, innerMax);
        FinishMesh(insideMesh);
    }

    private void AddRectangle(Vector2 min, Vector2 max)
    {
        int first = vertices.Count;
        vertices.Add(new Vector3(min.x, height, min.y));
        vertices.Add(new Vector3(min.x, height, max.y));
        vertices.Add(new Vector3(max.x, height, max.y));
        vertices.Add(new Vector3(max.x, height, min.y));
        triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
    }

    private void FinishMesh(Mesh mesh)
    {
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        vertices.Clear();
        triangles.Clear();
    }

    public bool TryGetCenter(out Vector3 center)
    {
        center = border.bounds.center;
        return border.enabled;
    }
}
