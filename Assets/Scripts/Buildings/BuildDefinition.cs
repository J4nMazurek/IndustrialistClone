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

    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? name : DisplayName;

    public Vector2Int GetSize(int rotation) => rotation % 2 == 0
    ? Size
    : new Vector2Int(Size.y, Size.x);

    public int ID { get; internal set; }
}