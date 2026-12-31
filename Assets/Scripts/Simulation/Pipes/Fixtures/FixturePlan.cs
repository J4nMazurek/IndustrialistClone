using System.Collections.Generic;
using UnityEngine;

// Fixtures that are about to be placed together. They count as pipes for each other, so a whole row gets the tier of
// the pipe at its end. The preview and the placement both use this, so they always match.
public class FixturePlan
{
    private readonly Dictionary<Vector2Int, (BuildDefinition definition, int rotation)> fixtures = new();
    private readonly List<Vector2Int> cells = new();

    public void Clear()
    {
        fixtures.Clear();
        cells.Clear();
    }

    public void Add(BuildDefinition fixture, int rotation, Vector2Int cell)
    {
        if (fixtures.TryAdd(cell, (fixture, rotation))) cells.Add(cell);
    }

    // The version that will be placed here, after Fit
    public BuildDefinition Get(Vector2Int cell) => fixtures[cell].definition;

    public bool Has(Vector2Int cell) => fixtures.ContainsKey(cell);

    // The end of a planned fixture on this side
    public bool TryGet(Vector2Int cell, PipeSides side, out PipeDefinition pipe)
    {
        pipe = null;
        if (!fixtures.TryGetValue(cell, out var fixture)) return false;
        foreach (NodeDefinition node in fixture.definition.Nodes)
            if (FixtureVersions.GetSide(node, fixture.rotation) == side) pipe = fixture.definition.Fixture.Pipe;
        return pipe != null;
    }

    public void Fit(World world)
    {
        // A pipe it is placed on counts too
        foreach (Vector2Int cell in cells)
        {
            (BuildDefinition fixture, int rotation) = fixtures[cell];
            PipeDefinition own = fixture.Fixture.Pipe;
            if (world.TryGetPipe(cell, out Pipe under) && under.Kind == own.Kind && under.Definition.Tier > own.Tier)
                fixtures[cell] = (FixtureVersions.Find(fixture, own.Kind, under.Definition.Tier), rotation);
        }

        bool hasChanged = true;
        while (hasChanged)
        {
            hasChanged = false;
            foreach (Vector2Int cell in cells)
            {
                (BuildDefinition fixture, int rotation) = fixtures[cell];
                BuildDefinition fitting = FixtureVersions.Fit(world, fixture, rotation, cell, this);
                if (fitting == fixture) continue;
                fixtures[cell] = (fitting, rotation);
                hasChanged = true;
            }
        }
    }
}
