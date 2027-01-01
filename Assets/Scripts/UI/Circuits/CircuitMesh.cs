using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Collects many rectangles and circles for one drawing in the UI, in as few pieces as possible.
public class CircuitMesh
{
    private const int MostVertices = 60000;   // 65535 fit in one piece
    private const int CircleSides = 16;

    private readonly List<Vertex> vertices = new();
    private readonly List<ushort> indices = new();
    private MeshGenerationContext context;

    public void Begin(MeshGenerationContext context) => this.context = context;

    public void AddBox(float left, float top, float right, float bottom, Color32 color)
    {
        if (right < left) (left, right) = (right, left);
        if (bottom < top) (top, bottom) = (bottom, top);
        ushort first = MakeRoom(4);
        AddVertex(left, top, color);
        AddVertex(right, top, color);
        AddVertex(right, bottom, color);
        AddVertex(left, bottom, color);
        AddTriangle(first, first + 1, first + 2);
        AddTriangle(first, first + 2, first + 3);
    }

    public void AddFrame(Rect box, float width, Color32 color)
    {
        AddBox(box.xMin, box.yMin, box.xMax, box.yMin + width, color);
        AddBox(box.xMin, box.yMax - width, box.xMax, box.yMax, color);
        AddBox(box.xMin, box.yMin, box.xMin + width, box.yMax, color);
        AddBox(box.xMax - width, box.yMin, box.xMax, box.yMax, color);
    }

    public void AddCircle(Vector2 middle, float radius, Color32 color)
    {
        ushort first = MakeRoom(CircleSides);
        for (int i = 0; i < CircleSides; i++)
        {
            float angle = i * 2f * Mathf.PI / CircleSides;
            AddVertex(middle.x + Mathf.Cos(angle) * radius, middle.y + Mathf.Sin(angle) * radius, color);
        }
        for (int i = 2; i < CircleSides; i++) AddTriangle(first, first + i - 1, first + i);
    }

    // Straight pieces, with the corners filled
    public void AddLine(IReadOnlyList<Vector2> points, float width, Color32 color)
    {
        float half = width / 2f;
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 low = Vector2.Min(points[i - 1], points[i]), high = Vector2.Max(points[i - 1], points[i]);
            AddBox(low.x - half, low.y - half, high.x + half, high.y + half, color);
        }
    }

    // A line that can slope, from the left to the right. The ends of the pieces are upright, so they fit together.
    public void AddCurve(IReadOnlyList<Vector2> points, float width, Color32 color)
    {
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 from = points[i - 1], to = points[i];
            float half = width / 2f * (to - from).magnitude / Mathf.Max(0.001f, to.x - from.x);
            ushort first = MakeRoom(4);
            AddVertex(from.x, from.y - half, color);
            AddVertex(to.x, to.y - half, color);
            AddVertex(to.x, to.y + half, color);
            AddVertex(from.x, from.y + half, color);
            AddTriangle(first, first + 1, first + 2);
            AddTriangle(first, first + 2, first + 3);
        }
    }

    // Draws what there is so far, so what comes next is on top of it
    public void Flush()
    {
        if (indices.Count > 0)
        {
            MeshWriteData data = context.Allocate(vertices.Count, indices.Count);
            foreach (Vertex vertex in vertices) data.SetNextVertex(vertex);
            foreach (ushort index in indices) data.SetNextIndex(index);
        }
        vertices.Clear();
        indices.Clear();
    }

    private ushort MakeRoom(int count)
    {
        if (vertices.Count + count > MostVertices) Flush();
        return (ushort)vertices.Count;
    }

    private void AddVertex(float x, float y, Color32 color) => vertices.Add(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color });

    private void AddTriangle(int a, int b, int c)
    {
        indices.Add((ushort)a);
        indices.Add((ushort)b);
        indices.Add((ushort)c);
    }
}
