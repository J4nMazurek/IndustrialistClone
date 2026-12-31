using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Puts a LODGroup on every loose part of a building, so it isn't drawn when it is only a few pixels big. That is also
// how the parts that a clip hides by shrinking them stop costing anything. What a player uses or reads (buttons, screens,
// doors, manuals) is left out. Part of Fill Build Menu and of the import, after ModelPartsFinder.
public static class SmallParts
{
    // Share of the height of the screen below which a part isn't drawn. The LOD Bias of the quality level (2 on PC)
    // divides it, so this is about 3 pixels on a screen of 1080 high.
    private const float SmallestOnScreen = 0.006f;

    public static void Fill(BuildDefinition definition)
    {
        if (definition.Prefab == null || !IsAnyWrong(definition.Prefab)) return;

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

    public static void Fill(GameObject root)
    {
        HashSet<Transform> used = FindUsed(root);
        foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!IsLoosePart(root, part, used, out Mesh mesh))
            {
                if (part.TryGetComponent(out LODGroup old)) Object.DestroyImmediate(old);
                continue;
            }
            if (!part.TryGetComponent(out LODGroup group)) group = part.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(SmallestOnScreen, new Renderer[] { part }) });
            // Not RecalculateBounds: that goes wrong for a part that is shrunk to nothing in the prefab
            Vector3 size = mesh.bounds.size;
            group.localReferencePoint = mesh.bounds.center;
            group.size = Mathf.Max(size.x, size.y, size.z);
        }
    }

    private static bool IsAnyWrong(GameObject root)
    {
        HashSet<Transform> used = FindUsed(root);
        foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool hasGroup = part.TryGetComponent(out LODGroup group);
            if (!IsLoosePart(root, part, used, out Mesh mesh))
            {
                if (hasGroup) return true;
                continue;
            }
            if (!hasGroup) return true;
            LOD[] levels = group.GetLODs();
            bool isRight = levels.Length == 1 && Mathf.Approximately(levels[0].screenRelativeTransitionHeight, SmallestOnScreen)
                && group.localReferencePoint == mesh.bounds.center;
            if (!isRight) return true;
        }
        return false;
    }

    // The parts for operate mode, with everything that hangs on them
    private static HashSet<Transform> FindUsed(GameObject root)
    {
        HashSet<Transform> used = new();
        if (root.TryGetComponent(out ModelParts parts))
            foreach (ModelPart part in parts.Parts)
                if (part.Part != null) used.UnionWith(part.Part.GetComponentsInChildren<Transform>(true));
        return used;
    }

    // Not the building itself, not the invisible boxes to walk against, and nothing that a player uses
    private static bool IsLoosePart(GameObject root, MeshRenderer part, HashSet<Transform> used, out Mesh mesh)
    {
        mesh = part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        return mesh != null && part.enabled && !used.Contains(part.transform) && part.gameObject != root && !part.name.EndsWith("_Body") && !part.name.EndsWith("_Base");
    }
}
