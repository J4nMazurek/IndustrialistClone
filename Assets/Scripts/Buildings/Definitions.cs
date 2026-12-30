using System;
using UnityEngine;

public enum ResourceKind { Item, Fluid }
public enum FluidLook { Liquid, Gas, Molten }   // the same order as in BlueprintShader
public enum NodeDirection { Input, Output }

// Where something is listed in the build menu and in the recipe book. The numbers are saved in the
// definitions, so add new ones at the end.
public enum BuildCategory { Power, Factory, Extractor, Logistics }
public enum BuildSection { Tier1, Tier2, Storage, PowerLines, Depots }
public enum ResourceGroup { Raw, Crushed, Metal, Parts, Materials, Fluids, Waste }

[CreateAssetMenu(
    fileName = "NewResourceDefinition",
    menuName = "Definitions/Resource"
)]
public class ResourceDefinition : ScriptableObject {
    public string Key;
    public string DisplayName;
    public Sprite Icon;
    public ResourceKind Kind;
    public ResourceGroup Group;
    public int MenuOrder;   // within its group
    [Tooltip("What it looks like inside the pipes in the x-ray view. A bit brighter than the real thing.")]
    public Color PipeColor = Color.white;
    [Tooltip("Only for fluids. Liquids are a stream, gases are puffs, and molten metal glows.")]
    public FluidLook PipeLook;

    [Header("Temperature in °C, only for fluids")]
    [Tooltip("What it is when it's made, unless the recipe says otherwise.")]
    public float Temperature = 18f;
    [Tooltip("What it's called when it is hot, like Hot Water. Empty = the same name.")]
    public string HotName;
    public Sprite HotIcon;
    public Color HotPipeColor = Color.white;

    public bool IsHot(float temperature) =>
        Kind == ResourceKind.Fluid && !string.IsNullOrEmpty(HotName) && temperature >= Heat.HotFrom;

    public string GetName(float temperature) => IsHot(temperature) ? HotName : DisplayName;

    public Sprite GetIcon(float temperature) => IsHot(temperature) && HotIcon != null ? HotIcon : Icon;
}

[Serializable]
public class NodeDefinition
{
    public NodeDirection Direction;
    public ResourceKind Kind;
    public int Capacity;
    public Vector2Int PipeCell;   // just outside the building, e.g. (-1, 1)

    public Vector2Int GetCell(Vector2Int size) => new(
        Mathf.Clamp(PipeCell.x, 0, size.x - 1),
        Mathf.Clamp(PipeCell.y, 0, size.y - 1)
    );

    public Vector2Int GetFacing(Vector2Int size) => PipeCell - GetCell(size);
}

// What is inside a node of a machine, or inside a pipe network
public class NodeState {
    public ResourceDefinition Resource;  // null = empty
    public int Amount;
    public float Temperature = Heat.Surroundings;   // only means something for fluids

    public void Add(ResourceDefinition resource, int amount, float temperature)
    {
        Temperature = Heat.Mix(Temperature, Amount, temperature, amount);
        Resource = resource;
        Amount += amount;
    }

    public void Remove(int amount)
    {
        Amount -= amount;
        if (Amount <= 0) Clear();
    }

    public void Clear()
    {
        Resource = null;
        Amount = 0;
        Temperature = Heat.Surroundings;
    }
}

[Serializable]
public struct ResourceAmount {
    public ResourceDefinition Resource;
    public int Amount;

    [Header("Inputs: °C it has to be, 0 = doesn't matter")]
    public float NeedsAbove;
    public float NeedsBelow;

    [Header("Outputs")]
    [Tooltip("°C it comes out at, 0 = the resource's own. If it is heated, this is the limit.")]
    public float Temperature;
    [Tooltip("Heats what went in by a random amount between X and Y.")]
    public Vector2 HeatsBy;

    public bool IsHeated => HeatsBy != Vector2.zero;

    // What to expect, for showing the recipe
    public float TypicalTemperature =>
        IsHeated ? Resource.Temperature + (HeatsBy.x + HeatsBy.y) * 0.5f
        : Temperature != 0f ? Temperature
        : NeedsAbove != 0f ? NeedsAbove
        : Resource.Temperature;

    public string Name => Resource.GetName(TypicalTemperature);
    public Sprite Icon => Resource.GetIcon(TypicalTemperature);
}
