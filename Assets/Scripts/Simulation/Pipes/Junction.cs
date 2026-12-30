using System;
using System.Collections.Generic;
using UnityEngine;

// The inside of a junction: two short lines of pipe that cross without being joined. Belongs to its Build.
// Everything that looks at pipes goes through World.TryGetPipe with a side, which also finds these.
public class Junction
{
    public IReadOnlyList<Pipe> Pipes => pipes;   // the lower line first

    private readonly List<Pipe> pipes = new();

    public Junction(int instanceID, BuildDefinition definition, Vector2Int position, int rotation)
    {
        int length = definition.Size.x;
        for (int i = 0; i < length; i++) Add(definition.LowerPipe, new Vector2Int(i, length / 2), PipeSides.East, 1);
        for (int i = 0; i < length; i++) Add(definition.UpperPipe, new Vector2Int(length / 2, i), PipeSides.North, 2);

        void Add(PipeDefinition pipe, Vector2Int cell, PipeSides side, int level) => pipes.Add(new Pipe(
            instanceID, pipe, GridMath.ToWorldCell(cell, definition.Size, rotation, position), level)
        {
            Connections = (side | side.Opposite()).Rotate(rotation)
        });
    }

    // The pipe in one of its cells that runs along this side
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

    // True if this pipe goes straight on through the junction, so the junction can be placed on top of it.
    // Pipes that were joined where the lines cross come apart.
    public bool CanReplace(World world, Pipe pipe)
    {
        PipeSides possible = PipeSides.None;
        foreach (Pipe own in pipes)
            if (own.Position == pipe.Position && own.Kind == pipe.Kind) possible |= own.Connections;

        PipeSides used = pipe.Connections | world.GetPortSides(pipe.Position, pipe.Kind);
        bool isTurn = used.Count() == 2 && used != used.Opposite();
        return possible != PipeSides.None && !isTurn && (used & ~possible) == PipeSides.None;
    }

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
            foreach (PipeSides side in PipeSidesExtensions.Each)
            {
                if (!old.Connections.Has(side) || !TryGetPipe(old.Position, side, out Pipe own)) continue;
                own.Network = old.Network;
                break;
            }
    }

    // Catches setup mistakes when the game starts
    public static void Check(BuildDefinition definition)
    {
        Vector2Int size = definition.Size;
        if (size.x != size.y || size.x % 2 == 0)
            throw new InvalidOperationException($"{definition.name} is a junction, so it has to be square with a cell in the middle");

        Junction junction = new(0, definition, Vector2Int.zero, 0);
        foreach (NodeDefinition node in definition.Nodes)
        {
            Vector2Int cell = node.GetCell(size);
            bool fits = junction.TryGetPipe(cell, cell.Towards(node.PipeCell), out Pipe pipe) && pipe.Kind == node.Kind;
            if (!fits || node.Direction != NodeDirection.Through)
                throw new InvalidOperationException($"{definition.name} has a node at {node.PipeCell} that doesn't fit its pipes");
        }
    }
}
