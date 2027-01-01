using UnityEngine;
using static HUDTexts;

// The screens of the gates that stand in the factory. This one is on every cabinet: what kind of gate it is, and what is
// on its pins now.
public class GatePage : ScreenPage
{
    private readonly Gate gate;

    public GatePage(Gate gate) => this.gate = gate;

    public override float DotSize => 0.0028f;

    protected override void Draw()
    {
        string name = gate.Type.GetFace(gate.Settings).ToUpperInvariant();
        int size = Mathf.Clamp((Canvas.Width - 2 * Margin) / Mathf.Max(1, Canvas.Measure(name)), 1, 3);
        int y = Header(name, size: size) + 2;
        int rows = Mathf.Max(gate.In.Length, gate.Out.Length), half = Canvas.Width / 2 - Margin;
        int spacing = Mathf.Clamp((Canvas.Height - y - Margin) / Mathf.Max(1, rows), PixelFont.Height + 1, 2 * LineHeight);
        for (int i = 0; i < gate.In.Length; i++)
        {
            // An input without a cable is dim, because it doesn't count
            Color32 color = gate.IsUsed[i] ? GetColor(gate.In[i]) : Look.Dim;
            Pin(Margin, y + i * spacing, gate.Type.Inputs[i], gate.In[i], color, TextSide.Left);
        }
        for (int i = 0; i < gate.Out.Length; i++) Pin(Canvas.Width - Margin, y + i * spacing, gate.Type.Outputs[i], gate.Out[i], GetColor(gate.Out[i]), TextSide.Right);

        void Pin(int x, int pinY, string pin, float value, Color32 color, TextSide side)
        {
            const int lamp = 7;
            Canvas.Fill(side == TextSide.Left ? x : x - lamp, pinY, lamp, lamp, color);
            string text = value is 0f or 1f ? pin : $"{pin} {Number(value)}";
            if (Canvas.Measure(text) > half - lamp - 4) text = Number(value);
            Canvas.Text(side == TextSide.Left ? x + lamp + 4 : x - lamp - 4, pinY, text, Look.Text, 1, side);
        }
    }

    private Color32 GetColor(float value) => value == 0f ? Look.Lines : value == 1f ? Look.Good : Look.Warning;
}

// The name plate of a button or switch: what the player typed
public class GateLabelPage : ScreenPage
{
    private readonly Gate gate;

    public GateLabelPage(Gate gate) => this.gate = gate;

    public override float DotSize => 0.0025f;

    protected override void Draw()
    {
        string text = gate.Text.Length > 0 ? gate.Text : gate.Type.Name;
        int size = Mathf.Clamp((Canvas.Width - 2 * Margin) / Mathf.Max(1, Canvas.Measure(text)), 1, 3);
        Canvas.Text(Canvas.Width / 2, (Canvas.Height - PixelFont.Height * size) / 2, text, Look.Bright, size, TextSide.Middle);
    }
}

// The big number display, with its label above the digits
public class GateNumberPage : ScreenPage
{
    private const int Digits = 5, SmallDigits = 4, MostSmallDigits = 10;
    private const float DigitWidth = 0.76f;   // of its height

    private static readonly Color32 Lit = new(255, 52, 36, 255), Dark = new(38, 8, 8, 255);

    private readonly Gate gate;

    private readonly bool isSmall;   // on a control panel, read from close by

    public GateNumberPage(Gate gate, bool isSmall = false) => (this.gate, this.isSmall) = (gate, isSmall);

    public override float DotSize => isSmall ? 0.0016f : base.DotSize;

    protected override void Draw()
    {
        int top = Margin;
        if (gate.Text.Length > 0 && !isSmall)
        {
            int size = Mathf.Clamp((Canvas.Width - 2 * Margin) / Mathf.Max(1, Canvas.Measure(gate.Text)), 1, 3);
            Canvas.Text(Canvas.Width / 2, Margin, gate.Text, Look.Text, size, TextSide.Middle);
            top += PixelFont.Height * size + 2 * Margin;
        }
        // A wide one on a panel has room for more digits
        int height = Canvas.Height - top - Margin;
        int digits = isSmall ? Mathf.Clamp((int)((Canvas.Width - 4 * Margin) / (height * DigitWidth)), SmallDigits, MostSmallDigits) : Digits;
        SevenSegments.Draw(Canvas, 2 * Margin, top, Canvas.Width - 4 * Margin, height, GateFaces.GetNumber(gate), digits, Lit, Dark);
    }
}

// The big text display: as big as it fits
public class GateTextPage : ScreenPage
{
    private const int BiggestText = 6, BiggestOnPanel = 20, Spacing = 4;

    private readonly Gate gate;

    private readonly bool isSmall;

    public GateTextPage(Gate gate, bool isSmall = false) => (this.gate, this.isSmall) = (gate, isSmall);

    public override float DotSize => isSmall ? 0.0016f : base.DotSize;

    protected override void Draw()
    {
        string text = GateFaces.GetText(gate);
        if (text.Length == 0) return;
        int size = isSmall ? BiggestOnPanel : BiggestText;
        while (size > 1 && (!HasRoomForWords(text, size) || Canvas.CountLines(text, Canvas.Width - 2 * Margin, size) * (PixelFont.Height + Spacing) * size > Canvas.Height - 2 * Margin + Spacing * size)) size--;
        int height = Canvas.CountLines(text, Canvas.Width - 2 * Margin, size) * (PixelFont.Height + Spacing) * size - Spacing * size;
        Canvas.Paragraph(Canvas.Width / 2, Mathf.Max(Margin, (Canvas.Height - height) / 2), Canvas.Width - 2 * Margin, text, Look.Value, size, TextSide.Middle, Spacing);
    }

    private bool HasRoomForWords(string text, int size)
    {
        foreach (string word in text.Split(' '))
            if (Canvas.Measure(word, size) > Canvas.Width - 2 * Margin) return false;
        return true;
    }
}
