using System;
using UnityEngine;

// The inside of a junction: two short lines of pipe that cross without being joined.
public class Junction : InnerPipes
{
    public Junction(int instanceID, BuildDefinition definition, Vector2Int position, int rotation)
    {
        // The lower line first
        int length = definition.Size.x;
        for (int i = 0; i < length; i++) Add(definition.LowerPipe, new Vector2Int(i, length / 2), PipeSides.East, 1);
        for (int i = 0; i < length; i++) Add(definition.UpperPipe, new Vector2Int(length / 2, i), PipeSides.North, 2);

        void Add(PipeDefinition pipe, Vector2Int cell, PipeSides side, int level) => pipes.Add(new Pipe(
            instanceID, pipe, GridMath.ToWorldCell(cell, definition.Size, rotation, position), level)
        {
            Connections = (side | side.Opposite()).Rotate(rotation)
        });
    }

    // Only pipes that go straight on. Ones that were joined where the lines cross come apart.
    public override bool CanReplace(World world, Pipe pipe)
    {
        PipeSides used = GetUsedSides(world, pipe);
        bool isTurn = used.Count() == 2 && used != used.Opposite();
        return !isTurn && base.CanReplace(world, pipe);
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
