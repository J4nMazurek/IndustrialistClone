using System;
using System.Collections.Generic;
using UnityEngine;

// One gate, chip or connection on a circuit board
public class CircuitPart
{
    public int Id;                // stays the same for as long as the part is there, wires and data cables use it
    public string Type = "";      // the key of a GateType, "" for a chip
    public string Chip = "";      // the name of the design inside it, in Chips of the design it is on
    public Vector2Int Position;   // bottom-left corner, see PartShape
    public Vector2Int Size;       // what the player made of it, zero = the usual size of its type, see PartSize
    public int Layer;             // for boards with more than one, always 0 for now
    public float[] Settings = { };
    public string Text = "";

    public bool IsChip => Chip.Length > 0;
    public bool IsInput => Type == GateTypes.BoardInput;
    public bool IsOutput => Type == GateTypes.BoardOutput;

    public CircuitPart Clone() => new()
    {
        Id = Id, Type = Type, Chip = Chip, Position = Position, Size = Size, Layer = Layer, Settings = (float[])Settings.Clone(), Text = Text
    };
}

// From an output of one part to an input of another. Pins are found by their key, see PartShape.
public class CircuitWire
{
    public int From, To;                       // the parts
    public string FromPin = "", ToPin = "";
    public List<Vector2Int> Corners = new();   // the ones that the player put in it, on its way from From to To

    public CircuitWire Clone() => new() { From = From, To = To, FromPin = FromPin, ToPin = ToPin, Corners = new List<Vector2Int>(Corners) };

    public bool IsSameAs(CircuitWire other) => From == other.From && To == other.To && FromPin == other.FromPin && ToPin == other.ToPin;
}

// What the player drew on a circuit board, or in a chip. It holds the design of every chip it uses, so it is complete on
// its own and can be given to somebody else. CircuitRunner makes it work.
public class CircuitDesign
{
    public const int UnitsPerCell = 8;   // the grid that parts and wires snap to is finer than the cells of a board

    public string Name = "";
    public int Size = 4;                 // cells from side to side
    public Vector2Int[] Plates;          // of a control panel, from the lowest to the highest, null = it is a circuit
    public List<CircuitPart> Parts = new();
    public List<CircuitWire> Wires = new();
    public Dictionary<string, CircuitDesign> Chips = new();   // by name

    public bool IsPanel => Plates != null;
    public int Units => Size * UnitsPerCell;

    // The plates of a panel lie above each other here
    public Vector2Int Area
    {
        get
        {
            if (!IsPanel) return new Vector2Int(Units, Units);
            Vector2Int area = Vector2Int.zero;
            foreach (Vector2Int plate in Plates) area = new Vector2Int(Math.Max(area.x, plate.x), area.y + plate.y);
            return area;
        }
    }

    public CircuitDesign Clone()
    {
        CircuitDesign copy = new() { Name = Name, Size = Size, Plates = Plates, Parts = Parts.ConvertAll(part => part.Clone()), Wires = Wires.ConvertAll(wire => wire.Clone()) };
        foreach ((string name, CircuitDesign chip) in Chips) copy.Chips.Add(name, chip);   // a chip is never changed, only replaced
        return copy;
    }

    public CircuitPart Find(int id) => Parts.Find(part => part.Id == id);

    public int GetNextId()
    {
        int highest = 0;
        foreach (CircuitPart part in Parts) highest = Math.Max(highest, part.Id);
        return highest + 1;
    }

    // Its connections to the outside from top to bottom, the way they are on a chip and in lists
    public List<CircuitPart> GetPins(bool inputs)
    {
        List<CircuitPart> pins = Parts.FindAll(part => inputs ? part.IsInput : part.IsOutput);
        pins.Sort((a, b) => a.Position.y != b.Position.y ? b.Position.y.CompareTo(a.Position.y)
            : a.Position.x != b.Position.x ? a.Position.x.CompareTo(b.Position.x) : a.Id.CompareTo(b.Id));
        return pins;
    }

    // A cover goes over something else, but not over another cover
    public bool IsFree(RectInt area, bool isCover = false, Predicate<CircuitPart> ignores = null)
    {
        Vector2Int whole = Area;
        if (area.xMin < 0 || area.yMin < 0 || area.xMax > whole.x || area.yMax > whole.y || IsOnSeam(area)) return false;
        foreach (CircuitPart part in Parts)
            if (ignores?.Invoke(part) != true && isCover == (part.Type == PanelTypes.Cover) && PartShape.Of(part, this).GetArea(part.Position).Overlaps(area)) return false;
        return true;
    }

    // Nothing can be on two plates of a panel at once
    private bool IsOnSeam(RectInt area)
    {
        int seam = 0;
        for (int i = 0; IsPanel && i < Plates.Length - 1; i++)
        {
            seam += Plates[i].y;
            if (area.yMin < seam && area.yMax > seam) return true;
        }
        return false;
    }

    // The room that the gates in it take with everything in its chips, but never more than one above the limit. Chips in chips can be
    // more than fits in a number.
    public int CountGates(int limit) => CountGates(limit, new Dictionary<CircuitDesign, int>());

    private int CountGates(int limit, Dictionary<CircuitDesign, int> known)
    {
        if (known.TryGetValue(this, out int count)) return count;
        foreach (CircuitPart part in Parts)
        {
            if (part.IsInput || part.IsOutput) continue;
            count += !part.IsChip ? PartPrices.GetRoom(part.Type) : Chips.TryGetValue(part.Chip, out CircuitDesign chip) ? chip.CountGates(limit, known) : 0;
            if (count > limit) break;
        }
        return known[this] = Math.Min(count, limit + 1);
    }

    // What all of its parts cost together, with everything in its chips: one that is used twice counts twice
    public long GetPrice() => GetPrice(new Dictionary<CircuitDesign, long>());

    private long GetPrice(Dictionary<CircuitDesign, long> known)
    {
        const long highest = 1_000_000_000_000_000;   // chips in chips in chips could be more than fits in a number
        if (known.TryGetValue(this, out long price)) return price;
        foreach (CircuitPart part in Parts)
        {
            price += !part.IsChip ? PartPrices.GetPrice(part.Type) : Chips.TryGetValue(part.Chip, out CircuitDesign chip) ? chip.GetPrice(known) : 0;
            price = Math.Min(price, highest);
        }
        return known[this] = price;
    }

    // Chips that nothing uses anymore don't have to come along
    public void DropUnusedChips()
    {
        HashSet<string> used = new();
        foreach (CircuitPart part in Parts)
            if (part.IsChip) used.Add(part.Chip);
        foreach (string name in new List<string>(Chips.Keys))
            if (!used.Contains(name)) Chips.Remove(name);
    }

    // Adds the design of a chip and returns the name it has here. Another chip with that name keeps its own.
    public string AddChip(CircuitDesign chip, string wantedName = null)
    {
        string text = CircuitText.Write(chip), wanted = wantedName ?? (chip.Name.Length > 0 ? chip.Name : "Chip"), name = wanted;
        for (int number = 2; Chips.TryGetValue(name, out CircuitDesign known); number++)
        {
            if (CircuitText.Write(known) == text) return name;
            name = $"{wanted} ({number})";
        }
        Chips.Add(name, chip);
        return name;
    }
}
