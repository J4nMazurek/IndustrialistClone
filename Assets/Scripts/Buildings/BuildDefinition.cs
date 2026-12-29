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

    [field: Header("Build menu")]
    [field: SerializeField]
    public BuildCategory Category { get; private set; } = BuildCategory.Factory;

    [field: SerializeField]
    public BuildSection Section { get; private set; }

    [field: SerializeField]
    public int MenuOrder { get; private set; }   // within its section

    [field: SerializeField]
    public Sprite Icon { get; private set; }

    [field: SerializeField]
    public NodeDefinition[] Nodes;

    [field: SerializeField]
    public RecipeDefinition[] Recipes;

    [field: SerializeField]
    public PowerDefinition Power { get; private set; } = new();

    [field: SerializeField]
    public BuildClips Clips { get; private set; } = new();

    [field: Tooltip("Smoke, steam, sparks and light while it works.")]
    [field: SerializeField]
    public BuildEffect[] Effects { get; private set; } = System.Array.Empty<BuildEffect>();

    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? name : DisplayName;

    public Vector2Int GetSize(int rotation) => rotation % 2 == 0
    ? Size
    : new Vector2Int(Size.y, Size.x);

    // World positions of the wire points with this voltage. Also for a building that isn't placed yet.
    public List<Vector3> GetWirePoints(Voltage voltage, int rotation, Vector2Int position)
    {
        Vector2Int size = GetSize(rotation);
        Vector3 middle = new(position.x + size.x * 0.5f, 0f, position.y + size.y * 0.5f);
        Quaternion turn = Quaternion.Euler(0f, rotation * 90f, 0f);

        List<Vector3> points = new();
        foreach (WirePoint point in Power.Points)
            if (point.Voltage == voltage) points.Add(middle + turn * point.Position);
        return points;
    }

    public int ID { get; internal set; }
}