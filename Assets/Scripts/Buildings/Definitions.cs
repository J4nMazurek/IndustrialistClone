using System;
using UnityEngine;

public enum ResourceKind { Item, Fluid }
public enum NodeDirection { Input, Output }

[CreateAssetMenu(
    fileName = "NewResourceDefinition",
    menuName = "Definitions/Resource"
)]
public class ResourceDefinition : ScriptableObject {
    public string Key;
    public string DisplayName;
    public Sprite Icon;
    public ResourceKind Kind;
}

[Serializable]
public class NodeDefinition
{
    public NodeDirection Direction;
    public ResourceKind Kind;
    public int Capacity;
    public Vector2Int PipeCell;   // just outside the building, e.g. (-1, 1)

    public Vector2Int GetCell(Vector2Int size) => new(
        Mathf.Clamp(PipeCell.x, 0, size.x - 1),
        Mathf.Clamp(PipeCell.y, 0, size.y - 1)
    );

    public Vector2Int GetFacing(Vector2Int size) => PipeCell - GetCell(size);
}

public class NodeState {
    public ResourceDefinition Resource;  // null = empty
    public int Amount;
}

[Serializable]
public struct ResourceAmount {
    public ResourceDefinition Resource;
    public int Amount;
}