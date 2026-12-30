using System.Collections.Generic;
using UnityEngine;

// The wire that would be placed. On an object of its own below PlacementPreview.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WirePreview : MonoBehaviour
{
    [Tooltip("For how thick the wires are.")]
    [SerializeField] private WorldModels worldModels;

    private PreviewMaterials materials;
    private MeshRenderer meshRenderer;
    private Mesh mesh;
    private Vector3 end;

    public void Prepare(PreviewMaterials previewMaterials)
    {
        materials = previewMaterials;
        mesh = new Mesh();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.enabled = false;
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the mesh is in world space
    }

    private void OnDestroy() => Destroy(mesh);

    // Without any strands it is hidden
    public void Show(IReadOnlyList<(Vector3 from, Vector3 to)> strands, Voltage voltage, bool canPlace)
    {
        if (strands.Count == 0)
        {
            Hide();
            return;
        }
        WireMesh.Fill(mesh, strands, worldModels.GetWireRadius(voltage));
        end = strands[strands.Count - 1].to;
        meshRenderer.sharedMaterial = canPlace ? materials.Valid : materials.Invalid;
        meshRenderer.enabled = true;
    }

    public void Hide() => meshRenderer.enabled = false;

    public bool TryGetCenter(out Vector3 center)
    {
        center = end;
        return meshRenderer.enabled;
    }
}
