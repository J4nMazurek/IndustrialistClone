using System;
using UnityEngine;
using static Gate;

// Everything the player can put on a control panel. They are gates like all others, with a hand on them: Memory[0] is
// where the hand put it, from 0 to 1.
public static class PanelTypes
{
    public const float DialTurn = 240f;   // degrees of the scale on a dial, as on its model
    public const string Label = "PanelLabel", Cover = "PanelCover", Graph = "PanelGraph";

    private const float ShortestPress = 0.2f;   // seconds, so a quick press isn't missed

    private static readonly string[] Colors = { "Red", "Green", "Amber", "Blue", "White" };

    public static readonly GateType[] All =
    {
        // ---- To work with ----
        new()
        {
            Key = "PanelButton", Name = "Button", Group = GateGroup.Control, Part = PartKindName.Button, PanelSize = new(1, 1), TextName = "Name", IsTimed = true, Memory = 1,
            Description = "On as long as you press it. It lights up then, and also when Light is on",
            Inputs = new[] { "Light" }, Outputs = new[] { "Pressed" }, Settings = new[] { GateSetting.Choice("Colour", Colors) },
            Work = (gate, time) =>
            {
                gate.Out[0] = ToNumber(gate.Memory[0] > 0f);
                gate.Memory[0] = Mathf.Max(0f, gate.Memory[0] - time);
            }
        },
        Switch("PanelEmergency", "Emergency Stop", PartKindName.Button, new(2, 2), "Stopped", "Press it to stop, and once more to let go. It stays in"),
        Switch("PanelToggle", "Switch", PartKindName.Switch, new(1, 1), "On", "Stays the way you put it"),
        Switch("PanelKey", "Key", PartKindName.Key, new(1, 1), "Turned", "A heavy lock, for what nobody should do by accident"),
        new()
        {
            Key = "PanelSelector", Name = "Selector", Group = GateGroup.Control, Part = PartKindName.Selector, PanelSize = new(2, 2), TextName = "Name", Memory = 1,
            Description = "Every click turns it one place on. It tells the number of that place, from 0", Inputs = none, Outputs = new[] { "Place" },
            Settings = new[] { GateSetting.Number("Places", 3f, 2f, 8f, isWhole: true) },
            Work = (gate, _) => gate.Out[0] = Mathf.Round(gate.Memory[0] * (gate.Settings[0] - 1f))
        },
        Slider("PanelLever", "Lever", PartKindName.Lever, new(2, 4)),
        Slider("PanelSlider", "Slider", PartKindName.Slider, new(1, 4)),
        Slider("PanelKnob", "Knob", PartKindName.Knob, new(2, 2)),
        new()
        {
            Key = Cover, Name = "Cover", Group = GateGroup.Control, Part = PartKindName.Cover, PanelSize = new(2, 2), Memory = 1, Inputs = none, Outputs = none,
            Description = "Goes over a button, switch or key, which only works while it is open", Work = (_, _) => { }
        },

        // ---- To look at ----
        new()
        {
            Key = "PanelLamp", Name = "Lamp", Group = GateGroup.Meter, Part = PartKindName.Lamp, PanelSize = new(1, 1), TextName = "Name",
            Description = "Lights up when On is on", Inputs = new[] { "On" }, Outputs = none,
            Settings = new[] { GateSetting.Choice("Colour", Colors), GateSetting.Choice("When it is on", "It burns", "It blinks") }, Work = (_, _) => { }
        },
        Meter("PanelGauge", "Dial", PartKindName.Needle, new(3, 3), "A needle that shows a number"),
        Meter("PanelBar", "Bar", PartKindName.Glow, new(1, 4), "A bar of light that gets longer"),
        new()
        {
            Key = "PanelDigits", Name = "Digits", Group = GateGroup.Meter, Part = PartKindName.Screen, PanelSize = new(4, 2), TextName = "Name",
            Description = "Shows a number with seven segments for each digit, from one cable", Inputs = new[] { "Number" }, Outputs = none,
            Settings = new[] { GateSetting.Number("Digits after the point", 0f, 0f, 3f, isWhole: true) }, Work = (_, _) => { }
        },
        new()
        {
            Key = "PanelText", Name = "Text Screen", Group = GateGroup.Meter, Part = PartKindName.Screen, PanelSize = new(8, 3), HasLines = true, TextName = "Lines",
            Description = "Shows one of the lines you type: the first when Line is 0, the second when it is 1. {A} in a line is the number on A",
            Inputs = new[] { "Line", "A", "B", "C", "D" }, Outputs = none, Work = (_, _) => { }
        },
        new()
        {
            Key = Graph, Name = "Graph", Group = GateGroup.Meter, Part = PartKindName.Screen, PanelSize = new(6, 4), TextName = "Name",
            Description = "Shows how a number changed", Inputs = new[] { "Value" }, Outputs = none,
            Settings = new[] { From(), To(), GateSetting.Number("Minutes", 5f, 0.5f, 120f) }, Work = (_, _) => { }
        },
        new()
        {
            Key = Label, Name = "Label", Group = GateGroup.Meter, Part = PartKindName.Screen, PanelSize = new(4, 1), TextName = "Text", Inputs = none, Outputs = none,
            Description = "A plate with a text", Settings = new[] { GateSetting.Number("Width", 4f, 2f, 16f, isWhole: true) }, Work = (_, _) => { }
        }
    };

