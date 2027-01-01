using System;
using UnityEngine;

// Where a building is listed in the build menu. The numbers are saved in the definitions,
// so add new ones at the end. MenuSections has the order they are shown in and their names.
public enum BuildCategory { Power, Factory, Extractor, Logistics, Pipes, Logic, Sandbox }   // Sandbox only works in that mode
public enum BuildSection
{
    Tier1, Tier2, Storage, PowerLines, Depots, Junctions, Fixtures,
    Tier3, Metal, Goods, Oil, Chemistry, Nuclear, Products, Control, Sandbox, Air,
    Engines, Steam, SunAndWind, Batteries,
    Gates, Memory, Time, Numbers, Bus, Buttons, Sensors, Boards, Panels
}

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

    [field: Tooltip("How far into the game it is, from 1 to 3. The menu only shows it in sections about one subject, like Metal.")]
    [field: SerializeField, Range(1, 3)] public int Tier { get; private set; } = 1;

    [field: Tooltip("Not in the menu anymore. Factories that have one keep it.")]
    [field: SerializeField] public bool IsOld { get; private set; }

    [field: Tooltip("The manuals that lie in the building, one for every part of the model named Manual_... .")]
    [field: SerializeField] public ManualDefinition[] Manuals { get; private set; } = { };

    [field: Tooltip("Where the player can sit down and drive it. Empty for most buildings.")]
    [field: SerializeField] public SeatPlace Seat { get; private set; } = new();

    [field: Tooltip("Within its section, lowest first.")]
    [field: SerializeField] public int MenuOrder { get; private set; }

    [field: Tooltip("Dollars. Deleting it gives a part of that back.")]
    [field: SerializeField, Min(0)] public int Price { get; private set; }

    [field: Tooltip("Tools > Fill Build Menu fills it in if it is empty.")]
    [field: SerializeField] public Sprite Icon { get; private set; }

    [Header("Work")]
    [Tooltip("The ports for pipes. The inputs and outputs of a recipe use them in this order.")]
    public NodeDefinition[] Nodes;

    [Tooltip("With more than one it takes the recipe that fits what arrives.")]
    public RecipeDefinition[] Recipes;

    [field: SerializeField] public PowerDefinition Power { get; private set; } = new();

    [field: Tooltip("The percent of pollution it adds to the air for as long as it works. Less than 0 cleans the air.")]
    [field: SerializeField] public float Pollution { get; private set; }

    [field: Tooltip("For what isn't a recipe, like storing things. Empty for most buildings.")]
    [field: SerializeField] public BuildTaskDefinition Task { get; private set; }

    [field: Tooltip("Metres that a data cable to it can be long. 0 = the usual reach in Game Rules.")]
    [field: SerializeField, Min(0f)] public float DataReach { get; private set; }

    [field: Tooltip("The player can pick a resource for it, by clicking it or with the interact key. The game remembers it " +
        "in Build.Choice, and its Task does something with it.")]
    [field: SerializeField] public bool HasChoice { get; private set; }

    [field: Tooltip("What picking something does, for the panel to pick it in.")]
    [field: SerializeField] public string ChoiceHint { get; private set; }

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

    public bool IsSandbox => Category == BuildCategory.Sandbox;
    public bool IsJunction => LowerPipe != null && UpperPipe != null;
    public bool IsFixture => Fixture.Kind != FixtureKind.None;
    public bool HasInnerPipes => IsJunction || IsFixture;   // so it can be placed on top of a pipe

    // Whether something of this kind can go in or out. For the things to choose from.
    public bool Handles(ResourceKind kind) => Array.Exists(Nodes, node => node.Kind == kind);

    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? name : DisplayName;

    public Vector2Int GetSize(int rotation) => rotation % 2 == 0 ? Size : new Vector2Int(Size.y, Size.x);
}
