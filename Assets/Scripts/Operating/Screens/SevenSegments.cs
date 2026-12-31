using UnityEngine;

// Draws a number the way an old display does: seven bars for each digit, with the dark ones faintly in sight.
public static class SevenSegments
{
    private const float Width = 0.56f, Gap = 0.2f, Thickness = 0.13f, PointWidth = 0.2f;   // of the height of a digit

    // The bars that are lit: top, right above, right below, bottom, left below, left above, middle
    private static readonly byte[] Digits = { 0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110, 0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111 };
    private const byte Minus = 0b1000000;

    // As big as fits, against the right side
    public static void Draw(PixelCanvas canvas, int x, int y, int width, int height, string number, int digits, Color32 lit, Color32 dark)
    {
        int count = Mathf.Max(digits, number.Length - (number.Contains('.') ? 1 : 0));
        float size = Mathf.Min(height, width / (count * (Width + Gap)));
        float right = x + width, top = y + (height - size) / 2f;
        int place = number.Length - 1;
        for (int i = 0; i < count; i++)
        {
            bool hasPoint = place >= 0 && number[place] == '.';
            float left = right - (Width + Gap / 2f) * size;
            int thick = Mathf.Max(1, Mathf.RoundToInt(Thickness * size));
            if (hasPoint)
            {
                canvas.Fill(Mathf.RoundToInt(right - Gap * size * 0.35f - thick / 2f), Mathf.RoundToInt(top + size) - thick, thick, thick, lit);
                place--;
            }
            char sign = place >= 0 ? number[place] : ' ';
            byte bars = sign is >= '0' and <= '9' ? Digits[sign - '0'] : sign == '-' ? Minus : (byte)0;
            DrawBars(canvas, left, top, size, thick, bars, lit, dark);
            right -= (Width + Gap) * size;
            place--;
        }
    }

    private static void DrawBars(PixelCanvas canvas, float x, float y, float size, int thick, byte bars, Color32 lit, Color32 dark)
    {
        int left = Mathf.RoundToInt(x), right = Mathf.RoundToInt(x + Width * size) - thick;
        int top = Mathf.RoundToInt(y), bottom = Mathf.RoundToInt(y + size) - thick, middle = (top + bottom) / 2;
        int wide = right - left - thick;
        Bar(0, left + thick, top, wide, thick);
        Bar(3, left + thick, bottom, wide, thick);
        Bar(6, left + thick, middle, wide, thick);
        Bar(1, right, top + thick, thick, middle - top - thick);
        Bar(5, left, top + thick, thick, middle - top - thick);
        Bar(2, right, middle + thick, thick, bottom - middle - thick);
        Bar(4, left, middle + thick, thick, bottom - middle - thick);

        void Bar(int number, int barX, int barY, int barWidth, int barHeight) =>
            canvas.Fill(barX, barY, barWidth, barHeight, (bars >> number & 1) == 1 ? lit : dark);
    }
}
