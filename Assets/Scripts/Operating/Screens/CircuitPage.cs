using System;
using System.Collections.Generic;
using UnityEngine;

// The plate of a circuit board in the factory: the real circuit, with wires that light up. The same as in the editor,
// but drawn dot by dot. What never changes is drawn once and kept.
public class CircuitPage : ScreenPage
{
    private const int MostDots = 1024;          // from side to side
    private const int LeastForText = 3;         // dots per unit
    private const float BigRefreshTime = 0.5f;
    private const int BigBoard = 256;           // units
    private const int LeastDigits = 4, MostDigits = 10, MostText = 16;
    private const float DigitWidth = 0.76f;     // of its height

    private static readonly Color32 Plate = new(10, 44, 40, 255), Lines = new(18, 62, 58, 255), Off = new(96, 116, 104, 255), On = new(150, 235, 60, 255),
        Number = new(255, 168, 44, 255), Border = new(6, 10, 10, 255), Pin = new(214, 190, 120, 255), Bright = new(240, 244, 240, 255);

    private readonly BoardTask task;
    private readonly List<Vector2Int> route = new();
    private readonly List<(List<Vector2Int> points, int node, int output)> wires = new();
    private readonly List<(CircuitPart part, RectInt area, int node)> faces = new();   // lamps and displays
    private readonly List<RectInt> areas = new();   // of all parts
    private readonly List<float> shown = new(), now = new();
    private CircuitDesign design;
    private Color32[] ground;       // the plate with all parts
    private int unit;               // dots

    public CircuitPage(BoardTask task) => this.task = task;

    private int Units => task.Design.Units;

    public override float RefreshTime => Units >= BigBoard ? BigRefreshTime : 0f;

    public override float GetDotSize(Vector2 size) => size.x / (Units * GetDotsPerUnit());

    private int GetDotsPerUnit() => Mathf.Clamp(MostDots / Units, 2, 8);

    // Most boards stand still most of the time
    public override bool HasChanged
    {
        get
        {
            if (design != task.Design) return true;
            ReadValues();
            if (now.Count != shown.Count) return true;
            for (int i = 0; i < now.Count; i++)
                if (now[i] != shown[i]) return true;
            return false;
        }
    }

