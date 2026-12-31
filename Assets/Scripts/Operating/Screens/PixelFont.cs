using System.Collections.Generic;
using UnityEngine;

// The font of the screens on the machines, read from PixelFont.txt. Every sign is a few columns of seven dots.
public class PixelFont
{
    public const int Height = 7;

    // For every column from left to right, one bit per row with the top one first
    private readonly Dictionary<char, byte[]> signs = new();
    private static readonly byte[] missing = { 127, 127, 127 };

    public PixelFont(string text)
    {
        string[] lines = text.Replace("\r", "").Split('\n');
        int line = 0;
        while (line < lines.Length && lines[line].Length > 0) line++;   // the explanation at the top
        for (line++; line + Height < lines.Length; line += Height + 1)
        {
            char sign = lines[line] == "space" ? ' ' : lines[line][0];
            signs[sign] = ReadColumns(lines, line + 1);
        }
    }

    private static byte[] ReadColumns(string[] lines, int first)
    {
        byte[] columns = new byte[lines[first].Length];
        for (int row = 0; row < Height; row++)
            for (int x = 0; x < columns.Length; x++)
                if (lines[first + row][x] == '#') columns[x] |= (byte)(1 << row);
        return columns;
    }

    public byte[] Get(char sign) => signs.TryGetValue(char.ToUpperInvariant(sign), out byte[] columns) ? columns : missing;

    // Width in dots, with one between two signs
    public int Measure(string text)
    {
        int width = 0;
        foreach (char sign in text) width += Get(sign).Length + 1;
        return Mathf.Max(0, width - 1);
    }
}
