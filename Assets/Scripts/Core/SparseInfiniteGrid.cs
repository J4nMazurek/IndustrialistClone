using System;
using System.Collections.Generic;
using UnityEngine;

public class SparseInfiniteGrid<T>
{
    private readonly Dictionary<(int X, int Y), T> _cells = new();
    private readonly T _defaultValue;

    public SparseInfiniteGrid(T defaultValue = default!)
    {
        _defaultValue = defaultValue;
    }

    public T this[int x, int y]
    {
        get => _cells.TryGetValue((x, y), out var value) ? value : _defaultValue;
        set
        {
            if (EqualityComparer<T>.Default.Equals(value, _defaultValue))
                _cells.Remove((x, y));
            else
                _cells[(x, y)] = value;
        }
    }

    public bool HasCell(int x, int y) => _cells.ContainsKey((x, y));
    public int ActiveCount => _cells.Count;
}