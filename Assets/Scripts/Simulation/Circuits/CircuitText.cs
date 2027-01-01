using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

// A design as one line of text, to save it, copy it and give it to somebody else. What comes in can be from anybody, so
// everything is checked: a wrong or nasty text gives a problem to show and never anything else.
public static class CircuitText
{
    private const string BoardMark = "IND-BOARD-1:", PanelMark = "IND-PANEL-1:";
    private const int MostText = 4_000_000;       // letters
    private const int MostBytes = 40_000_000;     // after unpacking
    private const int MostParts = 40_000;         // in one design with all of its chips
    private const int MostSize = 256, MostNesting = CircuitRunner.MostNesting + 1, LongestName = 60;

    public static string Write(CircuitDesign design)
    {
        using MemoryStream stream = new();
        using (GZipStream packed = new(stream, System.IO.Compression.CompressionLevel.Optimal, true))
        using (BinaryWriter writer = new(packed, Encoding.UTF8)) SaveFormat.Write(writer, ToData(design));
        return (design.IsPanel ? PanelMark : BoardMark) + Convert.ToBase64String(stream.ToArray());
    }

    public static bool TryRead(string text, out CircuitDesign design, out string problem)
    {
        design = null;
        text = text?.Trim() ?? "";
        bool isPanel = text.StartsWith(PanelMark);
        if (!isPanel && !text.StartsWith(BoardMark))
        {
            problem = text.StartsWith("IND-") ? "This is from another version of the game" : "This isn't a circuit board or a control panel";
            return false;
        }
        problem = "The text is damaged, copy it again as a whole";
        if (text.Length > MostText) return false;
        try
        {
            using MemoryStream stream = new(Convert.FromBase64String(text.Substring((isPanel ? PanelMark : BoardMark).Length)));
            using GZipStream packed = new(stream, CompressionMode.Decompress);
            using BinaryReader reader = new(new LimitedStream(packed, MostBytes), Encoding.UTF8);
            int parts = 0;
            design = FromData((Dictionary<string, object>)SaveFormat.Read(reader), 0, ref parts);
            if (isPanel) design.Plates = Array.Empty<Vector2Int>();   // which ones is up to the panel it goes on
            problem = null;
            return true;
        }
        catch (Exception exception) when (SaveFiles.IsFileProblem(exception) || exception is KeyNotFoundException or OverflowException or NullReferenceException)
        {
            design = null;
            return false;
        }
    }

    // ---- To plain data and back ----

    private static Dictionary<string, object> ToData(CircuitDesign design)
    {
        List<object> parts = new(), wires = new(), chips = new();
        foreach (CircuitPart part in design.Parts)
        {
            Dictionary<string, object> data = new() { { "Id", part.Id }, { "X", part.Position.x }, { "Y", part.Position.y } };
            data.Add(part.IsChip ? "Chip" : "Type", part.IsChip ? part.Chip : part.Type);
            if (part.Size != Vector2Int.zero)
            {
                data.Add("W", part.Size.x);
                data.Add("H", part.Size.y);
            }
            if (part.Layer != 0) data.Add("Layer", part.Layer);
            if (part.Text.Length > 0) data.Add("Text", part.Text);
            if (part.Settings.Length > 0) data.Add("Settings", new List<object>(Array.ConvertAll(part.Settings, value => (object)value)));
            parts.Add(data);
        }
        foreach (CircuitWire wire in design.Wires)
        {
            Dictionary<string, object> data = new() { { "From", wire.From }, { "FromPin", wire.FromPin }, { "To", wire.To }, { "ToPin", wire.ToPin } };
            List<object> corners = new();
            foreach (Vector2Int corner in wire.Corners)
            {
                corners.Add(corner.x);
                corners.Add(corner.y);
            }
            if (corners.Count > 0) data.Add("Corners", corners);
            wires.Add(data);
        }
        List<string> names = new(design.Chips.Keys);
        names.Sort(StringComparer.Ordinal);   // so the same design always gives the same text
        foreach (string name in names) chips.Add(new Dictionary<string, object> { { "Name", name }, { "Design", ToData(design.Chips[name]) } });
        return new Dictionary<string, object> { { "Name", design.Name }, { "Size", design.Size }, { "Parts", parts }, { "Wires", wires }, { "Chips", chips } };
    }

