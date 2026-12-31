using System;

// Puts the pins of gates, lamps, displays and boards on the ControlBoard of their building. They take any number,
// also below 0, because the same cable carries bits, buses and what is measured.
public static class Pins
{
    private const float Most = 1e12f;

    // Only data cables set it. Its key is its name with "In_" in front, so an output can have the same name.
    public static Signal AddInput(ControlBoard board, string name, Func<float> get, Action<float> set) =>
        AddInput(board, () => name, get, set, "In_" + name);

    public static void AddOutput(ControlBoard board, string name, Func<float> get) => AddOutput(board, () => name, get, "Out_" + name);

    // For a pin that can get another name
    public static Signal AddInput(ControlBoard board, Func<string> getName, Func<float> get, Action<float> set, string key)
    {
        Signal signal = new()
        {
            Key = key, GetName = getName, Min = -Most, Max = Most, Get = get, Change = set, IsInput = true
        };
        board.AddSignal(signal);
        return signal;
    }

    public static Signal AddOutput(ControlBoard board, Func<string> getName, Func<float> get, string key)
    {
        Signal signal = new() { Key = key, GetName = getName, Get = get };
        board.AddSignal(signal);
        return signal;
    }
}
