using System.Collections.Generic;

// A grid without edges that only remembers the cells that aren't empty
public class SparseInfiniteGrid<T>
{
    private readonly Dictionary<(int X, int Y), T> cells = new();
    private readonly T empty;

    public SparseInfiniteGrid(T empty) => this.empty = empty;

    public T this[int x, int y]
    {
        get => cells.TryGetValue((x, y), out T value) ? value : empty;
        set
        {
            if (EqualityComparer<T>.Default.Equals(value, empty)) cells.Remove((x, y));
            else cells[(x, y)] = value;
        }
    }
}