    protected override void Draw()
    {
        if (design != task.Design || ground == null || ground.Length != Canvas.Dots.Length) DrawGround();
        Array.Copy(ground, Canvas.Dots, ground.Length);
        ReadValues();
        shown.Clear();
        shown.AddRange(now);

        int thick = Mathf.Max(1, unit / 3);
        foreach ((List<Vector2Int> points, int node, int output) in wires)
        {
            float value = GetOut(node, output);
            Color32 color = value == 0f ? Off : value == 1f ? On : Number;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2Int a = ToDots(points[i - 1]), b = ToDots(points[i]);
                Canvas.Fill(Mathf.Min(a.x, b.x) - thick / 2, Mathf.Min(a.y, b.y) - thick / 2, Mathf.Abs(a.x - b.x) + thick, Mathf.Abs(a.y - b.y) + thick, color);
            }
        }
        // The parts lie on top of the wires
        foreach (RectInt area in areas)
            for (int row = area.yMin; row < area.yMax; row++)
            {
                int start = (Canvas.Height - 1 - row) * Canvas.Width + area.xMin;
                Array.Copy(ground, start, Canvas.Dots, start, area.width);
            }
        foreach ((CircuitPart part, RectInt area, int node) in faces) DrawFace(task.Runner.GetGate(node), area);
    }

    private void ReadValues()
    {
        now.Clear();
        foreach ((_, int node, int output) in wires) now.Add(GetOut(node, output));
        foreach ((_, _, int node) in faces)
        {
            now.AddRange(task.Runner.GetGate(node).In);
            now.AddRange(task.Runner.GetGate(node).Memory);
            now.AddRange(task.Runner.GetGate(node).Out);   // a button that is let go
        }
    }

    private float GetOut(int node, int output) => node < 0 ? 0f : task.Runner.GetGate(node).Out[output];

    private Vector2Int ToDots(Vector2Int place) => new(place.x * unit, Canvas.Height - place.y * unit);

    // ---- Once for every change of the design ----

    private void DrawGround()
    {
        design = task.Design;
        unit = GetDotsPerUnit();
        wires.Clear();
        faces.Clear();
        areas.Clear();
        Canvas.Clear(Plate);
        for (int i = 0; i <= Units; i += CircuitDesign.UnitsPerCell)
        {
            Canvas.Fill(i * unit, 0, 1, Canvas.Height, Lines);
            Canvas.Fill(0, Canvas.Height - i * unit, Canvas.Width, 1, Lines);
        }

        CircuitRunner.Instance root = task.Runner.Root;
        foreach (CircuitPart part in design.Parts)
        {
            PartShape shape = PartShape.Of(part, design);
            Vector2Int corner = ToDots(part.Position + new Vector2Int(0, shape.Size.y));
            RectInt area = new(corner, shape.Size * unit);
            DrawPart(part, shape, area);
            areas.Add(area);
            if (root.Gates.TryGetValue(part.Id, out int node) && task.Runner.GetGate(node).Type.Group == GateGroup.Panel) faces.Add((part, area, node));
        }
        ground = (Color32[])Canvas.Dots.Clone();

        foreach (CircuitWire wire in design.Wires)
        {
            if (!CircuitRoute.TryFill(design, wire, route)) continue;
            (int node, int output) = FindSource(root, wire);
            wires.Add((new List<Vector2Int>(route), node, output));
        }
    }

    private (int node, int output) FindSource(CircuitRunner.Instance root, CircuitWire wire)
    {
        if (root.Chips.TryGetValue(wire.From, out CircuitRunner.Instance chip))
            return int.TryParse(wire.FromPin, out int inside) && chip.Gates.TryGetValue(inside, out int pin) ? (pin, 0) : (-1, 0);
        if (!root.Gates.TryGetValue(wire.From, out int node)) return (-1, 0);
        int output = Array.IndexOf(task.Runner.GetGate(node).Type.Outputs, wire.FromPin);
        return output >= 0 ? (node, output) : (-1, 0);
    }

    private void DrawPart(CircuitPart part, PartShape shape, RectInt area)
    {
        Canvas.Fill(area.x, area.y, area.width, area.height, Border);
        Canvas.Fill(area.x + 1, area.y + 1, area.width - 2, area.height - 2, CircuitLook.GetColor(part));
        foreach (CircuitPin pin in shape.Inputs) DrawPin(pin);
        foreach (CircuitPin pin in shape.Outputs) DrawPin(pin);
        if (unit < LeastForText) return;

        string name = CircuitLook.GetName(part);
        if (Canvas.Measure(name) > area.width - 2 && part.Type == "Keeper") name = "KEEP";
        int size = Mathf.Clamp((area.width - unit) / Mathf.Max(1, Canvas.Measure(name)), 1, 2);
        while (name.Length > 1 && Canvas.Measure(name, size) > area.width - 2) name = name.Substring(0, name.Length - 1);
        int y = shape.HasHeader ? area.y + unit / 2 : area.y + (area.height - PixelFont.Height * size) / 2;
        Canvas.Text(area.x + area.width / 2, y, name, Bright, size, TextSide.Middle);

        void DrawPin(CircuitPin pin)
        {
            Vector2Int place = ToDots(part.Position + pin.Offset);
            int half = Mathf.Max(1, unit / 3);
            Canvas.Fill(place.x - half, place.y - half, 2 * half, 2 * half, Pin);
        }
    }

    private void DrawFace(Gate gate, RectInt area)
    {
        int middleX = area.x + area.width / 2, middleY = area.y + area.height / 2, side = Mathf.Min(area.width, area.height) * 6 / 10;
        int inner = area.width - 2 * unit, height = area.height - 2 * unit;
        switch (gate.Type.Key)
        {
            case "Lamp": Square(side, GateFaces.GetLamp(gate)); break;
            case "ColorLamp": Square(side, GateFaces.GetColor(gate)); break;
            case "Button": Square(side, gate.Out[0] > 0.5f ? new Color32(255, 70, 50, 255) : new Color32(130, 28, 24, 255)); break;
            case "Switch": Square(side, gate.Memory[0] > 0.5f ? On : Off); break;
            case "Display":
                Canvas.Fill(area.x + unit / 2, area.y + unit / 2, area.width - unit, area.height - unit, Border);
                SevenSegments.Draw(Canvas, area.x + unit, area.y + unit, inner, height, GateFaces.GetNumber(gate), Mathf.Clamp((int)(inner / (height * DigitWidth)), LeastDigits, MostDigits), new Color32(255, 60, 44, 255), new Color32(40, 12, 12, 255));
                break;
            case "TextDisplay" when unit >= LeastForText:
                Canvas.Fill(area.x + unit / 2, area.y + unit / 2, area.width - unit, area.height - unit, Border);
                string text = GateFaces.GetText(gate);
                int size = 1;
                while (size < MostText && Canvas.CountLines(text, inner, size + 1) * (PixelFont.Height + 4) * (size + 1) <= height && Canvas.Measure(GetLongestWord(text), size + 1) <= inner) size++;
                int top = middleY - (Canvas.CountLines(text, inner, size) * (PixelFont.Height + 4) - 4) * size / 2;
                Canvas.Paragraph(middleX, Mathf.Max(area.y + unit, top), inner, text, Bright, size, TextSide.Middle);
                break;
        }

        static string GetLongestWord(string text)
        {
            string longest = "";
            foreach (string word in text.Split(' '))
                if (word.Length > longest.Length) longest = word;
            return longest;
        }

        void Square(int size, Color32 color) => Canvas.Fill(middleX - size / 2, middleY - size / 2, size, size, color);
    }
}
