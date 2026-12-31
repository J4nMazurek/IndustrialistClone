using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The boxes of a wall that the export made by itself (COL_ and a number) can lie right across a door of a control room.
// This takes the doorway out of them. Boxes with a name were made by hand and stay as they are.
public static class DoorwayCutter
{
    private const float Deep = 0.8f;       // metres in front of and behind the door
    private const float Sill = 0.1f;       // the floor below the door stays
    private const float Smallest = 0.02f;

    public static void Cut(Transform root, Transform door, string prefix)
    {
        Bounds way = GetBounds(root, door, door.GetComponent<MeshFilter>().sharedMesh.bounds);
        Vector3 size = way.size;
        size[size.x < size.z ? 0 : 2] += Deep * 2f;
        way.size = size;
        way.SetMinMax(way.min + Vector3.up * Sill, way.max);

        foreach (Transform wall in root.GetComponentsInChildren<Transform>(true))
        {
            if (!wall.name.StartsWith(prefix) || !wall.name[prefix.Length..].All(char.IsDigit) || !IsStraight(root, wall)) continue;
            foreach (BoxCollider box in wall.GetComponents<BoxCollider>()) Cut(root, box, way);
        }
    }

    private static void Cut(Transform root, BoxCollider box, Bounds way)
    {
        Bounds left = GetBounds(root, box.transform, new Bounds(box.center, box.size));
        if (!left.Intersects(way)) return;

        List<Bounds> pieces = new();
        foreach (int axis in new[] { 0, 2, 1 })
        {
            Add(axis, left.min[axis], way.min[axis]);
            Add(axis, way.max[axis], left.max[axis]);
            left = Slice(left, axis, Mathf.Max(left.min[axis], way.min[axis]), Mathf.Min(left.max[axis], way.max[axis]));
        }
        foreach (Bounds piece in pieces)
        {
            BoxCollider part = box.gameObject.AddComponent<BoxCollider>();
            Vector3 size = box.transform.InverseTransformVector(root.TransformVector(piece.size));
            part.center = box.transform.InverseTransformPoint(root.TransformPoint(piece.center));
            part.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        Object.DestroyImmediate(box);

        void Add(int axis, float from, float to)
        {
            if (to - from > Smallest) pieces.Add(Slice(left, axis, from, to));
        }
    }

    private static Bounds Slice(Bounds bounds, int axis, float from, float to)
    {
        Vector3 min = bounds.min, max = bounds.max;
        min[axis] = from;
        max[axis] = to;
        bounds.SetMinMax(min, max);
        return bounds;
    }

    // Its sides run along those of the model
    private static bool IsStraight(Transform root, Transform part)
    {
        Vector3 right = root.InverseTransformDirection(part.right), up = root.InverseTransformDirection(part.up);
        return IsAlongAxis(right) && IsAlongAxis(up);
    }

    private static bool IsAlongAxis(Vector3 direction) => Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z)) > 0.999f;

    private static Bounds GetBounds(Transform root, Transform part, Bounds own)
    {
        Bounds bounds = new(root.InverseTransformPoint(part.TransformPoint(own.center)), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
            bounds.Encapsulate(root.InverseTransformPoint(part.TransformPoint(corner)));
        }
        return bounds;
    }
}
