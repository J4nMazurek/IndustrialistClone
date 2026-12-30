using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Makes the mesh of a hanging wire: a thin tube for every strand. Placed wires and the preview both use it.
public static class WireMesh
{
    private const int Sides = 6;                 // corners around the tube
    private const float SegmentLength = 1.5f;    // metres, a hanging wire needs a few to look round
    private const int FewestSegments = 6, MostSegments = 32;

    // The wires are placed in world space, so the object with this mesh has to be at the origin
    public static void Fill(Mesh mesh, IReadOnlyList<(Vector3 from, Vector3 to)> strands, float radius)
    {
        List<Vector3> vertices = new(), normals = new();
        List<int> triangles = new();
        foreach ((Vector3 from, Vector3 to) in strands) AddTube(from, to, radius, vertices, normals, triangles);

        mesh.Clear();
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);   // works out the bounds too
    }

    private static void AddTube(Vector3 from, Vector3 to, float radius,
        List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        Vector3 along = to - from;
        if (along.sqrMagnitude < 0.0001f) return;

        int segments = Mathf.Clamp(Mathf.CeilToInt(along.magnitude / SegmentLength), FewestSegments, MostSegments);
        Vector3 right = Vector3.Cross(Vector3.up, along);
        bool isUpright = right.sqrMagnitude < 0.0001f;
        right = isUpright ? Vector3.right : right.normalized;

        for (int i = 0; i <= segments; i++)
        {
            Vector3 middle = GetPoint(i);
            Vector3 direction = GetPoint(Mathf.Min(i + 1, segments)) - GetPoint(Mathf.Max(i - 1, 0));
            Vector3 up = Vector3.Cross(direction, right).normalized;

            if (i < segments) AddTriangles(vertices.Count, triangles);
            AddRing(middle, right, up, radius, vertices, normals);
        }

        Vector3 GetPoint(int index) => Wire.GetPoint(from, to, index / (float)segments);
    }

    private static void AddRing(Vector3 middle, Vector3 right, Vector3 up, float radius,
        List<Vector3> vertices, List<Vector3> normals)
    {
        for (int side = 0; side < Sides; side++)
        {
            float angle = side * Mathf.PI * 2f / Sides;
            Vector3 outward = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
            vertices.Add(middle + outward * radius);
            normals.Add(outward);
        }
    }

    // Joins the ring that starts at this vertex to the next one
    private static void AddTriangles(int ring, List<int> triangles)
    {
        for (int side = 0; side < Sides; side++)
        {
            int corner = ring + side;
            int next = ring + (side + 1) % Sides;
            triangles.Add(corner);
            triangles.Add(next);
            triangles.Add(corner + Sides);
            triangles.Add(next);
            triangles.Add(next + Sides);
            triangles.Add(corner + Sides);
        }
    }
}
