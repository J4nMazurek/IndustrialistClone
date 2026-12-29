using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the meshes of the wires. They have no colliders, so they never block the player or a click.
public static class WireModels
{
    private const int Sides = 6;
    private const float SegmentLength = 1.5f;   // metres, a hanging wire needs a few to look round

    public static float GetRadius(Voltage voltage) => voltage switch
    {
        Voltage.Low => 0.06f,
        Voltage.Medium => 0.07f,
        _ => 0.09f
    };

    public static GameObject Create(Wire wire, Material material)
    {
        GameObject model = new($"{wire.Voltage} voltage wire", typeof(MeshFilter), typeof(MeshRenderer));
        Mesh mesh = new();
        Fill(mesh, wire.Strands, GetRadius(wire.Voltage));
        model.GetComponent<MeshFilter>().sharedMesh = mesh;
        model.GetComponent<MeshRenderer>().sharedMaterial = material;
        return model;
    }

    // Also frees the mesh, which Unity doesn't do by itself
    public static void Destroy(GameObject model)
    {
        if (model.TryGetComponent(out MeshFilter filter)) Object.Destroy(filter.sharedMesh);
        Object.Destroy(model);
    }

    // Puts a hanging tube in the mesh for every strand, in world space
    public static void Fill(Mesh mesh, IReadOnlyList<(Vector3 from, Vector3 to)> strands, float radius)
    {
        List<Vector3> vertices = new(), normals = new();
        List<int> triangles = new();

        foreach ((Vector3 from, Vector3 to) in strands)
        {
            Vector3 along = to - from;
            if (along.sqrMagnitude < 0.0001f) continue;
            int segments = Mathf.Clamp(Mathf.CeilToInt(along.magnitude / SegmentLength), 6, 32);
            Vector3 right = Vector3.Cross(Vector3.up, along);
            right = right.sqrMagnitude < 0.0001f ? Vector3.right : right.normalized;   // straight up

            for (int i = 0; i <= segments; i++)
            {
                Vector3 point = Wire.GetPoint(from, to, i / (float)segments);
                Vector3 before = Wire.GetPoint(from, to, Mathf.Max(i - 1, 0) / (float)segments);
                Vector3 after = Wire.GetPoint(from, to, Mathf.Min(i + 1, segments) / (float)segments);
                Vector3 up = Vector3.Cross(after - before, right).normalized;

                for (int side = 0; side < Sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / Sides;
                    Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    int index = vertices.Count, next = side == Sides - 1 ? index - side : index + 1;
                    vertices.Add(point + normal * radius);
                    normals.Add(normal);
                    if (i == segments) continue;
                    triangles.AddRange(new[] { index, next, index + Sides, next, next + Sides, index + Sides });
                }
            }
        }

        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);   // works out the bounds too
    }
}
