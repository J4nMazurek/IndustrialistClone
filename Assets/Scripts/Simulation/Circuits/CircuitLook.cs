using UnityEngine;

// The colour and the name of a part on a circuit board, for the editor and the board in the world.
public static class CircuitLook
{
    public static Color32 GetColor(CircuitPart part)
    {
        if (part.IsChip) return new Color32(98, 58, 140, 255);
        if (!GateTypes.TryFind(part.Type, out GateType type)) return new Color32(226, 60, 50, 255);
        return type.Group switch
        {
            GateGroup.Logic => new Color32(10, 91, 168, 255),
            GateGroup.Memory => new Color32(163, 60, 102, 255),
            GateGroup.Time => new Color32(158, 82, 20, 255),
            GateGroup.Numbers => new Color32(0, 108, 72, 255),
            GateGroup.Bus => new Color32(62, 78, 96, 255),
            GateGroup.Board => part.IsInput ? new Color32(36, 96, 44, 255) : new Color32(140, 48, 36, 255),
            _ => new Color32(20, 22, 24, 255)
        };
    }

    // What the player called it goes before what it is. Lamps and displays show what they do instead.
    public static string GetName(CircuitPart part)
    {
        if (part.IsChip) return part.Chip;
        if (!GateTypes.TryFind(part.Type, out GateType type)) return "?";
        if (type.Group is GateGroup.Panel or GateGroup.Control or GateGroup.Meter) return "";
        return (part.IsInput || part.IsOutput) && part.Text.Length > 0 ? part.Text : type.GetFace(PartShape.Fill(type, part.Settings));
    }
}
