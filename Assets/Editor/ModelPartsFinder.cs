using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Part of Tools > Fill Build Menu. Finds the parts of a building that do something in operate mode by their names,
// like Lever_Feed or Screen_Main, and lists them on the prefab (ModelParts). Boxes named COL_ become colliders and
// boxes named INSIDE_ become rooms, so the player can walk into the building.
public static class ModelPartsFinder
{
    private const string ColliderName = "COL_", RoomName = "INSIDE_";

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

    private static bool HasParts(Transform root)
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
        PartKind.Lever or PartKind.Switch => true,
        PartKind.Button or PartKind.Slider or PartKind.Move or PartKind.Door => ending == "_End",
        PartKind.Knob or PartKind.Needle or PartKind.Spin => ending == "_Tip",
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
        Vector3 corner = Vector3.zero, right = Vector3.zero, top = Vector3.zero;
        for (int i = 0; i < uv.Length; i++)
        {
            Vector3 point = part.TransformPoint(corners[i]);
            if (uv[i].x < 0.5f && uv[i].y < 0.5f) corner = point;
            else if (uv[i].x > 0.5f && uv[i].y < 0.5f) right = point;
            else if (uv[i].x < 0.5f) top = point;
        }
        return new Vector2(Vector3.Distance(corner, right), Vector3.Distance(corner, top)) * 0.5f;
    }

    private static void AddCollider(Transform part)
    {
        Bounds bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
        if (!part.TryGetComponent(out BoxCollider box)) box = part.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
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
