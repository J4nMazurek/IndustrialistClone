using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Part of Tools > Fill Build Menu. Finds the parts of a building that do something in operate mode by their names,
// like Lever_Feed or Screen_Main, and lists them on the prefab (ModelParts). Boxes named COL_ become colliders and
// boxes named INSIDE_ become rooms, so the player can walk into the building.
public static class ModelPartsFinder
{
    private const string ColliderName = "COL_", RoomName = "INSIDE_", SlopeName = "Slope";

    public static void Fill(BuildDefinition definition)
    {
        if (definition.Prefab == null || !HasParts(definition.Prefab.transform)) return;

        string path = AssetDatabase.GetAssetPath(definition.Prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Fill(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    public static bool HasParts(Transform root)
    {
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
            if (part.name.StartsWith(ColliderName) || part.name.StartsWith(RoomName) || TryGetKind(part.name, out _)) return true;
        return false;
    }

    private static bool TryGetKind(string name, out PartKind kind)
    {
        kind = default;
        int end = name.IndexOf('_');
        return end > 0 && !name.EndsWith("_Tip") && !name.EndsWith("_End") && Enum.TryParse(name.Substring(0, end), out kind);
    }

    public static void Fill(GameObject root)
    {
        // From the last time, see TryAddSlope
        foreach (Transform old in root.GetComponentsInChildren<Transform>(true))
            if (old.name == SlopeName) UnityEngine.Object.DestroyImmediate(old.gameObject);

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        List<ModelPart> parts = new();
        List<Bounds> rooms = new();
        bool hasOwnColliders = false;

        foreach (Transform part in all)
        {
            if (part.name.StartsWith(ColliderName))
            {
                AddCollider(part);
                RemoveRenderer(part);
                hasOwnColliders = true;
            }
            else if (part.name.StartsWith(RoomName))
            {
                rooms.Add(GetBounds(part, root.transform));
                RemoveRenderer(part);
            }
            else if (TryGetKind(part.name, out PartKind kind))
            {
                parts.Add(CreatePart(part, kind, root.transform, all));
                if (kind == PartKind.Door) AddCollider(part);
            }
        }

        foreach (ModelPart door in parts)
            if (door.Kind == PartKind.Door) DoorwayCutter.Cut(root.transform, door.Part, ColliderName);

        // The one box around the whole building would keep the player out
        if (hasOwnColliders && root.TryGetComponent(out BoxCollider box)) UnityEngine.Object.DestroyImmediate(box);

        if (!root.TryGetComponent(out ModelParts list)) list = root.AddComponent<ModelParts>();
        list.Set(parts.ToArray(), rooms.ToArray());
    }

    private static ModelPart CreatePart(Transform part, PartKind kind, Transform root, Transform[] all)
    {
        Vector3 Find(string ending)
        {
            Transform point = Array.Find(all, other => other.name == part.name + ending);
            if (point == null && NeedsPoint(kind, ending)) Debug.LogWarning($"{root.name} has no {part.name}{ending}.", root);
            return root.InverseTransformPoint(point != null ? point.position : part.position);
        }

        return new ModelPart
        {
            Name = part.name.Substring(part.name.IndexOf('_') + 1),
            Kind = kind,
            Part = part,
            Tip = Find("_Tip"),
            End = Find("_End"),
            Reach = kind == PartKind.Screen ? GetScreenReach(part) : GetReach(part)
        };
    }

    private static bool NeedsPoint(PartKind kind, string ending) => kind switch
    {
        PartKind.Lever or PartKind.Switch or PartKind.Cover => true,
        PartKind.Button or PartKind.Slider or PartKind.Move or PartKind.Door or PartKind.Plunger => ending == "_End",
        PartKind.Knob or PartKind.Needle or PartKind.Spin or PartKind.Key or PartKind.Selector => ending == "_Tip",
        _ => false
    };

    private static Vector2 GetReach(Transform part)
    {
        float size = 0.05f;
        foreach (MeshFilter mesh in part.GetComponentsInChildren<MeshFilter>())
        {
            Vector3 extents = Vector3.Scale(mesh.sharedMesh.bounds.extents, mesh.transform.lossyScale);
            size = Mathf.Max(size, Mathf.Min(Mathf.Abs(extents.x), 1f), Mathf.Min(Mathf.Abs(extents.y), 1f), Mathf.Min(Mathf.Abs(extents.z), 1f));
        }
        return new Vector2(size, size);
    }

    // Half its width and height. Its UV says which side is which.
    private static Vector2 GetScreenReach(Transform part)
    {
        Mesh mesh = part.GetComponentInChildren<MeshFilter>().sharedMesh;
        Vector3[] corners = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int Find(Func<Vector2, float> howFar)
        {
            int best = 0;
            for (int i = 1; i < uv.Length; i++)
                if (howFar(uv[i]) > howFar(uv[best])) best = i;
            return best;
        }
        // A tube is curved and a round one has no corners, so take three points far apart and work out how many metres
        // the whole picture is from there
        int corner = Find(point => -point.x - point.y), right = Find(point => point.x - point.y), top = Find(point => point.y - point.x);
        Vector3 wayRight = part.TransformPoint(corners[right]) - part.TransformPoint(corners[corner]), wayTop = part.TransformPoint(corners[top]) - part.TransformPoint(corners[corner]);
        Vector2 uvRight = uv[right] - uv[corner], uvTop = uv[top] - uv[corner];
        float area = uvRight.x * uvTop.y - uvRight.y * uvTop.x;
        Vector3 width = (wayRight * uvTop.y - wayTop * uvRight.y) / area, height = (wayTop * uvRight.x - wayRight * uvTop.x) / area;
        return new Vector2(width.magnitude, height.magnitude) * 0.5f;
    }

    private static void AddCollider(Transform part)
    {
        Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
        Bounds bounds = mesh.bounds;
        foreach (BoxCollider old in part.GetComponents<BoxCollider>()) UnityEngine.Object.DestroyImmediate(old);   // a wall with a doorway has several
        if (TryAddSlope(part, mesh)) return;
        BoxCollider box = part.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
    }

    // Stairs have a box that leans, but its lean is in the mesh and not in its transform. So it gets a child that is
    // turned, or the stairs would be a solid block. Stairs go on into the ground, so there is no edge to trip over.
    private static bool TryAddSlope(Transform part, Mesh mesh)
    {
        const float straight = 0.999f, intoGround = 0.45f, nearGround = 0.6f, narrow = 0.5f;
        Vector3 along = Vector3.zero, up = Vector3.zero;
        foreach (Vector3 normal in mesh.normals)
        {
            Vector3 way = part.TransformDirection(normal);
            if (way.y > up.y) up = way;
        }
        Vector3 own = part.InverseTransformDirection(up);
        float most = Mathf.Max(Mathf.Abs(own.x), Mathf.Abs(own.y), Mathf.Abs(own.z));
        if (most > straight || up.y < 0.5f) return false;   // it's flat, or its transform leans along
        foreach (Vector3 normal in mesh.normals)
        {
            Vector3 way = part.TransformDirection(normal);
            if (Mathf.Abs(Vector3.Dot(way, up)) < 0.01f && way.y < along.y) along = way;   // down along the slope
        }
        if (along == Vector3.zero) return false;

        Quaternion turn = Quaternion.LookRotation(along, up);
        Vector3 origin = part.position;
        Bounds box = new(Quaternion.Inverse(turn) * (part.TransformPoint(mesh.vertices[0]) - origin), Vector3.zero);
        foreach (Vector3 corner in mesh.vertices) box.Encapsulate(Quaternion.Inverse(turn) * (part.TransformPoint(corner) - origin));
        float foot = (origin + turn * new Vector3(0f, box.max.y, box.max.z)).y;
        if (foot < nearGround && box.size.x > narrow) box.max += Vector3.forward * intoGround;

        Transform slope = new GameObject(SlopeName).transform;
        slope.SetParent(part, false);
        slope.SetPositionAndRotation(origin + turn * box.center, turn);
        slope.gameObject.AddComponent<BoxCollider>().size = box.size / slope.lossyScale.x;
        return true;
    }

    private static void RemoveRenderer(Transform part)
    {
        if (part.TryGetComponent(out MeshRenderer renderer)) UnityEngine.Object.DestroyImmediate(renderer);
    }

    private static Bounds GetBounds(Transform part, Transform root)
    {
        Bounds own = part.GetComponent<MeshFilter>().sharedMesh.bounds;
        Bounds bounds = new(root.InverseTransformPoint(part.TransformPoint(own.center)), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
            bounds.Encapsulate(root.InverseTransformPoint(part.TransformPoint(corner)));
        }
        return bounds;
    }
}
