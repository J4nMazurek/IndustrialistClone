using System.Collections.Generic;
using UnityEngine;

// Real pipes inside a building: the two lines of a Junction, or the ends of a Fixture. They belong to its Build and
// share its ID, so networks, speed, heat and the x-ray view treat them like any other pipe.
// Everything that looks at pipes goes through World.TryGetPipe with a direction, which also finds these.
public abstract class InnerPipes
{
    public IReadOnlyList<Pipe> Pipes => pipes;

    protected readonly List<Pipe> pipes = new();

    // The pipe in one of its cells with an open end on this side
    public bool TryGetPipe(Vector2Int cell, PipeSides side, out Pipe pipe)
    {
        foreach (Pipe own in pipes)
        {
            if (own.Position != cell || !own.Connections.Has(side)) continue;
            pipe = own;
            return true;
        }
        pipe = null;
        return false;
    }

    // True if everything this pipe is joined to is also joined to the building, so it can be placed on top of it
    public virtual bool CanReplace(World world, Pipe pipe)
    {
        PipeSides possible = PipeSides.None;
        foreach (Pipe own in pipes)
            if (own.Position == pipe.Position && own.Kind == pipe.Kind) possible |= own.Connections;

        return possible != PipeSides.None && (GetUsedSides(world, pipe) & ~possible) == PipeSides.None;
    }

    protected static PipeSides GetUsedSides(World world, Pipe pipe) =>
        pipe.Connections | world.GetPortSides(pipe.Position, pipe.Kind);

    // True if a line it would become part of is faster than it. The slowest pipe decides for the whole line.
    public bool SlowsDown(World world)
    {
        foreach (Pipe own in pipes)
            foreach (PipeSides side in PipeSidesExtensions.Each)
                if (world.TryGetNext(own, side, out Pipe next) && next.Definition.Speed > own.Definition.Speed) return true;
        return false;
    }

    // What was in the pipes it was placed on stays in the line
    public void TakeOver(IReadOnlyList<Pipe> replaced)
    {
        foreach (Pipe old in replaced)
        {
            Pipe heir = FindHeir(old);
            if (heir != null) heir.Network = old.Network;
        }
    }

    private Pipe FindHeir(Pipe old)
    {
        Pipe heir = null;
        foreach (Pipe own in pipes)
        {
            if (own.Position != old.Position || own.Kind != old.Kind) continue;
            if ((own.Connections & old.Connections) != PipeSides.None) return own;
            heir ??= own;
        }
        return heir;
    }

    // The other way round, when placing it is undone
    public void GiveBack(IReadOnlyList<Pipe> replaced)
    {
        foreach (Pipe old in replaced)
        {
            PipeNetwork held = new(old.Kind);
            held.Add(old);
            foreach (Pipe own in pipes)
                if (own.Position == old.Position && own.Kind == old.Kind) MoveContents(own, held);
            old.Network = held;
        }
    }

    // Moves the share of what is in the line that belongs to this one pipe
    protected static void MoveContents(Pipe pipe, PipeNetwork to)
    {
        if (pipe.Network != null) to.TakeOver(pipe.Network, 1);
        pipe.Network = null;
    }
}