    private static string[] none => Array.Empty<string>();
    private static GateSetting From() => GateSetting.Number("From", 0f, -1000000f, 1000000f);
    private static GateSetting To() => GateSetting.Number("To", 100f, -1000000f, 1000000f);

    private static GateType Switch(string key, string name, string part, Vector2Int size, string output, string description) => new()
    {
        Key = key, Name = name, Group = GateGroup.Control, Part = part, PanelSize = size, TextName = "Name", Memory = 1, Description = description,
        Inputs = none, Outputs = new[] { output }, Work = (gate, _) => gate.Out[0] = ToNumber(IsOn(gate.Memory[0]))
    };

    private static GateType Slider(string key, string name, string part, Vector2Int size) => new()
    {
        Key = key, Name = name, Group = GateGroup.Control, Part = part, PanelSize = size, TextName = "Name", Memory = 1,
        Description = "Tells a number between the two you set here", Inputs = none, Outputs = new[] { "Value" },
        Settings = new[] { From(), To(), GateSetting.Choice("Numbers", "Whole", "With decimals") },
        Work = (gate, _) =>
        {
            float value = Mathf.Lerp(gate.Settings[0], gate.Settings[1], gate.Memory[0]);
            gate.Out[0] = IsOn(gate.Settings[2]) ? value : Mathf.Round(value);
        }
    };

    private static GateType Meter(string key, string name, string part, Vector2Int size, string description) => new()
    {
        Key = key, Name = name, Group = GateGroup.Meter, Part = part, PanelSize = size, TextName = "Name", Description = description,
        Inputs = new[] { "Value" }, Outputs = none, Settings = new[] { From(), To() }, Work = (_, _) => { }
    };

    // ---- What the hand does ----

    public static void Hold(Gate button) => button.Memory[0] = ShortestPress;

    // 0 to 1, for a needle or bar. From can be the higher one.
    public static float GetPart(Gate meter) => Mathf.InverseLerp(meter.Settings[0], meter.Settings[1], meter.In[0]);

    public static LampColor GetColor(Gate gate) => gate.Settings[0] switch
    {
        0f => LampColor.Red,
        1f => LampColor.Green,
        2f => LampColor.Amber,
        3f => LampColor.Blue,
        _ => LampColor.White
    };

    public static Vector2Int GetSize(GateType type, float[] settings) =>
        type.Key == Label ? new Vector2Int((int)settings[0], type.PanelSize.y) : type.PanelSize;
}

// The words that the moving parts of the models start with, see PartKind
public static class PartKindName
{
    public const string Button = "Button", Switch = "Switch", Key = "Key", Selector = "Selector", Lever = "Lever", Slider = "Slider", Knob = "Knob",
        Cover = "Cover", Lamp = "Lamp", Needle = "Needle", Glow = "Glow", Screen = "Screen";
}
