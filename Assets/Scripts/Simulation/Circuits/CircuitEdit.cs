using System.Collections.Generic;
using UnityEngine;

// What can be done to a circuit as a whole: taking parts out, putting others in and making a chip of them.
public static class CircuitEdit
{
    private const int Margin = 4;            // units around the parts in a new chip
    private const int PinHeight = 4, PinWidth = 8;

    public static void Remove(CircuitDesign design, ICollection<int> parts)
    {
        design.Parts.RemoveAll(part => parts.Contains(part.Id));
        RemoveLooseWires(design);
        design.DropUnusedChips();
    }

    // Also after a chip or a gate got other pins
    public static void RemoveLooseWires(CircuitDesign design) => design.Wires.RemoveAll(wire =>
        !CircuitRoute.TryGetPin(design, wire.From, wire.FromPin, false, out _, out _) ||
        !CircuitRoute.TryGetPin(design, wire.To, wire.ToPin, true, out _, out _));

    // A copy of some parts, the wires between them and the chips they need
    public static CircuitDesign Take(CircuitDesign design, ICollection<int> parts)
    {
        CircuitDesign taken = design.Clone();
        taken.Parts.RemoveAll(part => !parts.Contains(part.Id));
        taken.Wires.RemoveAll(wire => !parts.Contains(wire.From) || !parts.Contains(wire.To));
        taken.DropUnusedChips();
        return taken;
    }

    public static RectInt GetBox(CircuitDesign design)
    {
        if (design.Parts.Count == 0) return new RectInt();
        Vector2Int low = new(int.MaxValue, int.MaxValue), high = new(int.MinValue, int.MinValue);
        foreach (CircuitPart part in design.Parts)
        {
            RectInt area = PartShape.Of(part, design).GetArea(part.Position);
            low = Vector2Int.Min(low, area.min);
            high = Vector2Int.Max(high, area.max);
        }
        return new RectInt(low, high - low);
    }

    public static bool Fits(CircuitDesign design, CircuitDesign added, Vector2Int offset)
    {
        foreach (CircuitPart part in added.Parts)
            if (!design.IsFree(PartShape.Of(part, added).GetArea(part.Position + offset), part.Type == PanelTypes.Cover)) return false;
        return true;
    }

    // Returns the new numbers of the parts that came in
    public static List<int> Put(CircuitDesign design, CircuitDesign added, Vector2Int offset)
    {
        Dictionary<int, int> numbers = new();
        int next = design.GetNextId();
        foreach (CircuitPart part in added.Parts)
        {
            CircuitPart copy = part.Clone();
            copy.Position += offset;
            copy.Id = next++;
            if (copy.IsChip) copy.Chip = design.AddChip(added.Chips[part.Chip], part.Chip);
            numbers.Add(part.Id, copy.Id);
            design.Parts.Add(copy);
        }
        foreach (CircuitWire wire in added.Wires)
        {
            CircuitWire copy = wire.Clone();
            (copy.From, copy.To) = (numbers[wire.From], numbers[wire.To]);
            for (int i = 0; i < copy.Corners.Count; i++) copy.Corners[i] += offset;
            design.Wires.Add(copy);
        }
        return new List<int>(numbers.Values);
    }

