using UnityEngine;

// What is printed around a selector, knob, lever, slider and bar on a control panel: marks and numbers that fit its
// settings. It lies on the plate under the control, with the control in the middle (Screen_Scale on the model).
public class PanelScalePage : ScreenPage
{
    private const float FinestDot = 0.0005f;   // metres
    private const int MostDots = 640;          // on the longest side

    private static readonly Color32 Plate = new(7, 7, 8, 255), Letters = new(150, 152, 150, 255), Chosen = new(210, 160, 10, 255);

    private readonly Gate gate;
    private float unit = 1f;    // dots per half millimetre on one of the usual size
    private int shownPlace = -1;
    private float metre;        // dots

    public PanelScalePage(Gate gate) => this.gate = gate;

    private bool IsSelector => gate.Type.Key == PanelTypes.Selector;
    private int Place => IsSelector ? Mathf.RoundToInt(gate.Out[0]) : 0;

    // Only the number that a selector points at changes
    public override bool HasChanged => shownPlace != Place;
    public override float RefreshTime => IsSelector ? 0f : 5f;

    public override float GetDotSize(Vector2 size)
    {
        float dot = Mathf.Max(FinestDot, Mathf.Max(size.x, size.y) / MostDots);
        metre = 1f / dot;
        return dot;
    }

    protected override void Draw()
    {
        shownPlace = Place;
        Canvas.Clear(Plate);
        switch (gate.Type.Key)
        {
            case PanelTypes.Selector: DrawPlaces(); break;
            case PanelTypes.Knob: DrawKnob(); break;
            case "PanelLever": DrawEnds(0.0265f / 0.194f); break;   // the parts of the height that the lever leaves free
            case "PanelSlider":
                DrawEnds(0.0185f / 0.194f);
                unit = Canvas.Width / 88f;
                DrawMarks(Canvas.Width * 0.79f, Canvas.Height * 0.361f, 20);
                break;
            case "PanelBar": DrawBar(); break;
        }
    }

    // The same numbers that come out, from 0
    private void DrawPlaces()
    {
        Vector2 middle = new(Canvas.Width / 2f, Canvas.Height / 2f);
        float half = Canvas.Width / 2f;
        int places = (int)gate.Settings[0], size = Mathf.Max(1, Mathf.RoundToInt(half / 47f));
        for (int i = 0; i < places; i++)
        {
            float angle = PanelTypes.GetAngle(gate, i / (places - 1f)) * Mathf.Deg2Rad;
            Vector2 way = new(Mathf.Sin(angle), -Mathf.Cos(angle));
            Color32 color = i == shownPlace ? Chosen : Letters;
            Canvas.SmoothLine(middle + way * half * 0.65f, middle + way * half * 0.74f, half * 0.035f, color);
            Vector2 place = middle + way * half * 0.87f;
            Write(i.ToString(), place, size, color);
        }
    }

    // Its marks are on the model. The opening at the bottom is for the two ends.
    private void DrawKnob()
    {
        int size = GetSize(Canvas.Width * 0.46f, Canvas.Height * 0.085f);
        float y = Canvas.Height * 0.945f;
        Write(PanelTypes.WriteShort(gate.Settings[0]), new Vector2(Canvas.Width * 0.25f, y), size, Letters);
        Write(PanelTypes.WriteShort(gate.Settings[1]), new Vector2(Canvas.Width * 0.75f, y), size, Letters);
    }

    private void DrawEnds(float free)
    {
        float height = Canvas.Height * free;
        int size = GetSize(Canvas.Width * 0.86f, height * 0.5f);
        Write(PanelTypes.WriteShort(gate.Settings[1]), new Vector2(Canvas.Width / 2f, height / 2f), size, Letters);
        Write(PanelTypes.WriteShort(gate.Settings[0]), new Vector2(Canvas.Width / 2f, Canvas.Height - height / 2f), size, Letters);
    }

    // It can have any shape, but the edge around the bar is always as wide
    private void DrawBar()
    {
        const float side = 0.0135f, end = 0.019f;   // metres beside the bar and above it
        unit = metre * 0.0005f;
        float half = Canvas.Height / 2f - end * metre;
        int marks = Mathf.Max(5, Mathf.RoundToInt(2f * half / (0.0078f * metre) / 5f) * 5);
        DrawMarks(Canvas.Width - side * metre, half, marks);
        int size = GetSize(Canvas.Width * 0.9f, end * metre * 0.38f);
        Write(PanelTypes.WriteShort(gate.Settings[1]), new Vector2(Canvas.Width / 2f, end * metre * 0.42f), size, Letters);
        Write(PanelTypes.WriteShort(gate.Settings[0]), new Vector2(Canvas.Width / 2f, Canvas.Height - end * metre * 0.42f), size, Letters);
    }

