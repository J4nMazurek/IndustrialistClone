using System;
using System.Collections.Generic;
using UnityEngine;

public class Build
{
    public BuildDefinition Definition { get; }

    public int DefinitionID => Definition.ID;

    public Vector2Int Position;

    public float ProductionProgress;
    
    public Build(BuildDefinition definition, Vector2Int position)
    {
        Definition = definition;
        Position = position;
    }
}