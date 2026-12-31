using System;
using UnityEngine;
using UnityEngine.Rendering;

// XRayShader has the same numbers for these two
public enum XRayKind { Pipe, Arrow, Wire, ItemPort, FluidPort, Power, LitPower, Tile, Fixture, PortPicture, Cable }
public enum XRayLayer { Pipes, Power, Guides, Data }   // each fades on its own

// One line or marker, flat and facing up
public struct XRayShape
{
    public XRayKind Kind;
    public Vector3 Position;
    public Vector2 Forward;   // on the ground, x is world X and y is world Z
    public float Size;        // metres from side to side, for a wire how thick it is
    public Color32 Color;
    public XRayLayer Layer;
    public int State;         // index in the moving values of XRayWorld, 0 = it doesn't move

    // Pipe: see XRayWorld.PackPipe. Arrow: its step along the way. Ports: how strongly they glow.
    // Power and LitPower: see XRayMarkers.AddPowerNode. Tile: 1 = filled, 0 = only the corners.
    // Fixture: see XRayMarkers.AddFixture. PortPicture: the place in ResourcePictures, unless it has a State with that.
    public float Number;
}

// The lines and markers of the x-ray view in one mesh, so all of them together are a single draw.
// Each one is a rectangle. The shader turns and sizes it and draws the shape on it.
public class XRayMesh
{
    private const int LayersPerState = 4;   // layer and state share one number, the shader takes them apart

    private struct Vertex   // in the order of the attributes below
    {
        public Vector3 Position;
        public Color32 Color;
        public Vector4 Shape;   // corner (x and y), half size, kind
        public Vector4 More;    // forward (x and y), number, layer and state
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

    public Mesh Mesh { get; } = new() { name = "X-ray", hideFlags = HideFlags.HideAndDontSave };
    public int Count { get; private set; }   // vertices
    public bool IsEmpty => Count == 0;

    private Vertex[] vertices = new Vertex[256];   // a multiple of 4
    private int sizeInMesh;
    private int uploaded;   // the first vertices that are in the mesh already

    public void Dispose() => UnityEngine.Object.Destroy(Mesh);

    // Keeps the first ones, and those don't go to the graphics card again
    public void CutTo(int count)
    {
        Count = count;
        uploaded = Mathf.Min(uploaded, count);
    }

    public void Add(in XRayShape shape) => AddRectangle(shape, shape.Position, shape.Position, -1f, 1f);

    // One straight piece of a wire. The distances are how far along the whole wire its ends are, in metres.
    public void AddWirePiece(in XRayShape wire, Vector3 from, Vector3 to, float fromDistance, float toDistance) =>
        AddRectangle(wire, from, to, fromDistance, toDistance);

    // Written straight into the array, because big factories have tens of thousands of these
    private void AddRectangle(in XRayShape shape, in Vector3 from, in Vector3 to, float fromY, float toY)
    {
        if (Count == vertices.Length) Array.Resize(ref vertices, Count * 2);
        Vector4 more = new(shape.Forward.x, shape.Forward.y, shape.Number,
            (int)shape.Layer + LayersPerState * shape.State);
        float halfSize = shape.Size * 0.5f;
        float kind = (int)shape.Kind;
        Set(ref vertices[Count], from, shape.Color, new Vector4(-1f, fromY, halfSize, kind), more);
        Set(ref vertices[Count + 1], from, shape.Color, new Vector4(1f, fromY, halfSize, kind), more);
        Set(ref vertices[Count + 2], to, shape.Color, new Vector4(1f, toY, halfSize, kind), more);
        Set(ref vertices[Count + 3], to, shape.Color, new Vector4(-1f, toY, halfSize, kind), more);
        Count += 4;
    }

    private static void Set(ref Vertex vertex, in Vector3 position, Color32 color, in Vector4 shape, in Vector4 more)
    {
        vertex.Position = position;
        vertex.Color = color;
        vertex.Shape = shape;
        vertex.More = more;
    }

    public void Upload()
    {
        if (Count == 0) return;
        if (sizeInMesh != vertices.Length) Grow();
        if (Count > uploaded) Mesh.SetVertexBufferData(vertices, uploaded, uploaded, Count - uploaded, 0, Quick);
        uploaded = Count;
        Mesh.SetSubMesh(0, new SubMeshDescriptor(0, Count / 4 * 6), Quick);
    }

    // The triangles are always the same, so they are only made here
    private void Grow()
    {
        sizeInMesh = vertices.Length;
        uploaded = 0;
        int[] triangles = new int[sizeInMesh / 4 * 6];
        int next = 0;
        for (int corner = 0; corner < sizeInMesh; corner += 4)
        {
            triangles[next++] = corner;
            triangles[next++] = corner + 1;
            triangles[next++] = corner + 2;
            triangles[next++] = corner;
            triangles[next++] = corner + 2;
            triangles[next++] = corner + 3;
        }
        Mesh.Clear();
        Mesh.SetVertexBufferParams(sizeInMesh, Attributes);
        Mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt32);
        Mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, Quick);
    }
}
