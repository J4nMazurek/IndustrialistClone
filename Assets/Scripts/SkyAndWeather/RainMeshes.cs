using UnityEngine;

// The meshes that the rain shaders move: a lot of drops, and one flat square for the wet ground
public static class RainMeshes
{
    private const int CornersPerDrop = 4;
    private const int IndicesPerDrop = 6;

    // Every drop is a small rectangle. Its position is a place between 0 and 1 in the box around the camera.
    public static Mesh CreateDrops(int count)
    {
        Vector3[] places = new Vector3[count * CornersPerDrop];
        Vector3[] corners = new Vector3[count * CornersPerDrop];   // side, along, and which drops come first when it starts
        int[] triangles = new int[count * IndicesPerDrop];
        System.Random random = new(1);   // the same rain every time

        for (int i = 0; i < count; i++)
        {
            int firstCorner = i * CornersPerDrop;
            float order = i / (float)count;
            Vector3 place = new((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            for (int corner = 0; corner < CornersPerDrop; corner++) places[firstCorner + corner] = place;

            corners[firstCorner] = new Vector3(-1f, 0f, order);
            corners[firstCorner + 1] = new Vector3(1f, 0f, order);
            corners[firstCorner + 2] = new Vector3(-1f, 1f, order);
            corners[firstCorner + 3] = new Vector3(1f, 1f, order);
            AddRectangle(triangles, i * IndicesPerDrop, firstCorner);
        }
        return Create("Rain drops", places, corners, triangles);
    }

    public static Mesh CreateGround()
    {
        Vector3[] corners = { new(-1, 0, -1), new(1, 0, -1), new(-1, 0, 1), new(1, 0, 1) };
        int[] triangles = { 0, 2, 1, 1, 2, 3 };
        return Create("Wet ground", corners, new Vector3[4], triangles);
    }

    private static void AddRectangle(int[] triangles, int index, int firstCorner)
    {
        triangles[index] = firstCorner;
        triangles[index + 1] = firstCorner + 1;
        triangles[index + 2] = firstCorner + 2;
        triangles[index + 3] = firstCorner + 2;
        triangles[index + 4] = firstCorner + 1;
        triangles[index + 5] = firstCorner + 3;
    }

    private static Mesh Create(string name, Vector3[] vertices, Vector3[] corners, int[] triangles)
    {
        Mesh mesh = new() { name = name, vertices = vertices, triangles = triangles };
        mesh.SetUVs(0, corners);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);   // the shader puts it around the camera
        mesh.UploadMeshData(true);
        return mesh;
    }
}
