using System.Collections.Generic;
using UnityEngine;

public enum TextSide { Left, Middle, Right }

// A picture that text, lines and boxes are drawn in, dot by dot, for the screens on the machines.
// All places are in dots from the top left.
public class PixelCanvas
{
    private readonly Color32[] dots;
    private readonly PixelFont font;

    public int Width { get; }
    public int Height { get; }
    public Color32[] Dots => dots;   // from the bottom left, the way a texture wants them

    public PixelCanvas(int width, int height, PixelFont font)
    {
        Width = width;
        Height = height;
        this.font = font;
        dots = new Color32[width * height];
    }

    public void Clear(Color32 color) => System.Array.Fill(dots, color);

    public void Fill(int x, int y, int width, int height, Color32 color)
    {
        int right = Mathf.Min(x + width, Width);
        int bottom = Mathf.Min(y + height, Height);
        x = Mathf.Max(x, 0);
        for (y = Mathf.Max(y, 0); y < bottom; y++)
            for (int i = x; i < right; i++) dots[(Height - 1 - y) * Width + i] = color;
    }

    public void Dot(int x, int y, Color32 color)
    {
        if (x >= 0 && y >= 0 && x < Width && y < Height) dots[(Height - 1 - y) * Width + x] = color;
    }

    public void Box(int x, int y, int width, int height, Color32 color)
    {
        Fill(x, y, width, 1, color);
        Fill(x, y + height - 1, width, 1, color);
        Fill(x, y, 1, height, color);
        Fill(x + width - 1, y, 1, height, color);
    }

    public void Line(int x, int y, int toX, int toY, Color32 color)
    {
        int steps = Mathf.Max(Mathf.Abs(toX - x), Mathf.Abs(toY - y), 1);
        for (int i = 0; i <= steps; i++)
            Dot(Mathf.RoundToInt(Mathf.Lerp(x, toX, (float)i / steps)), Mathf.RoundToInt(Mathf.Lerp(y, toY, (float)i / steps)), color);
    }

    // Without steps, for marks that are slanted. Places are in dots, from the corner of the picture.
    public void SmoothLine(Vector2 from, Vector2 to, float width, Color32 color)
    {
        float around = width / 2f + 1f;
        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.x, to.x) - around)), right = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(from.x, to.x) + around));
        int top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.y, to.y) - around)), bottom = Mathf.Min(Height - 1, Mathf.CeilToInt(Mathf.Max(from.y, to.y) + around));
        Vector2 way = to - from;
        for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                Vector2 dot = new(x + 0.5f, y + 0.5f);
                Vector2 closest = from + way * Mathf.Clamp01(Vector2.Dot(dot - from, way) / Mathf.Max(way.sqrMagnitude, 0.0001f));
                float covered = Mathf.Clamp01(width / 2f - Vector2.Distance(dot, closest) + 0.5f);
                int place = (Height - 1 - y) * Width + x;
                if (covered > 0f) dots[place] = Color32.Lerp(dots[place], color, covered);
            }
    }

    public void Circle(int x, int y, float radius, Color32 color)
    {
        int steps = Mathf.CeilToInt(radius * 8f);
        for (int i = 0; i < steps; i++)
        {
            float angle = i * 2f * Mathf.PI / steps;
            Dot(x + Mathf.RoundToInt(Mathf.Cos(angle) * radius), y + Mathf.RoundToInt(Mathf.Sin(angle) * radius), color);
        }
    }

    // ---- Text ----

    public int Measure(string text, int size = 1) => font.Measure(text) * size;

    // x is the left side, the middle or the right side of the text. Returns its width.
    public int Text(int x, int y, string text, Color32 color, int size = 1, TextSide side = TextSide.Left)
    {
        int width = Measure(text, size);
        if (side == TextSide.Middle) x -= width / 2;
        else if (side == TextSide.Right) x -= width;

        foreach (char sign in text)
        {
            byte[] columns = font.Get(sign);
            foreach (byte column in columns)
            {
                for (int row = 0; row < PixelFont.Height; row++)
                    if ((column & (1 << row)) != 0) Fill(x, y + row * size, size, size, color);
                x += size;
            }
            x += size;
        }
        return width;
    }

    // Breaks it into lines that fit. Returns the y below the last one.
    public int Paragraph(int x, int y, int width, string text, Color32 color, int size = 1, TextSide side = TextSide.Left, int spacing = 4)
    {
        foreach (string line in Wrap(text, width / size))
        {
            Text(x, y, line, color, size, side);
            y += (PixelFont.Height + spacing) * size;
        }
        return y;
    }

    public int CountLines(string text, int width, int size)
    {
        int count = 0;
        foreach (string _ in Wrap(text, width / size)) count++;
        return count;
    }

    private IEnumerable<string> Wrap(string text, int width)
    {
        string line = "";
        foreach (string word in text.Split(' '))
        {
            string longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.Measure(longer) > width)
            {
                yield return line;
                line = word;
            }
            else line = longer;
        }
        if (line.Length > 0) yield return line;
    }
}
