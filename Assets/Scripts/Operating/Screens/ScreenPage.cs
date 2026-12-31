using System.Globalization;
using UnityEngine;

// What is on one screen of a machine. A page only draws: it gets an empty canvas a few times a second.
// It has to fit on whatever size the screen on the model has.
public abstract class ScreenPage
{
    protected const int Margin = 4;
    protected const int LineHeight = 11;

    // Metres of one dot. Smaller for screens that are read from close by.
    public virtual float DotSize => 0.004f;
    public virtual float GetDotSize(Vector2 size) => DotSize;   // for a page that has to fit exactly on a screen of any size

    // False = the last picture is still right, so it doesn't have to be drawn again
    public virtual bool HasChanged => true;

    // Seconds between two pictures, 0 = the same as other screens
    public virtual float RefreshTime => 0f;

    protected PixelCanvas Canvas { get; private set; }
    protected ScreenLook Look { get; private set; }
    protected bool IsBlinkOn { get; private set; }   // for what has to be noticed

    public void Draw(PixelCanvas canvas, ScreenLook look, float time)
    {
        Canvas = canvas;
        Look = ChooseLook(look);
        IsBlinkOn = Mathf.Repeat(time, 1f) < 0.55f;
        canvas.Clear(Look.Background);
        Draw();
    }

    // Some buildings have colours of their own
    protected virtual ScreenLook ChooseLook(ScreenLook look) => look;

    protected abstract void Draw();

    // ---- Shared parts. They return the y below them. ----

    protected int Header(string title, int x = 0, int y = 0, int width = 0, int size = 1)
    {
        if (width == 0) width = Canvas.Width - x;
        int height = PixelFont.Height * size + 4;
        Canvas.Fill(x, y, width, height, Look.Header);
        Canvas.Text(x + Margin, y + 2, title, Look.HeaderText, size);
        return y + height + 4;
    }

    // A name on the left with its value behind it
    protected int Line(int x, int y, string name, string value, Color32? color = null, int size = 1)
    {
        int width = Canvas.Text(x, y, name + " ", Look.Text, size);
        Canvas.Text(x + width + 3 * size, y, value, color ?? Look.Value, size);
        return y + LineHeight * size;
    }

    // The same, with the values under each other on the right
    protected int Row(int x, int y, int width, string name, string value, Color32? color = null)
    {
        Canvas.Text(x, y, name, Look.Text);
        Canvas.Text(x + width, y, value, color ?? Look.Value, 1, TextSide.Right);
        return y + LineHeight;
    }

    // A bar that fills up, with a mark for where it should be
    protected void Bar(int x, int y, int width, int height, float value, Color32 color, float mark = -1f)
    {
        Canvas.Box(x, y, width, height, Look.Lines);
        int filled = Mathf.RoundToInt((width - 4) * Mathf.Clamp01(value));
        Canvas.Fill(x + 2, y + 2, filled, height - 4, color);
        if (mark >= 0f) Canvas.Fill(x + 2 + Mathf.RoundToInt((width - 5) * Mathf.Clamp01(mark)), y - 2, 1, height + 4, Look.Bright);
    }

    // The same from the bottom to the top
    protected void Column(int x, int y, int width, int height, float value, Color32 color, float mark = -1f)
    {
        Canvas.Box(x, y, width, height, Look.Lines);
        int filled = Mathf.RoundToInt((height - 4) * Mathf.Clamp01(value));
        Canvas.Fill(x + 2, y + height - 2 - filled, width - 4, filled, color);
        if (mark >= 0f) Canvas.Fill(x - 2, y + height - 3 - Mathf.RoundToInt((height - 5) * Mathf.Clamp01(mark)), width + 4, 1, Look.Bright);
    }

    // ---- Graphs ----

    protected void DrawGraph(ControlScreen.Graph graph, int x, int y, int width, int height)
    {
        int left = x + 26, right = x + width - 6, top = y + 2, bottom = y + height - 15;
        if (bottom - top < 10) return;
        DrawGrid(graph, left, top, right, bottom);

        bool hasLimit = graph.Limit <= graph.Highest;
        int limitY = GetGraphY(graph, graph.Limit, top, bottom);
        for (int i = left; hasLimit && i <= right; i += 4) Canvas.Fill(i, limitY, 2, 1, Look.Danger);

        bool isTooHigh = graph.Values.Count > 0 && graph.Values.GetPast(0) > graph.Limit;
        Color32 color = isTooHigh ? Look.Danger : Look.Value;
        int lastX = 0, lastY = 0;
        for (int i = 0; i < graph.Values.Count; i++)
        {
            int pointX = Mathf.RoundToInt(Mathf.Lerp(right, left, i / (ValueGraph.Length - 1f)));
            int pointY = GetGraphY(graph, graph.Values.GetPast(i), top, bottom);
            if (i > 0)
            {
                Canvas.Line(lastX, lastY, pointX, pointY, color);
                Canvas.Line(lastX, lastY + 1, pointX, pointY + 1, color);
            }
            lastX = pointX;
            lastY = pointY;
        }
    }

    private void DrawGrid(ControlScreen.Graph graph, int left, int top, int right, int bottom)
    {
        const int columns = 10;
        int rows = bottom - top < 45 ? 2 : 5;   // or the numbers touch
        for (int i = 0; i <= rows; i++)
        {
            int y = Mathf.RoundToInt(Mathf.Lerp(bottom, top, (float)i / rows));
            Canvas.Fill(left, y, right - left + 1, 1, Look.Lines);
            float value = Mathf.Lerp(graph.Lowest, graph.Highest, (float)i / rows) * graph.Scale;
            Canvas.Text(left - 3, y - 3, Number(value), Look.Text, 1, TextSide.Right);
        }
        for (int i = 0; i <= columns; i++)
        {
            int x = Mathf.RoundToInt(Mathf.Lerp(left, right, (float)i / columns));
            Canvas.Fill(x, top, 1, bottom - top + 1, Look.Lines);
        }
        Canvas.Text(left, bottom + 5, $"-{Number(graph.Step * ValueGraph.Length / 60f, "0.#")} min", Look.Text);
        Canvas.Text(right, bottom + 5, "now", Look.Text, 1, TextSide.Right);
    }

    private static int GetGraphY(ControlScreen.Graph graph, float value, int top, int bottom) =>
        Mathf.RoundToInt(Mathf.Lerp(bottom, top, Mathf.InverseLerp(graph.Lowest, graph.Highest, value)));

    // Small numbers get a decimal
    protected static string GetGraphText(ControlScreen.Graph graph, float value) =>
        Number(value * graph.Scale, graph.Highest * graph.Scale < 50f ? "0.0" : "0");

    protected static string Number(float value, string format = "0") => value.ToString(format, CultureInfo.InvariantCulture);
    protected static string Percent(float part) => Number(part * 100f) + "%";
    protected static string Clock(float seconds) => $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
}
