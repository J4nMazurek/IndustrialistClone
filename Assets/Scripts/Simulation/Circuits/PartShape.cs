using System;
using System.Collections.Generic;
using UnityEngine;

public readonly struct CircuitPin
{
    public readonly string Key, Name;
    public readonly Vector2Int Offset;   // from the bottom-left corner of its part

    public CircuitPin(string key, string name, Vector2Int offset)
    {
        Key = key;
        Name = name;
        Offset = offset;
    }
}

// How big a part of a circuit is and where its pins are, in units of the board: inputs on the left, outputs on the
// right, two units apart. Follows from what it is and the size
// the player gave it, so it isn't saved.
public class PartShape
{
    public const int HeaderHeight = 2;
    private const int PinSpacing = 2, ChipWidth = 14, WideWidth = 10, NormalWidth = 6, SmallWidth = 4, ConnectionWidth = 8;
    private const int MostKnown = 5000;   // the sizes in a text of somebody else can be anything

    public Vector2Int Size { get; }
    public CircuitPin[] Inputs { get; }
    public CircuitPin[] Outputs { get; }
    public bool HasHeader { get; }   // the name is above the pins, because those have names too

    private static readonly Dictionary<(string type, int pins, Vector2Int size), PartShape> known = new();   // all gates of a kind are the same

    private PartShape(int width, int least, bool hasHeader, IReadOnlyList<(string key, string name)> inputs, IReadOnlyList<(string key, string name)> outputs)
    {
        int height = Mathf.Max(least, (Mathf.Max(inputs.Count, outputs.Count) + 1) * PinSpacing);
        Size = new Vector2Int(width, height + (hasHeader ? HeaderHeight : 0));
        HasHeader = hasHeader;
        Inputs = Place(inputs, 0);
        Outputs = Place(outputs, width);

        CircuitPin[] Place(IReadOnlyList<(string key, string name)> pins, int x)
        {
            CircuitPin[] placed = new CircuitPin[pins.Count];
            int top = height / 2 + pins.Count - 1;
            for (int i = 0; i < placed.Length; i++)
                placed[i] = new CircuitPin(pins[i].key, pins[i].name, new Vector2Int(x, top - i * PinSpacing));
            return placed;
        }
    }

    // On a control panel, where pins are only signals
    private PartShape(Vector2Int size) => (Size, Inputs, Outputs) = (size, Array.Empty<CircuitPin>(), Array.Empty<CircuitPin>());

    public RectInt GetArea(Vector2Int position) => new(position, Size);

    public bool TryFindPin(string key, bool isInput, out CircuitPin pin)
    {
        foreach (CircuitPin own in isInput ? Inputs : Outputs)
            if (own.Key == key)
            {
                pin = own;
                return true;
            }
        pin = default;
        return false;
    }

    public static PartShape Of(CircuitPart part, CircuitDesign design)
    {
        if (part.IsChip) return OfChip(design.Chips.TryGetValue(part.Chip, out CircuitDesign chip) ? chip : new CircuitDesign());
        if (!GateTypes.TryFind(part.Type, out GateType type)) return new PartShape(NormalWidth, 0, false, Array.Empty<(string, string)>(), Array.Empty<(string, string)>());

        if (type.PanelSize != default) return new PartShape(PartSize.Fit(type, type.PanelSize, part.Size));

        int pins = type.GetInputCount(Fill(type, part.Settings));
        Vector2Int wanted = type.CanResize() ? part.Size : Vector2Int.zero;
        if (known.TryGetValue((type.Key, pins, wanted), out PartShape shape)) return shape;
        (string, string)[] inputs = new (string, string)[part.IsInput ? 0 : pins], outputs = new (string, string)[part.IsOutput ? 0 : type.Outputs.Length];
        for (int i = 0; i < inputs.Length; i++) inputs[i] = (type.Inputs[i], type.Inputs[i]);
        for (int i = 0; i < outputs.Length; i++) outputs[i] = (type.Outputs[i], type.Outputs[i]);
        (int width, int height) = GetLeastSize(type, inputs.Length, outputs.Length);
        bool hasHeader = type.Group is not (GateGroup.Logic or GateGroup.Panel or GateGroup.Board) && (inputs.Length > 1 || outputs.Length > 1);
        shape = new PartShape(width, height, hasHeader, inputs, outputs);
        if (wanted != Vector2Int.zero)
        {
            Vector2Int size = PartSize.Fit(type, shape.Size, wanted);
            shape = new PartShape(size.x, size.y, hasHeader, inputs, outputs);
        }
        if (known.Count < MostKnown) known.Add((type.Key, pins, wanted), shape);
        return shape;
    }

    // The connections of the design inside it, with what the player called them. Their key is the number of that part.
    private static PartShape OfChip(CircuitDesign chip)
    {
        return new PartShape(ChipWidth, SmallWidth, true, GetPins(true), GetPins(false));

        List<(string, string)> GetPins(bool inputs) => chip.GetPins(inputs).ConvertAll(pin => (pin.Id.ToString(), pin.Text));
    }

    private static (int width, int height) GetLeastSize(GateType type, int inputs, int outputs) => type.Key switch
    {
        GateTypes.BoardInput or GateTypes.BoardOutput => (ConnectionWidth, SmallWidth),
        "Lamp" or "ColorLamp" or "Button" or "Switch" => (SmallWidth, SmallWidth),
        "Display" => (WideWidth, NormalWidth),
        "TextDisplay" => (ChipWidth + 2, WideWidth + 2),
        _ => (inputs > 1 && type.Group != GateGroup.Logic || outputs > 1 ? WideWidth : NormalWidth, NormalWidth)
    };

    // What was saved can be from before a setting was added
    public static float[] Fill(GateType type, float[] settings)
    {
        float[] all = type.GetUsualSettings();
        for (int i = 0; i < Math.Min(all.Length, settings.Length); i++) all[i] = type.Settings[i].Fit(settings[i]);
        return all;
    }
}
