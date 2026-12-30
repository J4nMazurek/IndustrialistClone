using System;
using UnityEngine;

// How much of something a recipe needs or gives, and how hot
[Serializable]
public struct ResourceAmount
{
    public ResourceDefinition Resource;
    public int Amount;

    [Header("Inputs, only for fluids")]
    [Tooltip("°C it has to be at least. 0 = doesn't matter.")]
    public float NeedsAbove;
    [Tooltip("°C it has to stay under. 0 = doesn't matter.")]
    public float NeedsBelow;

    [Header("Outputs, only for fluids")]
    [Tooltip("°C it comes out at, 0 = the resource's own. If it is heated, this is the limit.")]
    public float Temperature;
    [Tooltip("Heats what went in by a random amount between X and Y.")]
    public Vector2 HeatsBy;

    public bool IsHeated => HeatsBy != Vector2.zero;

    // What to expect, for showing the recipe
    public float TypicalTemperature
    {
        get
        {
            if (IsHeated) return Resource.Temperature + (HeatsBy.x + HeatsBy.y) * 0.5f;
            if (Temperature != 0f) return Temperature;
            return NeedsAbove != 0f ? NeedsAbove : Resource.Temperature;
        }
    }

    public string Name => Resource.GetName(TypicalTemperature);
    public Sprite Icon => Resource.GetIcon(TypicalTemperature);
}
