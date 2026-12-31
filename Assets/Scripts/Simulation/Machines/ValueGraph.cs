// The last 100 values of something, for a graph
public class ValueGraph
{
    public const int Length = 100;

    private readonly float[] values = new float[Length];
    private int next;

    public int Count { get; private set; }

    public void Add(float value)
    {
        values[next] = value;
        next = (next + 1) % Length;
        if (Count < Length) Count++;
    }

    // 0 is the newest
    public float GetPast(int steps) => values[((next - 1 - steps) % Length + Length) % Length];
}
