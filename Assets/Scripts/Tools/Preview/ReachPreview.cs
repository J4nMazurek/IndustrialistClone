using System.Collections.Generic;
using UnityEngine;

// The dashed ring on the ground that shows how far a wire can go. On an object of its own below PlacementPreview.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ReachPreview : MonoBehaviour
{
    // Every dash is two straight pieces long and followed by a gap of one
    private const int PiecesPerDash = 3;

    [Tooltip("In the whole ring. Counts from the next start.")]
    [SerializeField, Range(8, 200)] private int dashes = 48;
    [Tooltip("Counts from the next start. How wide the line is, as a part of the radius. 0.01 = 20 cm for a reach of 20 metres.")]
    [SerializeField, Range(0.001f, 0.1f)] private float lineWidth = 0.008f;
    [Tooltip("Metres above the ground, so it doesn't flicker against the floor.")]
    [SerializeField, Min(0f)] private float height = 0.08f;

    private MeshRenderer meshRenderer;
    private Mesh mesh;

    public void Prepare(PreviewMaterials materials)
    {
        mesh = CreateRing();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = materials.CreateForGround(materials.ValidColor);
        meshRenderer.enabled = false;
    }

    private void OnDestroy() => Destroy(mesh);

    // The radius is in metres. Without one it is hidden.
    public void Show(Vector3 center, float radius)
    {
        meshRenderer.enabled = radius > 0f;
        transform.SetPositionAndRotation(new Vector3(center.x, height, center.z), Quaternion.identity);
        transform.localScale = new Vector3(radius, 1f, radius);
    }

    public void Hide() => meshRenderer.enabled = false;

    public bool TryGetCenter(out Vector3 center)
    {
        center = transform.position;
        return meshRenderer.enabled;
    }

    // Flat, with a radius of 1
    private Mesh CreateRing()
    {
        List<Vector3> vertices = new();
        List<int> triangles = new();
        for (int dash = 0; dash < dashes; dash++)
        {
            int first = dash * PiecesPerDash;
            for (int piece = first; piece < first + PiecesPerDash - 1; piece++) AddPiece(vertices, triangles, piece);
        }

        Mesh ring = new();
        ring.SetVertices(vertices);
        ring.SetTriangles(triangles, 0);
        ring.RecalculateNormals();
        return ring;
    }

    private void AddPiece(List<Vector3> vertices, List<int> triangles, int piece)
    {
        int first = vertices.Count;
        AddEnd(vertices, piece);
        AddEnd(vertices, piece + 1);
        triangles.AddRange(new[] { first, first + 1, first + 2, first + 1, first + 3, first + 2 });
    }

    private void AddEnd(List<Vector3> vertices, int step)
    {
        float angle = step * Mathf.PI * 2f / (dashes * PiecesPerDash);
        Vector3 direction = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        vertices.Add(direction * (1f - lineWidth));
        vertices.Add(direction);
    }
}
