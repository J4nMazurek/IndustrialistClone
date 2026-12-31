using System.Collections.Generic;
using UnityEngine;

// The model of a data cable: a flat strip on the ground with one corner.
public static class CableMesh
{
    public static Mesh Create(DataRoute route, float width, float height)
    {
        List<Vector3> corners = new();
        List<int> triangles = new();
        float half = width * 0.5f;
        AddBox(route.From, route.Corner);
        AddBox(route.Corner, route.To);

        Mesh mesh = new() { name = "Data cable" };
        mesh.SetVertices(corners);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;

        void AddBox(Vector2 from, Vector2 to)
        {
            if ((to - from).sqrMagnitude < 0.0001f) return;
            Vector2 min = Vector2.Min(from, to) - Vector2.one * half, max = Vector2.Max(from, to) + Vector2.one * half;
            Vector3 a = new(min.x, 0f, min.y), b = new(min.x, 0f, max.y), c = new(max.x, 0f, max.y), d = new(max.x, 0f, min.y);
            Vector3 up = Vector3.up * height;
            AddSide(a + up, b + up, c + up, d + up);   // nobody sees the bottom
            AddSide(a, a + up, d + up, d);
            AddSide(d, d + up, c + up, c);
            AddSide(c, c + up, b + up, b);
            AddSide(b, b + up, a + up, a);
        }

        void AddSide(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int first = corners.Count;
            corners.AddRange(new[] { a, b, c, d });
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
    }
}
