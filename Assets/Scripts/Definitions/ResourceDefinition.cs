using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end
public enum ResourceKind { Item, Fluid }
public enum FluidLook { Liquid, Gas, Molten }   // the same order as in the shader that draws the pipes
public enum ResourceGroup { Raw, Crushed, Metal, Parts, Materials, Fluids, Waste, Nuclear, Goods }

// An item or a fluid.
// Hot Water and Hot Coolant are not resources of their own but names for a fluid that is hot.
[CreateAssetMenu(fileName = "NewResourceDefinition", menuName = "Definitions/Resource")]
public class ResourceDefinition : ScriptableObject
{
    public string Key;
    public string DisplayName;
    public Sprite Icon;
    [Tooltip("Different items can share a pipe, fluids can't.")]
    public ResourceKind Kind;
    [Tooltip("What a depot pays for one. 0 = nobody takes it. Less than 0 is waste: the player pays a depot to take it.")]
    public float Price;

    [Header("Recipe book")]
    public ResourceGroup Group;
    [Tooltip("Within its group, lowest first.")]
    public int MenuOrder;

    [Header("In the pipes")]
    [Tooltip("What it looks like inside the pipes in the x-ray view. A bit brighter than the real thing.")]
    public Color PipeColor = Color.white;
    [Tooltip("Only for fluids. Liquids are a stream, gases are puffs, and molten metal glows.")]
    public FluidLook PipeLook;

    [Header("Temperature in °C, only for fluids")]
    [Tooltip("What it is when it's made, unless the recipe says otherwise.")]
    public float Temperature = 18f;
    [Tooltip("What it's called when it is hot, like Hot Water. Empty = the same name.")]
    public string HotName;
    [Tooltip("How hot the Sandbox Dispenser gives it, for the one with the hot name.")]
    public float HotTemperature = 95f;
    [Tooltip("Empty = the same picture.")]
    public Sprite HotIcon;
    public Color HotPipeColor = Color.white;

    [Tooltip("The percent of pollution that 1000 of it add when they go into a drain or an incinerator. Something harmful that " +
        "one machine makes has to come to a few percent per minute, or throwing it away is the best thing to do with it.")]
    [Min(0f)] public float Pollution;

    public bool CanBeSold => Price > 0f;
    public bool IsWaste => Price < 0f;   // a depot takes it, and the player pays for that
    public bool HasHotVersion => Kind == ResourceKind.Fluid && !string.IsNullOrEmpty(HotName);

    public bool IsHot(float temperature) =>
        HasHotVersion && temperature >= GameRules.Heat.HotFrom;

    public string GetName(float temperature) => IsHot(temperature) ? HotName : DisplayName;

    public Sprite GetIcon(float temperature) => IsHot(temperature) && HotIcon != null ? HotIcon : Icon;
}
