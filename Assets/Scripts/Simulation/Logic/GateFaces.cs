using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

// What a lamp or display shows, wherever it is: on a board, on a panel or in the factory.
public static class GateFaces
{
    private static readonly Regex Names = new(@"\{([A-D])\}");

    private static readonly Color32[] LampColors = { new(255, 250, 225, 255), new(255, 60, 44, 255), new(255, 206, 50, 255), new(70, 225, 90, 255), new(70, 150, 255, 255) };

    // Of a lamp, in the order of its setting. Without light it is the same colour, but dark.
    public static Color32 GetLamp(Gate gate)
    {
        Color32 color = LampColors[(int)gate.Settings[0]];
        return gate.IsInOn(0) ? color : new Color32((byte)(color.r / 5 + 12), (byte)(color.g / 5 + 12), (byte)(color.b / 5 + 12), 255);
    }

    public static Color32 GetColor(Gate gate)
    {
        return new Color32(Part(0), Part(1), Part(2), 255);

        byte Part(int pin) => (byte)Mathf.Clamp(gate.In[pin], 0f, 255f);
    }

    public static string GetNumber(Gate gate) => Write(gate.In[0], (int)gate.Settings[0]);

    // The line with the number that comes in, with {A} to {D} filled in. A number past the last line shows nothing.
    public static string GetText(Gate gate)
    {
        string[] lines = gate.Text.Split('\n');
        int line = Mathf.RoundToInt(gate.In[0]);
        if (line < 0 || line >= lines.Length) return "";
        return Names.Replace(lines[line], name =>
        {
            float value = gate.In[1 + name.Groups[1].Value[0] - 'A'];
            return Write(value, value == Mathf.Round(value) ? 0 : 1);
        });
    }

    private static string Write(float value, int decimals) => value.ToString("F" + decimals, CultureInfo.InvariantCulture);
}
