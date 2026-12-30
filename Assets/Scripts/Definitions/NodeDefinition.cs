using System;
using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end.
// Through is for junctions: things go in and come out on the other side.
public enum NodeDirection { Input, Output, Through }

// A port of a building
[Serializable]
public class NodeDefinition
{
    public NodeDirection Direction;
    public ResourceKind Kind;
    [Tooltip("At least what a recipe needs or gives in one job.")]
    public int Capacity;
    [Tooltip("The cell just outside the unturned building. (0, 0) is its bottom left cell, so (-1, 1) is left of the second row.")]
    public Vector2Int PipeCell;

    // The building's own cell behind it
    public Vector2Int GetCell(Vector2Int size) => new(
        Mathf.Clamp(PipeCell.x, 0, size.x - 1),
        Mathf.Clamp(PipeCell.y, 0, size.y - 1));
}