    // Puts parts together in one chip that takes their place. Every wire that comes from outside gets an input in it,
    // and everything that somebody outside listens to an output. The connections of the board itself stay outside.
    public static bool TryMakeChip(CircuitDesign design, ICollection<int> selection, string name, out int chipId, out string problem)
    {
        chipId = 0;
        HashSet<int> parts = new(selection);
        parts.RemoveWhere(id => design.Find(id) is not { IsInput: false, IsOutput: false });
        problem = "Pick the gates first, by dragging a box around them";
        if (parts.Count == 0) return false;

        CircuitDesign chip = Take(design, parts);
        chip.Name = name;
        RectInt box = GetBox(chip);
        Vector2Int shift = new Vector2Int(PinWidth + 2 * Margin, Margin) - box.min;
        foreach (CircuitPart part in chip.Parts) part.Position += shift;
        foreach (CircuitWire wire in chip.Wires)
            for (int i = 0; i < wire.Corners.Count; i++) wire.Corners[i] += shift;

        // From what is outside to the number of its connection in the chip
        Dictionary<(int part, string pin), CircuitPart> inputs = new(), outputs = new();
        List<CircuitWire> outside = new();
        foreach (CircuitWire wire in design.Wires)
        {
            bool comesFromIn = parts.Contains(wire.From), goesIn = parts.Contains(wire.To);
            if (comesFromIn == goesIn)
            {
                if (!comesFromIn) outside.Add(wire);
                continue;
            }
            Dictionary<(int, string), CircuitPart> pins = goesIn ? inputs : outputs;
            if (!pins.TryGetValue((wire.From, wire.FromPin), out CircuitPart pin))
            {
                CircuitRoute.TryGetPin(design, goesIn ? wire.To : wire.From, goesIn ? wire.ToPin : wire.FromPin, goesIn, out Vector2Int place, out _);
                pin = new CircuitPart
                {
                    Id = chip.GetNextId(), Type = goesIn ? GateTypes.BoardInput : GateTypes.BoardOutput,
                    Text = GetPinName(design, wire, goesIn, chip), Position = new Vector2Int(goesIn ? 0 : 2 * PinWidth + box.width + 2 * Margin, place.y + shift.y - PinHeight / 2)
                };
                pins.Add((wire.From, wire.FromPin), pin);
                chip.Parts.Add(pin);
                if (!goesIn) chip.Wires.Add(new CircuitWire { From = wire.From, FromPin = wire.FromPin, To = pin.Id, ToPin = "In" });
            }
            if (goesIn) chip.Wires.Add(new CircuitWire { From = pin.Id, FromPin = "Out", To = wire.To, ToPin = wire.ToPin });
            CircuitWire rest = wire.Clone();
            rest.Corners.Clear();
            if (goesIn) rest.ToPin = pin.Id.ToString();
            else rest.FromPin = pin.Id.ToString();
            if (goesIn) rest.To = 0;   // until the chip has a number
            else rest.From = 0;
            if (!outside.Exists(other => other.IsSameAs(rest))) outside.Add(rest);
        }
        Spread(chip, true);
        Spread(chip, false);
        RectInt whole = GetBox(chip);
        chip.Size = Mathf.CeilToInt((float)Mathf.Max(whole.xMax, whole.yMax + Margin) / CircuitDesign.UnitsPerCell);

        CircuitDesign result = design.Clone();
        result.Parts.RemoveAll(part => parts.Contains(part.Id));
        CircuitPart made = new() { Id = design.GetNextId(), Chip = result.AddChip(chip) };
        if (!TryFindRoom(result, PartShape.Of(made, result).Size, Vector2Int.RoundToInt(box.center), out made.Position))
        {
            problem = "There is no room for the chip";
            return false;
        }
        result.Parts.Add(made);
        foreach (CircuitWire wire in outside)
        {
            if (wire.From == 0) wire.From = made.Id;
            if (wire.To == 0) wire.To = made.Id;
        }
        design.Parts = result.Parts;
        design.Wires = outside;
        design.Chips = result.Chips;
        design.DropUnusedChips();
        chipId = made.Id;
        return true;
    }

    // What the player called it outside, or else the name of the pin
    private static string GetPinName(CircuitDesign design, CircuitWire wire, bool goesIn, CircuitDesign chip)
    {
        CircuitPart other = design.Find(goesIn ? wire.From : wire.To);
        string name = (other.IsInput || other.IsOutput) && other.Text.Length > 0 ? other.Text : goesIn ? wire.ToPin : wire.FromPin, free = name;
        for (int number = 2; chip.Parts.Exists(part => (part.IsInput || part.IsOutput) && part.Text == free); number++) free = $"{name} {number}";
        return free;
    }

    // The connections of a new chip are one above the other, in the order of what they go to
    private static void Spread(CircuitDesign chip, bool inputs)
    {
        List<CircuitPart> pins = chip.GetPins(inputs);
        int lowest = 0;
        for (int i = pins.Count - 1; i >= 0; i--)
        {
            pins[i].Position.y = Mathf.Max(pins[i].Position.y, lowest);
            lowest = pins[i].Position.y + PinHeight;
        }
    }

    // As close as possible to where it should be
    public static bool TryFindRoom(CircuitDesign design, Vector2Int size, Vector2Int middle, out Vector2Int position)
    {
        Vector2Int wanted = middle - size / 2;
        for (int distance = 0; distance <= design.Units; distance++)
            for (int x = -distance; x <= distance; x++)
                for (int y = -distance; y <= distance; y += Mathf.Abs(x) == distance ? 1 : Mathf.Max(1, 2 * distance))
                {
                    position = wanted + new Vector2Int(x, y);
                    if (design.IsFree(new RectInt(position, size))) return true;
                }
        position = default;
        return false;
    }
}