    private static CircuitDesign FromData(Dictionary<string, object> data, int depth, ref int partCount)
    {
        if (depth > MostNesting) throw new InvalidDataException();
        CircuitDesign design = new() { Name = GetText(data, "Name", LongestName), Size = Mathf.Clamp(GetWhole(data, "Size"), 1, MostSize) };
        foreach (object item in (List<object>)data["Chips"])
        {
            Dictionary<string, object> chip = (Dictionary<string, object>)item;
            design.Chips[GetText(chip, "Name", LongestName + 10)] = FromData((Dictionary<string, object>)chip["Design"], depth + 1, ref partCount);
        }

        HashSet<int> ids = new();
        foreach (object item in (List<object>)data["Parts"])
        {
            if (++partCount > MostParts) throw new InvalidDataException();
            Dictionary<string, object> saved = (Dictionary<string, object>)item;
            CircuitPart part = new()
            {
                Id = GetWhole(saved, "Id"), Position = new Vector2Int(GetWhole(saved, "X"), GetWhole(saved, "Y")),
                Chip = GetText(saved, "Chip", LongestName + 10), Type = GetText(saved, "Type", LongestName),
                Layer = saved.ContainsKey("Layer") ? GetWhole(saved, "Layer") : 0, Text = GetText(saved, "Text", Gate.LongestText)
            };
            bool isKnown = part.IsChip ? design.Chips.ContainsKey(part.Chip) : GateTypes.TryFind(part.Type, out _);
            if (!isKnown || part.Id <= 0 || !ids.Add(part.Id)) continue;   // a gate of a newer version is left out
            if (saved.TryGetValue("Settings", out object settings)) part.Settings = ((List<object>)settings).ConvertAll(Convert.ToSingle).ToArray();
            if (saved.ContainsKey("W") && saved.ContainsKey("H")) part.Size = new Vector2Int(GetWhole(saved, "W"), GetWhole(saved, "H"));
            else if (part.Type == PanelTypes.Label && part.Settings.Length > 0) part.Size = new Vector2Int(Mathf.RoundToInt(part.Settings[0]), 1);   // from before parts had a size
            if (!part.IsChip && GateTypes.TryFind(part.Type, out GateType type)) part.Settings = PartShape.Fill(type, part.Settings);
            part.Size = PartSize.Clean(part, design);
            design.Parts.Add(part);
        }
        foreach (object item in (List<object>)data["Wires"])
        {
            Dictionary<string, object> saved = (Dictionary<string, object>)item;
            CircuitWire wire = new()
            {
                From = GetWhole(saved, "From"), To = GetWhole(saved, "To"),
                FromPin = GetText(saved, "FromPin", LongestName), ToPin = GetText(saved, "ToPin", LongestName)
            };
            if (!ids.Contains(wire.From) || !ids.Contains(wire.To)) continue;
            if (saved.TryGetValue("Corners", out object corners))
            {
                List<int> numbers = ((List<object>)corners).ConvertAll(Convert.ToInt32);
                for (int i = 0; i + 1 < numbers.Count; i += 2) wire.Corners.Add(new Vector2Int(numbers[i], numbers[i + 1]));
            }
            design.Wires.Add(wire);
        }
        return design;
    }

    private static int GetWhole(Dictionary<string, object> data, string name) => Convert.ToInt32(data[name]);

    private static string GetText(Dictionary<string, object> data, string name, int longest)
    {
        string text = data.TryGetValue(name, out object value) ? (string)value ?? "" : "";
        return text.Length <= longest ? text : text.Substring(0, longest);
    }

    // A few letters can unpack into more than fits in memory
    private class LimitedStream : Stream
    {
        private readonly Stream inside;
        private int left;

        public LimitedStream(Stream inside, int most) => (this.inside, left) = (inside, most);

        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = inside.Read(buffer, offset, count);
            left -= read;
            return left >= 0 ? read : throw new InvalidDataException();
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
