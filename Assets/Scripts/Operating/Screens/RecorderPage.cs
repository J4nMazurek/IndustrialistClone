using UnityEngine;

// A recorder with pens on paper: the newest on the right, and the paper moves to the left
public class RecorderPage : ScreenPage
{
    public class Pen
    {
        public string Name;
        public ValueGraph Values;
        public float Highest;      // at the top of the paper, 0 is at the bottom
        public Color32 Color;
    }

    private const int Border = 5, Rows = 8;
    private static readonly Color32 paper = new(188, 178, 148, 255), grid = new(138, 160, 128, 255), dark = new(104, 134, 100, 255);

    private readonly float seconds;   // from the left to the right
    private readonly Pen[] pens;

    public RecorderPage(float seconds, params Pen[] pens)
    {
        this.seconds = seconds;
        this.pens = pens;
    }

    protected override void Draw()
    {
        Canvas.Clear(paper);
        int top = Border + 12, bottom = Canvas.Height - Border, left = Border, right = Canvas.Width - Border - 4;
        for (int i = 0; i <= Rows; i++)
            Canvas.Fill(left, Mathf.RoundToInt(Mathf.Lerp(bottom, top, (float)i / Rows)), right - left, 1, i % 2 == 0 ? dark : grid);
        int minutes = Mathf.RoundToInt(seconds / 60f);
        for (int i = 0; i <= minutes; i++)
            Canvas.Fill(Mathf.RoundToInt(Mathf.Lerp(right, left, (float)i / minutes)), top, 1, bottom - top, i % 5 == 0 ? dark : grid);

        int nameX = left;
        foreach (Pen pen in pens)
        {
            nameX += Canvas.Text(nameX, Border, pen.Name, pen.Color) + 14;
            DrawPen(pen, left, right, top, bottom);
        }
        Canvas.Text(right, Border, $"{minutes} min", dark, 1, TextSide.Right);
    }

    private static int GetY(Pen pen, float value, int top, int bottom) =>
        Mathf.RoundToInt(Mathf.Lerp(bottom - 1, top, Mathf.Clamp01(value / pen.Highest)));

    private void DrawPen(Pen pen, int left, int right, int top, int bottom)
    {
        if (pen.Values.Count == 0) return;
        int lastX = right, lastY = GetY(pen, pen.Values.GetPast(0), top, bottom);
        Canvas.Fill(right, lastY - 1, 5, 3, pen.Color);   // the pen itself
        for (int i = 1; i < pen.Values.Count; i++)
        {
            int x = Mathf.RoundToInt(Mathf.Lerp(right, left, i / (ValueGraph.Length - 1f)));
            int y = GetY(pen, pen.Values.GetPast(i), top, bottom);
            Canvas.Line(lastX, lastY, x, y, pen.Color);
            Canvas.Line(lastX, lastY + 1, x, y + 1, pen.Color);
            lastX = x;
            lastY = y;
        }
    }
}
