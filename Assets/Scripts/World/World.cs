using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class World
{
    public SparseInfiniteGrid<int> Buildings { get; } = new(0);
    public Dictionary<int, Build> BuildInstances { get; } = new();
}