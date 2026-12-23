using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewBuildDefinition",
    menuName = "Definitions/Build"
)]
public class BuildDefinition : ScriptableObject
{
    [field: SerializeField]
    public string Key { get; private set; }

    [field: SerializeField]
    public string DisplayName { get; private set; }

    [field: SerializeField]
    public GameObject Prefab { get; private set; }

    [field: SerializeField]
    public Vector2Int Size { get; private set; } = Vector2Int.one;

    [field: SerializeField]
    public NodeDefinition[] Nodes;

    [field: SerializeField]
    public RecipeDefinition[] Recipes;

    public Vector2Int GetSize(int rotation) => rotation % 2 == 0
    ? Size
    : new Vector2Int(Size.y, Size.x);

    public int ID { get; internal set; }

#if UNITY_EDITOR
    // Warns when the grid footprint doesn't match the model, e.g. Size (2,4) on a model that is 4 wide.
    // Size.x must match the model's world X extent and Size.y its Z extent at rotation 0.
    private void OnValidate()
    {
        if (Prefab == null) return;

        bool found = false;
        Bounds bounds = default;
        foreach (MeshFilter filter in Prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Bounds local = filter.sharedMesh.bounds;
            Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 point = toWorld.MultiplyPoint3x4(corner);
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                else bounds.Encapsulate(point);
            }
        }
        if (!found) return;

        Vector2Int modelSize = new(Mathf.RoundToInt(bounds.size.x), Mathf.RoundToInt(bounds.size.z));
        if (modelSize != Size)
            Debug.LogWarning($"{name}: Size is {Size} but the model is about {modelSize} (X by Z). " +
                (modelSize == new Vector2Int(Size.y, Size.x) ? "They are swapped. " : "") +
                "Placement checks use Size, so they won't match what you see.", this);
    }
#endif
}