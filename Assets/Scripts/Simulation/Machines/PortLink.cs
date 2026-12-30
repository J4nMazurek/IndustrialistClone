// An output that touches the input of another machine. Hands things over without a pipe.
public class PortLink
{
    private readonly Build from;
    private readonly int output;
    private readonly Build to;
    private readonly int input;

    public PortLink(Build from, int output, Build to, int input)
    {
        this.from = from;
        this.output = output;
        this.to = to;
        this.input = input;
    }

    public void Tick()
    {
        NodeState waiting = from.Nodes[output];

        // In first, then out: only what the other machine accepts may leave this one
        int accepted = to.Insert(input, waiting.Resource, waiting.Amount, waiting.Temperature);
        from.Extract(output, accepted, out _, out _);
    }
}