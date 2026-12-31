using System;
using UnityEngine;

// How the parts of the machines move and light up in operate mode. On "Operating" in the Hierarchy.
[Serializable]
public class OperatingSettings
{
    [Tooltip("Metres. Machines further away stand still.")]
    [Min(5f)] public float Distance = 60f;
    [Tooltip("How quickly a handle or button follows, 1 = from one end to the other in a second.")]
    [Min(0.1f)] public float HandleSpeed = 9f;
    [Tooltip("The same for needles and moving parts.")]
    [Min(0.1f)] public float GaugeSpeed = 1f;
    [Tooltip("Turns per second of a pump at full speed.")]
    [Min(0f)] public float TurnSpeed = 2.5f;

    [Header("Doors")]
    [Tooltip("Metres from which a door opens for the player.")]
    [Min(0.5f)] public float DoorDistance = 3f;
    [Tooltip("1 = open in a second.")]
    [Min(0.1f)] public float DoorSpeed = 2.2f;

    [Header("Fire")]
    public FlameLook Flames = new();

    [Header("Lamps")]
    [Tooltip("The material of all lamps. Its glow gets the colour of the lamp.")]
    public Material LampMaterial;
    public Color Off = new(0.08f, 0.08f, 0.09f);
    [ColorUsage(false, true)] public Color White = new(2f, 1.9f, 1.7f);
    [ColorUsage(false, true)] public Color Green = new(0.1f, 2f, 0.5f);
    [ColorUsage(false, true)] public Color Amber = new(2.6f, 1.1f, 0.05f);
    [ColorUsage(false, true)] public Color Red = new(3f, 0.12f, 0.08f);
    [ColorUsage(false, true)] public Color Blue = new(0.1f, 0.8f, 2.6f);
    [Tooltip("How bright a lamp of any colour is, where the ones above have it in their colour.")]
    [Min(0f)] public float MixedGlow = 3f;
    [Min(0.1f)] public float BlinksPerSecond = 1.6f;

    private Material[] lampMaterials;   // one per colour, shared by all lamps

    public Material GetLampMaterial(LampColor color)
    {
        lampMaterials ??= new Material[Enum.GetValues(typeof(LampColor)).Length];
        ref Material material = ref lampMaterials[(int)color];
        if (material == null) material = CreateLamp(color);
        return material;
    }

    private Material CreateLamp(LampColor color)
    {
        Color glow = color switch
        {
            LampColor.White => White,
            LampColor.Green => Green,
            LampColor.Amber => Amber,
            LampColor.Red => Red,
            LampColor.Blue => Blue,
            _ => Color.black
        };
        Material material = new(LampMaterial) { name = $"Lamp {color}" };
        material.SetColor("_BaseColor", color == LampColor.Off ? Off : Color.Lerp(Off, glow / glow.maxColorComponent, 0.7f));
        material.SetColor("_EmissionColor", glow);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
        return material;
    }

    // For a lamp with a colour of its own
    public Material CreateLampMaterial() => new(LampMaterial) { name = "Lamp of any colour", globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission };

    public void Paint(Material material, Color color)
    {
        material.SetColor("_BaseColor", Color.Lerp(Off, color, 0.7f));
        material.SetColor("_EmissionColor", color.linear * MixedGlow);
    }

    public void Destroy()
    {
        if (lampMaterials == null) return;
        foreach (Material material in lampMaterials) UnityEngine.Object.Destroy(material);
        lampMaterials = null;
    }
}
