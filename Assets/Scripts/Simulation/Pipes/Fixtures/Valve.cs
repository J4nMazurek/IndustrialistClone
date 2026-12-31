// A piece of pipe the player can open and close. Open it is one pipe, so things can go both ways through it.
// Closed it is two loose ends, and the line comes apart into two.
public class Valve : Fixture
{
    private bool isClosed;

    public Valve(Build build) : base(build) => Join();

    public override int SettingCount => 2;
    public override bool IsClosed => isClosed;

    public override int Setting
    {
        get => isClosed ? 1 : 0;
        set
        {
            bool wantsClosed = value == 1;
            if (wantsClosed == isClosed) return;
            isClosed = wantsClosed;
            if (isClosed) Separate();
            else Join();
        }
    }

    public override Pipe GetEnd(int nodeIndex) => pipes[isClosed ? nodeIndex : 0];

    // Always with new pipes, because the x-ray view expects that the ends of a pipe in a building never change
    private void Join()
    {
        PipeSides sides = pipes[0].Connections | pipes[1].Connections;
        PipeNetwork held = new(pipes[0].Kind);
        held.Add(pipes[0]);
        foreach (Pipe pipe in pipes) MoveContents(pipe, held);
        pipes.Clear();
        AddPipe(sides).Network = held;
    }

    // What was in it stays on the side of the first port
    private void Separate()
    {
        PipeNetwork held = pipes[0].Network;
        pipes.Clear();
        for (int i = 0; i < Build.Definition.Nodes.Length; i++)
            AddPipe(GetSide(Build.Definition.Nodes[i]).Rotate(Build.Rotation));
        pipes[0].Network = held;
    }

    // The pipes of an open valve are one line, so nothing is handed over
    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) => 0;
}
