using System;
using System.Globalization;
using UnityEngine;

// A number that is being typed on a Number Input, until it is finished. NumberTyping gives it the keys, and its screen
// shows it.
public class NumberEntry
{
    private const int LongestText = 10;

    private readonly Gate gate;

    public NumberEntry(Gate gate) => this.gate = gate;

    public string Text { get; private set; }    // null = nobody is typing
    public bool IsOpen => Text != null;
    public string Problem { get; private set; } // why it can't be this number

    private float Least => Mathf.Min(gate.Settings[0], gate.Settings[1]);
    private float Most => Mathf.Max(gate.Settings[0], gate.Settings[1]);
    private int Decimals => (int)gate.Settings[2];

    public string Range => $"{Write(Least)} to {Write(Most)}";
    public string Now => gate.Out[0].ToString("F" + Decimals, CultureInfo.InvariantCulture);

    public void Start() => Set("");
    public void Cancel() => Set(null);
    public void Clear() => Set("");

    public void Erase()
    {
        if (Text.Length > 0) Set(Text.Substring(0, Text.Length - 1));
    }

    // False = that can't be part of this number
    public bool TryAdd(char sign)
    {
        if (sign == ',') sign = '.';
        if (sign == '-')
        {
            if (Least >= 0f) return false;
            Set(Text.StartsWith('-') ? Text.Substring(1) : "-" + Text);
            return true;
        }
        int point = Text.IndexOf('.');
        if (Text.Length >= LongestText || sign is not ('.' or (>= '0' and <= '9'))) return false;
        if (sign == '.' ? point >= 0 || Decimals == 0 : point >= 0 && Text.Length - point > Decimals) return false;
        Set(Text + sign);
        return true;
    }

    // False = it isn't done, because the number is out of range. Without a number everything stays as it was.
    public bool TryFinish()
    {
        if (float.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
        {
            if (number < Least || number > Most)
            {
                Problem = $"It goes from {Range}";
                return false;
            }
            gate.Memory[0] = number;
        }
        Cancel();
        return true;
    }

    private void Set(string text)
    {
        Text = text;
        Problem = null;
    }

    private static string Write(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
