using System;
using UnityEngine;

public enum GateGroup { Logic, Memory, Time, Numbers, Bus, Panel, Board, Control, Meter }

// One number the player can set on a gate, like the seconds of a delay
[Serializable]
public class GateSetting
{
    public string Name, Unit = "";
    public float Least, Most, Usual;
    public string[] Options;    // null = a number, otherwise the words for 0, 1, 2 and so on
    public string[] Groups;     // the heading of each of those words, for a long list. null = no headings
    public string[] GroupOrder;
    public Func<float[], bool> IsUsed;   // whether it matters with these settings, null = always
    public string UnusedText;   // what the player reads instead of it
    public bool IsWhole;
    public bool SetsPins;       // how many inputs the gate has. Fixed once it is there

    public static GateSetting Number(string name, float usual, float least, float most, string unit = "", bool isWhole = false) =>
        new() { Name = name, Usual = usual, Least = least, Most = most, Unit = unit, IsWhole = isWhole };

    public static GateSetting Choice(string name, params string[] options) =>
        new() { Name = name, Options = options, Most = options.Length - 1, IsWhole = true };

    public static GateSetting Pins(int usual, int most) =>
        new() { Name = "Inputs", Usual = usual, Least = 2f, Most = most, IsWhole = true, SetsPins = true };

    public float Fit(float value)
    {
        if (float.IsNaN(value)) return Usual;
        value = Math.Clamp(value, Least, Most);
        return IsWhole ? (float)Math.Round(value) : value;
    }
}

// One kind of gate: its pins, its settings and what it does. The same ones are used by the big gates that stand in the
// factory and by the small ones on a circuit board. GateTypes has the list.
[Serializable]   // so it isn't saved along with every gate
public class GateType
{
    public string Key;          // never changes, saved factories and boards use it
    public string Name;
    public string Symbol;       // short, for on the gate itself
    public string Description;
    public GateGroup Group;
    public string[] Inputs = { };
    public string[] Outputs = { "Out" };
    public GateSetting[] Settings = { };
    public string TextName;     // what the player can type on it, null = nothing
    public bool HasLines;       // that is more than one line
    public int Memory;          // how many numbers it remembers
    public Func<float[], string> Face;   // what it does with these settings in a few signs, null = its name
    public bool IsTimed;        // it can change without anything changing on its inputs

    // Only for what goes on a control panel
    public string Part;               // the kind of its moving part, see PartKindName
    public Vector2Int PanelSize;      // units of 5 cm

    // How small and big the player can make it, in units of a panel or a board, see PartSize. None = always the same size
    public Vector2Int LeastSize, MostSize;
    public bool KeepsShape;           // a dial stays round, a screen can get any shape

    public Action<Gate, float> Work;   // fills Out from In. The number is the seconds since the last time

    // A gate with a setting for its pins has names for the most it can have
    public int GetInputCount(float[] settings)
    {
        for (int i = 0; i < Settings.Length; i++)
            if (Settings[i].SetsPins) return Math.Min((int)settings[i], Inputs.Length);
        return Inputs.Length;
    }

    public string GetFace(float[] settings) => Face?.Invoke(settings) ?? Name.Replace(" Gate", "");

    public float[] GetUsualSettings() => Array.ConvertAll(Settings, setting => setting.Usual);
}
