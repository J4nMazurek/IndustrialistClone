using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The lines and markers of the x-ray look in one mesh, so all of them together are a single draw.
// The shader turns and sizes the quads.
public class BlueprintMesh
{
    // The same numbers as in BlueprintShader
    public enum Shape { Pipe, Arrow, Wire, ItemPort, FluidPort, Power, Lit, Tile }
    public enum Layer { Pipes, Power, Guides }

    private struct Vertex   // in the order of the attributes below
    {
        public Vector3 Position;
        public Color32 Color;
        public Vector4 Shape, More;
    }

    private static readonly VertexAttributeDescriptor[] Attributes =
    {
        new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
        new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
        new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4)
    };

    private const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds |
        MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

    public Mesh Mesh { get; } = new() { name = "Blueprint", hideFlags = HideFlags.HideAndDontSave };
    public bool IsEmpty => count == 0;

    private Vertex[] vertices = new Vertex[256];
    private int count, quadsInMesh;

    public void Clear() => count = 0;

    // forward is on the ground: x to world X and y to world Z. state = place in the list of moving values.
    public void Add(Shape shape, Vector3 position, Vector2 forward, float halfSize, float number,
        Color32 color, Layer layer, int state = 0)
    {
        Vector4 more = new(forward.x, forward.y, number, (int)layer + 4 * state);
        Put(position, new Vector4(-1f, -1f, halfSize, (int)shape), more, color);
        Put(position, new Vector4(1f, -1f, halfSize, (int)shape), more, color);
        Put(position, new Vector4(1f, 1f, halfSize, (int)shape), more, color);
        Put(position, new Vector4(-1f, 1f, halfSize, (int)shape), more, color);
    }

    // A piece of wire. The distances are how far along the whole wire its ends are, in metres.
    public void AddWire(Vector3 from, Vector3 to, float fromDistance, float toDistance, Vector2 forward,
        float halfWidth, Color32 color, Layer layer, int state)
    {
        Vector4 more = new(forward.x, forward.y, 0f, (int)layer + 4 * state);
        Put(from, new Vector4(-1f, fromDistance, halfWidth, (int)Shape.Wire), more, color);
        Put(from, new Vector4(1f, fromDistance, halfWidth, (int)Shape.Wire), more, color);
        Put(to, new Vector4(1f, toDistance, halfWidth, (int)Shape.Wire), more, color);
        Put(to, new Vector4(-1f, toDistance, halfWidth, (int)Shape.Wire), more, color);
    }

    private void Put(Vector3 position, Vector4 shape, Vector4 more, Color32 color)
    {
        if (count == vertices.Length) Array.Resize(ref vertices, count * 2);
        vertices[count++] = new Vertex { Position = position, Shape = shape, More = more, Color = color };
    }

    public void Upload()
    {
        if (count == 0) return;
        int quads = vertices.Length / 4;
        if (quads != quadsInMesh)   // it grew
        {
            quadsInMesh = quads;
            int[] triangles = new int[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                triangles[i * 6] = triangles[i * 6 + 3] = i * 4;
                triangles[i * 6 + 1] = i * 4 + 1;
                triangles[i * 6 + 2] = triangles[i * 6 + 4] = i * 4 + 2;
                triangles[i * 6 + 5] = i * 4 + 3;
            }
            Mesh.Clear();
            Mesh.SetVertexBufferParams(vertices.Length, Attributes);
            Mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt32);
            Mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, Quick);
        }
        Mesh.SetVertexBufferData(vertices, 0, 0, count, 0, Quick);
        Mesh.SetSubMesh(0, new SubMeshDescriptor(0, count / 4 * 6), Quick);
    }

    public void Dispose() => UnityEngine.Object.Destroy(Mesh);
}