    private void DrawMarks(float x, float half, int count)
    {
        float middle = Canvas.Height / 2f;
        for (int i = 0; i <= count; i++)
        {
            float y = Mathf.Lerp(middle + half, middle - half, i / (float)count);
            bool isLong = i % 5 == 0;
            Canvas.SmoothLine(new Vector2(x, y), new Vector2(x + (isLong ? 13f : 7f) * unit, y), (isLong ? 2f : 1.3f) * unit, Letters);
        }
    }

    // The same for both ends
    private int GetSize(float width, float height)
    {
        int widest = Mathf.Max(Canvas.Measure(PanelTypes.WriteShort(gate.Settings[0])), Canvas.Measure(PanelTypes.WriteShort(gate.Settings[1])));
        return Mathf.Max(1, (int)Mathf.Min(width / Mathf.Max(1, widest), height / PixelFont.Height));
    }

    private void Write(string text, Vector2 middle, int size, Color32 color) =>
        Canvas.Text(Mathf.RoundToInt(middle.x), Mathf.RoundToInt(middle.y - PixelFont.Height * size / 2f), text, color, size, TextSide.Middle);
}

// The face of a dial, with the numbers it goes through. Bigger ones have more marks.
public class PanelDialPage : ScreenPage
{
    private const float FinestDot = 0.0005f;
    private const int MostDots = 640;
    private const int Parts = 5;                // with a number at each
    private const float NumberPlace = 0.56f;    // of the radius

    private static readonly Color32 Face = new(118, 120, 116, 255), Ink = new(3, 3, 3, 255);

    private readonly Gate gate;
    private bool isDrawn;

    public PanelDialPage(Gate gate) => this.gate = gate;

    public override bool HasChanged => !isDrawn;
    public override float RefreshTime => 5f;
    public override float GetDotSize(Vector2 size) => Mathf.Max(FinestDot, size.x / MostDots);

    protected override void Draw()
    {
        isDrawn = true;
        Canvas.Clear(Face);
        float radius = Canvas.Width / 2f;
        Vector2 middle = new(radius, radius);
        int steps = radius > 200f ? 10 : radius > 100f ? 10 : 5, count = Parts * steps;
        for (int i = 0; i <= count; i++)
        {
            bool isBig = i % steps == 0, isHalf = i % (steps / 2f) == 0f;
            Vector2 way = GetWay(i / (float)count);
            Canvas.SmoothLine(middle + way * radius * (isBig ? 0.76f : isHalf ? 0.83f : 0.88f), middle + way * radius * 0.94f, radius * (isBig ? 0.03f : 0.015f), Ink);
        }

        // As big as fits between two of them
        int widest = 1;
        for (int i = 0; i <= Parts; i++) widest = Mathf.Max(widest, Canvas.Measure(GetText(i)));
        int size = Mathf.Max(1, (int)Mathf.Min(radius * 0.42f / widest, radius * 0.15f / PixelFont.Height));
        for (int i = 0; i <= Parts; i++)
        {
            Vector2 place = middle + GetWay(i / (float)Parts) * radius * NumberPlace;
            Canvas.Text(Mathf.RoundToInt(place.x), Mathf.RoundToInt(place.y - PixelFont.Height * size / 2f), GetText(i), Ink, size, TextSide.Middle);
        }
    }

    private string GetText(int part) => PanelTypes.WriteShort(Mathf.Lerp(gate.Settings[0], gate.Settings[1], part / (float)Parts));

    private Vector2 GetWay(float place)
    {
        float angle = PanelTypes.GetAngle(gate, place) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
    }
}

// The display of a Number Input: its number, or what the player is typing
public class PanelNumberPage : ScreenPage
{
    private const int LeastSigns = 5;

    private readonly Gate gate;
    private readonly NumberEntry entry;

    public PanelNumberPage(Gate gate, NumberEntry entry) => (this.gate, this.entry) = (gate, entry);

    public override float GetDotSize(Vector2 size) => size.x / 156f;
    public override float RefreshTime => entry.IsOpen ? 0.05f : 0f;

    protected override void Draw()
    {
        string text = entry.IsOpen ? entry.Text : entry.Now;
        Color32 color = entry.Problem != null ? Look.Danger : entry.IsOpen ? Look.Bright : Look.Value;
        int room = Canvas.Width - 4 * Margin;
        int size = Mathf.Max(1, Mathf.Min((Canvas.Height - 2 * Margin) / PixelFont.Height, room / Mathf.Max(Canvas.Measure(text), Canvas.Measure(new string('0', LeastSigns)))));
        int right = Canvas.Width - 2 * Margin, top = (Canvas.Height - PixelFont.Height * size) / 2;
        if (entry.IsOpen)
        {
            right -= 2 * size;
            if (IsBlinkOn) Canvas.Fill(right + size, top, Mathf.Max(2, size), PixelFont.Height * size, Look.Warning);
        }
        Canvas.Text(right, top, text, color, size, TextSide.Right);
    }
}
