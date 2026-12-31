using System;
using System.Collections.Generic;
using UnityEngine;

// Where a building is listed in the build menu. The numbers are saved in the definitions,
// so add new ones at the end.
public enum BuildCategory { Power, Factory, Extractor, Logistics, Pipes }
public enum BuildSection { Tier1, Tier2, Storage, PowerLines, Depots, Junctions, Fixtures }

// Everything that is the same for every building of one kind.
// What a single placed building is doing is in Build.
[CreateAssetMenu(fileName = "NewBuildDefinition", menuName = "Definitions/Build")]
public class BuildDefinition : ScriptableObject
{
    [field: Tooltip("Has to be different for every building.")]
    [field: SerializeField] public string Key { get; private set; }

    [field: Tooltip("Empty = the name of this file.")]
    [field: SerializeField] public string DisplayName { get; private set; }

    [field: SerializeField] public GameObject Prefab { get; private set; }

    [field: Tooltip("In cells, before turning.")]
    [field: SerializeField] public Vector2Int Size { get; private set; } = Vector2Int.one;

    [field: Header("Build menu")]
    [field: Tooltip("One line about what it does, for buildings where the recipes don't tell.")]
    [field: SerializeField, TextArea(1, 3)] public string Description { get; private set; }

    [field: SerializeField] public BuildCategory Category { get; private set; } = BuildCategory.Factory;

    [field: SerializeField] public BuildSection Section { get; private set; }

    [field: Tooltip("Within its section, lowest first.")]
    [field: SerializeField] public int MenuOrder { get; private set; }

    [field: Tooltip("Tools > Fill Build Menu fills it in if it is empty.")]
    [field: SerializeField] public Sprite Icon { get; private set; }

    [Header("Work")]
    [Tooltip("The ports for pipes. The inputs and outputs of a recipe use them in this order.")]
    public NodeDefinition[] Nodes;

    [Tooltip("With more than one it takes the recipe that fits what arrives.")]
    public RecipeDefinition[] Recipes;

    [field: SerializeField] public PowerDefinition Power { get; private set; } = new();

    [field: Tooltip("For what isn't a recipe, like storing things. Empty for most buildings.")]
    [field: SerializeField] public BuildTaskDefinition Task { get; private set; }

    [field: Tooltip("The player picks a resource for it, like what a filter lets through. It is in Build.Choice.")]
    [field: SerializeField] public bool HasChoice { get; private set; }

    [field: Header("Junction, empty for everything else")]
    [field: Tooltip("The pipe that goes through from left to right.")]
    [field: SerializeField] public PipeDefinition LowerPipe { get; private set; }

    [field: Tooltip("The pipe that crosses it from front to back.")]
    [field: SerializeField] public PipeDefinition UpperPipe { get; private set; }

    [field: Header("Pipe fixture, None for everything else")]
    [field: SerializeField] public FixtureDefinition Fixture { get; private set; } = new();

    [field: Header("Look")]
    [field: Tooltip("Tools > Fill Build Menu fills them in from the model.")]
    [field: SerializeField] public BuildClips Clips { get; private set; } = new();

    [field: Tooltip("Smoke, steam, sparks and light while it works.")]
    [field: SerializeField] public BuildEffect[] Effects { get; private set; } = Array.Empty<BuildEffect>();

    public bool IsJunction => LowerPipe != null && UpperPipe != null;
    public bool IsFixture => Fixture.Kind != FixtureKind.None;
    public bool HasInnerPipes => IsJunction || IsFixture;   // so it can be placed on top of a pipe

    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? name : DisplayName;

    public Vector2Int GetSize(int rotation) => rotation % 2 == 0 ? Size : new Vector2Int(Size.y, Size.x);

    // World positions of the wire points with this voltage. Also for a building that isn't placed yet.
    public List<Vector3> GetWirePoints(Voltage voltage, int rotation, Vector2Int position)
    {
        Vector3 middle = GridMath.GetCenter(position, GetSize(rotation));
        Quaternion turn = GridMath.GetTurn(rotation);

        List<Vector3> points = new();
        foreach (WirePoint point in Power.Points)
            if (point.Voltage == voltage) points.Add(middle + turn * point.Position);
        return points;
    }
}
