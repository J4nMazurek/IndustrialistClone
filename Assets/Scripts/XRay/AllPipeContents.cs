using System.Collections.Generic;

// The PipeContents of every pipe network. When the pipes change, it finds out which of the new networks goes
// on with which contents, so nothing jumps while the player builds.
public class AllPipeContents
{
    public List<PipeContents> All { get; } = new();   // the same order as the groups of PipeArrows

    private readonly PipeContentsSettings settings;
    private readonly PipeArrows pipes;
    private readonly Dictionary<int, (PipeContents contents, float step)> lastByPipe = new();
    private readonly HashSet<PipeContents> taken = new();
    private readonly List<(PipeContents contents, float cells)> shifts = new();

    public AllPipeContents(PipeArrows pipes, PipeContentsSettings settings)
    {
        this.pipes = pipes;
        this.settings = settings;
    }

    // A network goes on with what its oldest pipe that was there before showed.
    // If another network took that already, it was cut in two and this one gets a copy.
    public void Match()
    {
        All.Clear();
        foreach (PipeArrows.Group _ in pipes.Groups) All.Add(null);
        taken.Clear();
        shifts.Clear();
        foreach (PipeCell cell in pipes.Cells)
        {
            if (All[cell.Group] != null || !lastByPipe.TryGetValue(cell.Pipe.InstanceID, out var last)) continue;
            PipeContents contents = taken.Add(last.contents) ? last.contents : new PipeContents(last.contents);
            All[cell.Group] = contents;
            shifts.Add((contents, cell.Step - last.step));
        }
        // Only now, because the copies are made from what hasn't moved yet
        foreach ((PipeContents contents, float cells) in shifts) contents.Shift(cells);

        lastByPipe.Clear();
        foreach (PipeCell cell in pipes.Cells)
        {
            All[cell.Group] ??= new PipeContents(cell.Pipe.Kind, settings);
            lastByPipe.Add(cell.Pipe.InstanceID, (All[cell.Group], cell.Step));
        }
    }

    public void Update(float deltaTime)
    {
        for (int i = 0; i < All.Count; i++) All[i].Update(pipes.Groups[i].Oldest.Network, deltaTime);
    }

    // Instead of Update while the x-ray view is off
    public void Skip()
    {
        foreach (PipeContents contents in All) contents.Skip();
    }
}
