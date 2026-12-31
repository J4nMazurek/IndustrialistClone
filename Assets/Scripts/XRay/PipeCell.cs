// One pipe as PipeArrows sees it, kept for as long as the pipe is there
public class PipeCell
{
    public readonly Pipe Pipe;
    public int Group;   // index in PipeArrows.Groups

    // Neighbours of the same kind by side, in the order of PipeSidesExtensions.Each. Null = none.
    public readonly PipeCell[] Beside = new PipeCell[4];
    public readonly PipeCell[] Joined = new PipeCell[4];   // only the ones it is joined to

    // The pipes in the same cell of a junction or fixture, by the side they run to
    public readonly PipeCell[] Crossing = new PipeCell[4];

    // Machine ports
    public PipeSides Ports;
    public PipeSides Outputs;   // the ones of those that are a machine's output
    public bool HasOutput;
    public bool HasInput;

    // Everywhere it should be drawn up to the edge of the cell
    public PipeSides OpenSides => joinedSides | Pipe.Connections | Ports;
    private PipeSides joinedSides;

    public bool HasChanged { get; private set; }   // since the last UpdateJoints
    private int lastState = -1;

    // What PipeArrows works out
    public PipeSides ArrowsOut;
    public PipeSides MovesIn;    // the way through, ports included. None in a dead end: nothing moves there.
    public PipeSides MovesOut;
    public float Step;           // goes up along the arrows, by 1 per cell where it can
    public bool HasStep;
    public bool IsAfterOutput;   // the arrows lead here from an output
    public bool IsBeforeInput;   // and on to an input

    // For PipeOrder
    public PipeCell Previous;    // the cells before and after it in the row
    public PipeCell Next;
    public long Rank;            // goes up along the row, to compare two cells quickly
    public PipeCell Parent;      // the next cell on the way to the closest port
    public PipeCell Root;        // the first cell on that way that is in the row, itself if it is
    public bool IsNearInput;     // the closest port is an input. Also true on the main line where there is no output.

    public PipeCell(Pipe pipe) => Pipe = pipe;

    public bool HasArrowIn
    {
        get
        {
            for (int i = 0; i < 4; i++)
                if (Joined[i] != null && Joined[i].ArrowsOut.Has(PipeSidesExtensions.Each[(i + 2) % 4])) return true;
            return false;
        }
    }

    public bool PointsTo(PipeCell next) => next.Rank > Rank;

    // Call it when Beside and the ports are up to date
    public bool UpdateJoints()
    {
        PipeSides joined = PipeSides.None;
        for (int i = 0; i < 4; i++)
        {
            PipeSides side = PipeSidesExtensions.Each[i];
            PipeCell next = Beside[i];
            // Normal pipes both know that they are joined. With a junction only the pipe inside it does.
            bool isJoined = next != null &&
                (Pipe.Connections.Has(side) || next.Pipe.Connections.Has(PipeSidesExtensions.Each[(i + 2) % 4]));
            Joined[i] = isJoined ? next : null;
            if (isJoined) joined |= side;
        }

        joinedSides = joined;
        int state = (int)joined | (int)Pipe.Connections << 4 | (int)Ports << 8 | (int)Outputs << 12 |
            (HasOutput ? 1 << 16 : 0) | (HasInput ? 1 << 17 : 0);
        HasChanged = state != lastState;
        lastState = state;
        return HasChanged;
    }
}
