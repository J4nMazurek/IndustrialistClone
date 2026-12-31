using System;
using UnityEngine;

// What a fixture does with what comes in. The numbers are saved in the definitions, so add new ones at the end.
public enum FixtureKind { None, OneWay, Valve, Filter, Overflow, Splitter, Merger, Meter, HeatGate, Drain }

// The part of a BuildDefinition that is about pipe fixtures. Its ports are the Nodes of the building: first the way in,
// then straight on, then the sides.
[Serializable]
public class FixtureDefinition
{
    [field: SerializeField] public FixtureKind Kind { get; private set; }

    [field: Tooltip("The kind and tier of pipe it is for. Its ends are made of it.")]
    [field: SerializeField] public PipeDefinition Pipe { get; private set; }

    [field: Tooltip("The same fixture for other pipes. Only this one is in the build menu, and the tool takes the one that " +
        "fits the pipe under the cursor.")]
    [field: SerializeField] public BuildDefinition[] Versions { get; private set; } = Array.Empty<BuildDefinition>();

    // All of them, also itself. The same on every version, filled in by the BuildRegistry when the game starts.
    public BuildDefinition[] Family { get; internal set; } = Array.Empty<BuildDefinition>();
}
