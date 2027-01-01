using System;
using System.Collections.Generic;
using UnityEngine;
using static Gate;

// All kinds of gates. A new one only has to be added here. It then works on circuit boards, and with a building that has
// a GateTaskDefinition with its key also in the factory.
public static class GateTypes
{
    private static readonly string[] letters = { "A", "B", "C", "D", "E", "F", "G", "H" };
    private static readonly string[] bits = { "Bit 1", "Bit 2", "Bit 3", "Bit 4", "Bit 5", "Bit 6", "Bit 7", "Bit 8" };
    private static readonly string[] places = { "0", "1", "2", "3", "4", "5", "6", "7" };

    public const string BoardInput = "Input", BoardOutput = "Output";

    private const int StorageSize = 256;
    private const float Biggest = 1000000f;

    public static readonly GateType[] All =
    {
        // ---- Logic ----
        Compare("And", "AND", "&", "On when all of its inputs are on", (a, b) => a & b),
        Compare("Or", "OR", "≥1", "On when at least one of its inputs is on", (a, b) => a | b),
        Compare("Xor", "XOR", "=1", "On when an odd number of its inputs is on. With two: when they are different", (a, b) => a ^ b),
        Compare("Nand", "NAND", "&", "Off when all of its inputs are on", (a, b) => a & b, true),
        Compare("Nor", "NOR", "≥1", "Off when at least one of its inputs is on", (a, b) => a | b, true),
        Compare("Xnor", "XNOR", "=1", "With two inputs: on when they are the same", (a, b) => a ^ b, true),
        new()
        {
            Key = "Not", Name = "NOT", Symbol = "1", Description = "On when its input is off, and the other way around",
            Inputs = new[] { "In" }, Settings = new[] { WorksWith() },
            Work = (gate, _) => gate.Out[0] = IsOn(gate.Settings[0]) ? ~ToBits(gate.In[0]) & BusMask : ToNumber(!gate.IsInOn(0))
        },
        new()
        {
            Key = "Relay", Name = "Relay", Symbol = "→", Description = "Lets a signal through while Open is on. Without anything on Open it always does",
            Inputs = new[] { "In", "Open" }, Work = (gate, _) => gate.Out[0] = gate.IsInOn(1, true) ? gate.In[0] : 0f
        },

        // ---- Memory ----
        new()
        {
            Key = "Memory", Name = "Memory", Symbol = "M", Group = GateGroup.Memory,
            Description = "Keeps what is on Value when Store goes on, until Clear. With nothing on Value it goes on",
            Inputs = new[] { "Value", "Store", "Clear" }, Memory = 1,
            Settings = new[] { GateSetting.Choice("Stores", "When Store goes on", "As long as Store is on") },
            Work = (gate, _) =>
            {
                bool wentOn = gate.HasGoneOn(1, 0);
                if (wentOn || (IsOn(gate.Settings[0]) && gate.IsInOn(1))) gate.Out[0] = gate.GetIn(0, 1f);
                if (gate.IsInOn(2)) gate.Out[0] = 0f;
            }
        },
        new()
        {
            Key = "Toggle", Name = "Toggle", Symbol = "T", Group = GateGroup.Memory,
            Description = "Every time Flip goes on, it goes from off to on or back. Turns a button into a switch",
            Inputs = new[] { "Flip", "Clear" }, Memory = 1,
            Work = (gate, _) =>
            {
                if (gate.HasGoneOn(0, 0)) gate.Out[0] = ToNumber(!IsOn(gate.Out[0]));
                if (gate.IsInOn(1)) gate.Out[0] = 0f;
            }
        },
        new()
        {
            Key = "Counter", Name = "Counter", Symbol = "123", Group = GateGroup.Memory,
            Description = "Counts how often Up and Down go on",
            Inputs = new[] { "Up", "Down", "Reset" }, Outputs = new[] { "Count", "At the end" }, Memory = 2,
            Settings = new[] { GateSetting.Number("Counts to", 9f, 1f, Biggest, isWhole: true), GateSetting.Choice("At the end", "Stops", "Starts again") },
            Work = (gate, _) =>
            {
                float count = gate.Out[0], most = gate.Settings[0];
                if (gate.HasGoneOn(0, 0)) count++;
                if (gate.HasGoneOn(1, 1)) count--;
                if (IsOn(gate.Settings[1])) count = count > most ? 0f : count < 0f ? most : count;
                gate.Out[0] = gate.IsInOn(2) ? 0f : Mathf.Clamp(count, 0f, most);
                gate.Out[1] = ToNumber(gate.Out[0] >= most);
            }
        },
        new()
        {
            Key = "Storage", Name = "Storage", Symbol = "RAM", Group = GateGroup.Memory,
            Description = "Remembers 256 numbers. Shows the one at Place, and Write puts Value there",
            Inputs = new[] { "Place", "Value", "Write" }, Memory = StorageSize,
            Work = (gate, _) =>
            {
                int place = ToBits(gate.In[0]) % StorageSize;
                if (gate.IsInOn(2)) gate.Memory[place] = gate.In[1];
                gate.Out[0] = gate.Memory[place];
            }
        },

        // ---- Time ----
        new()
        {
            Key = "Delay", IsTimed = true, Name = "Delay", Symbol = "…", Group = GateGroup.Time, Description = "Everything that goes in comes out later",
            Inputs = new[] { "In" }, Settings = new[] { Seconds("Waits", 1f) },
            Work = (gate, time) => gate.Out[0] = gate.Delay(gate.In[0], gate.Settings[0], time, gate.Out[0])
        },
        new()
        {
            Key = "Timer", IsTimed = true, Name = "Timer", Symbol = "t", Group = GateGroup.Time,
            Description = "Goes on when In has been on for long enough, and off together with In",
            Inputs = new[] { "In" }, Outputs = new[] { "Out", "Time left" }, Memory = 1, Settings = new[] { Seconds("After", 5f) },
            Work = (gate, time) =>
            {
                gate.Memory[0] = gate.IsInOn(0) ? Mathf.Min(gate.Memory[0] + time, gate.Settings[0]) : 0f;
                float left = gate.Settings[0] - gate.Memory[0];
                gate.Out[0] = ToNumber(gate.IsInOn(0) && left < time * 0.5f + 0.001f);   // the time is 0 when it works twice in a step
                gate.Out[1] = gate.IsInOn(0) ? Mathf.Max(0f, left) : 0f;
            }
        },
        new()
        {
            Key = "Pulse", IsTimed = true, Name = "Pulse", Symbol = "⎍", Group = GateGroup.Time,
            Description = "Goes on for a set time when In goes on, however long that stays on",
            Inputs = new[] { "In" }, Memory = 2, Settings = new[] { Seconds("Stays on for", 0.5f) },
            Work = (gate, time) =>
            {
                gate.Memory[1] = gate.HasGoneOn(0, 0) ? gate.Settings[0] : gate.Memory[1] - time;
                gate.Out[0] = ToNumber(gate.Memory[1] > time * 0.5f);
            }
        },
        new()
        {
            Key = "Clock", IsTimed = true, Name = "Clock", Symbol = "⎍⎍", Group = GateGroup.Time,
            Description = "Goes on and off all the time, as long as Run is on. Without anything on Run it always does",
            Inputs = new[] { "Run" }, Memory = 1, Settings = new[] { Seconds("On for", 1f), Seconds("Off for", 1f) },
            Work = (gate, time) =>
            {
                if (!gate.IsInOn(0, true))
                {
                    gate.Memory[0] = gate.Out[0] = 0f;
                    return;
                }
                gate.Out[0] = ToNumber(gate.Memory[0] < gate.Settings[0] - time * 0.5f);
                gate.Memory[0] += time;
                float round = gate.Settings[0] + gate.Settings[1];
                if (gate.Memory[0] >= round - time * 0.5f) gate.Memory[0] = 0f;
            }
        },

        // ---- Numbers ----
        new()
        {
            Key = "Number", Name = "Number", Symbol = "5", Group = GateGroup.Numbers, Description = "Always gives the same number",
            Settings = new[] { GateSetting.Number("Number", 1f, -Biggest, Biggest) }, Work = (gate, _) => gate.Out[0] = gate.Settings[0]
        },
        new()
        {
            Key = "Compare", Name = "Compare", Symbol = "A>B", Group = GateGroup.Numbers,
            Description = "Tells which of two numbers is bigger. Without anything on B it takes the number you set",
            Inputs = new[] { "A", "B" }, Outputs = new[] { "A is bigger", "The same", "B is bigger" },
            Settings = new[] { GateSetting.Number("B", 50f, -Biggest, Biggest) },
            Work = (gate, _) =>
            {
                float a = gate.In[0], b = gate.GetIn(1, gate.Settings[0]);
                bool isSame = Mathf.Approximately(a, b);
                gate.Out[0] = ToNumber(a > b && !isSame);
                gate.Out[1] = ToNumber(isSame);
                gate.Out[2] = ToNumber(a < b && !isSame);
            }
        },
        new()
        {
            Key = "Keeper", Name = "Level Keeper", Symbol = "↕", Group = GateGroup.Numbers,
            Description = "On at one number and off at another, so a pump doesn't start and stop all the time",
            Inputs = new[] { "In" }, Settings = new[] { GateSetting.Number("Goes on at", 20f, -Biggest, Biggest), GateSetting.Number("Goes off at", 80f, -Biggest, Biggest) },
            Work = (gate, _) =>
            {
                float value = gate.In[0], on = gate.Settings[0], off = gate.Settings[1];
                bool isRising = on >= off;   // goes on when it gets high, like a warning
                if (!gate.IsUsed[0]) gate.Out[0] = 0f;
                else if (isRising ? value >= on : value <= on) gate.Out[0] = 1f;
                else if (isRising ? value <= off : value >= off) gate.Out[0] = 0f;
            }
        },
        new()
        {
            Key = "Math", Name = "Math", Symbol = "+−×÷", Group = GateGroup.Numbers,
            Description = "Works out a number from A and B, or only from A. Pick how from the list. Without anything on B it takes the number you set",
            Inputs = new[] { "A", "B" }, Face = settings => Calculations.All[(int)settings[0]].Symbol,
            Settings = new[]
            {
                Calculations.CreateSetting("Gives"),
                new GateSetting
                {
                    Name = "B", Usual = 1f, Least = -Biggest, Most = Biggest,
                    IsUsed = settings => Calculations.All[(int)settings[0]].UsesB, UnusedText = "This only uses A. B can stay empty"
                }
            },
            Work = (gate, _) => gate.Out[0] = Calculations.Get((int)gate.Settings[0], gate.In[0], gate.GetIn(1, gate.Settings[1]))
        },
        new()
        {
            Key = "Random", Name = "Random", Symbol = "?", Group = GateGroup.Numbers, Description = "A new whole number every time Next goes on",
            Inputs = new[] { "Next" }, Memory = 1, Settings = new[] { GateSetting.Number("From", 0f, -Biggest, Biggest, isWhole: true), GateSetting.Number("To", 1f, -Biggest, Biggest, isWhole: true) },
            Work = (gate, _) =>
            {
                if (!gate.HasGoneOn(0, 0)) return;
                int from = (int)Mathf.Min(gate.Settings[0], gate.Settings[1]), to = (int)Mathf.Max(gate.Settings[0], gate.Settings[1]);
                gate.Out[0] = UnityEngine.Random.Range(from, to + 1);
            }
        },
        new()
        {
            Key = "Select", Name = "Select", Symbol = "MUX", Group = GateGroup.Numbers,
            Description = "Lets one of its inputs through: the one with the number that is on Which",
            Inputs = new[] { "Which", "0", "1", "2", "3", "4", "5", "6", "7" },
            Work = (gate, _) => gate.Out[0] = gate.In[1 + Mathf.Clamp(Mathf.RoundToInt(gate.In[0]), 0, 7)]
        },

        // ---- Bus ----
        new()
        {
            Key = "Joiner", Name = "Bits to Bus", Symbol = "8→1", Group = GateGroup.Bus, Description = "Puts 8 bits together on one cable, as a number from 0 to 255",
            Inputs = bits, Outputs = new[] { "Bus" },
            Work = (gate, _) =>
            {
                int bus = 0;
                for (int i = 0; i < BusBits; i++) if (gate.IsInOn(i)) bus |= 1 << i;
                gate.Out[0] = bus;
            }
        },
        new()
        {
            Key = "Splitter", Name = "Bus to Bits", Symbol = "1→8", Group = GateGroup.Bus, Description = "Takes a number apart into 8 bits",
            Inputs = new[] { "Bus" }, Outputs = bits, Settings = new[] { GateSetting.Choice("Which bits", "1 to 8", "9 to 16", "17 to 24") },
            Work = (gate, _) =>
            {
                int bus = ToBits(gate.In[0]) >> ((int)gate.Settings[0] * BusBits);
                for (int i = 0; i < BusBits; i++) gate.Out[i] = (bus >> i) & 1;
            }
        },
        new()
        {
            Key = "Adder", Name = "Adder", Symbol = "Σ", Group = GateGroup.Bus,
            Description = "Adds two buses of 8 bits. Carry goes on when it doesn't fit, for the next Adder",
            Inputs = new[] { "A", "B", "Carry in" }, Outputs = new[] { "Sum", "Carry" },
            Work = (gate, _) =>
            {
                int sum = (ToBits(gate.In[0]) & BusMask) + (ToBits(gate.In[1]) & BusMask) + (gate.IsInOn(2) ? 1 : 0);
                gate.Out[0] = sum & BusMask;
                gate.Out[1] = ToNumber(sum > BusMask);
            }
        },
        new()
        {
            Key = "Decoder", Name = "Decoder", Symbol = "DEC", Group = GateGroup.Bus, Description = "Turns on one of its outputs: the one with the number that goes in",
            Inputs = new[] { "Number" }, Outputs = places,
            Work = (gate, _) =>
            {
                int number = gate.IsUsed[0] ? Mathf.RoundToInt(gate.In[0]) : -1;
                for (int i = 0; i < gate.Out.Length; i++) gate.Out[i] = ToNumber(i == number);
            }
        },
        new()
        {
            Key = "Encoder", Name = "Encoder", Symbol = "ENC", Group = GateGroup.Bus, Description = "Gives the number of the input that is on. With more than one, the highest",
            Inputs = places, Outputs = new[] { "Number", "Any" },
            Work = (gate, _) =>
            {
                int highest = Array.FindLastIndex(gate.In, IsOn);
                gate.Out[0] = Mathf.Max(0, highest);
                gate.Out[1] = ToNumber(highest >= 0);
            }
        },
        new()
        {
            Key = "Digits", Name = "Digits", Symbol = "BCD", Group = GateGroup.Bus, Description = "Takes a number apart into its digits",
            Inputs = new[] { "Number" }, Outputs = new[] { "Ones", "Tens", "Hundreds", "Thousands" },
            Work = (gate, _) =>
            {
                int rest = Mathf.Abs(ToBits(Mathf.Abs(gate.In[0])));
                for (int i = 0; i < gate.Out.Length; i++, rest /= 10) gate.Out[i] = rest % 10;
            }
        },

        // ---- Buttons and lamps ----
        new()
        {
            Key = "Button", IsTimed = true, Name = "Button", Symbol = "●", Group = GateGroup.Panel, Description = "On for a moment when you press it",
            Outputs = new[] { "Pressed" }, Memory = 1, LeastSize = new(4, 4), MostSize = new(24, 24), KeepsShape = true, Settings = new[] { Seconds("Stays on for", 0.2f) }, TextName = "Label",
            Work = (gate, time) =>
            {
                gate.Out[0] = ToNumber(gate.IsHeld || gate.Memory[0] > time * 0.5f);
                gate.Memory[0] = Mathf.Max(0f, gate.Memory[0] - time);
            }
        },
        new()
        {
            Key = "Switch", IsTimed = true, Name = "Switch", Symbol = "⏻", Group = GateGroup.Panel, Description = "Stays the way you put it",
            Outputs = new[] { "On" }, Memory = 1, TextName = "Label", LeastSize = new(4, 4), MostSize = new(24, 24), KeepsShape = true, Work = (gate, _) => gate.Out[0] = gate.Memory[0]
        },
        new()
        {
            Key = "Lamp", Name = "Lamp", Symbol = "○", Group = GateGroup.Panel, Description = "Shines while On is on",
            Inputs = new[] { "On" }, Outputs = new string[0], TextName = "Label", LeastSize = new(4, 4), MostSize = new(32, 32), KeepsShape = true,
            Settings = new[] { GateSetting.Choice("Colour", "White", "Red", "Yellow", "Green", "Blue") }, Work = (_, _) => { }
        },
        new()
        {
            Key = "ColorLamp", Name = "Colour Lamp", Symbol = "RGB", Group = GateGroup.Panel, Description = "Mixes any colour from red, green and blue, each from 0 to 255",
            Inputs = new[] { "Red", "Green", "Blue" }, Outputs = new string[0], TextName = "Label", LeastSize = new(4, 8), MostSize = new(32, 32), Work = (_, _) => { }
        },
        new()
        {
            Key = "Display", Name = "Number Display", Symbol = "888", Group = GateGroup.Panel, Description = "Shows a number, from one cable",
            Inputs = new[] { "Number" }, Outputs = new string[0], TextName = "Label", LeastSize = new(6, 4), MostSize = new(96, 48),
            Settings = new[] { GateSetting.Number("Digits after the point", 0f, 0f, 3f, isWhole: true) }, Work = (_, _) => { }
        },
        new()
        {
            Key = "TextDisplay", Name = "Text Display", Symbol = "Abc", Group = GateGroup.Panel, HasLines = true, TextName = "Lines",
            Description = "Shows one of the lines you type: the first when Line is 0, the second when it is 1. {A} in a line is the number on A",
            Inputs = new[] { "Line", "A", "B", "C", "D" }, Outputs = new string[0], LeastSize = new(10, 12), MostSize = new(128, 96), Work = (_, _) => { }
        },

        // ---- What a circuit board has to the outside ----
        new()
        {
            Key = BoardInput, Name = "Input", Symbol = "→", Group = GateGroup.Board, TextName = "Name",
            Description = "Something that comes into this board or chip", Inputs = new[] { "In" }, Work = (gate, _) => gate.Out[0] = gate.In[0]
        },
        new()
        {
            Key = BoardOutput, Name = "Output", Symbol = "→", Group = GateGroup.Board, TextName = "Name",
            Description = "Something that this board or chip tells", Inputs = new[] { "In" }, Work = (gate, _) => gate.Out[0] = gate.In[0]
        }
    };

    // The kinds the player works by hand. What the hand does is in Memory.
    public static bool IsButton(GateType type) => type.Key == "Button";
    public static bool IsSwitch(GateType type) => type.Key == "Switch";
    public static bool IsPressable(GateType type) => IsButton(type) || IsSwitch(type);

    private const int BusMask = (1 << BusBits) - 1;

    private static readonly Dictionary<string, GateType> byKey = Index();

    public static bool TryFind(string key, out GateType type) => byKey.TryGetValue(key ?? "", out type);

    private static Dictionary<string, GateType> Index()
    {
        Dictionary<string, GateType> index = new();
        foreach (GateType type in All) index.Add(type.Key, type);
        foreach (GateType type in PanelTypes.All) index.Add(type.Key, type);
        return index;
    }

    private static GateSetting WorksWith() => GateSetting.Choice("Works with", "On and off", "Every bit of a bus");

    private static GateSetting Seconds(string name, float usual) => GateSetting.Number(name, usual, 0.1f, 3600f, "s");

    // AND, OR and so on. Inputs that nothing is connected to don't count, so one gate does for 2 to 8 of them.
    private static GateType Compare(string key, string name, string symbol, string description, Func<int, int, int> join, bool isTurned = false) => new()
    {
        Key = key, Name = name, Symbol = symbol, Description = description, Inputs = letters,
        Settings = new[] { WorksWith(), GateSetting.Pins(2, letters.Length) },
        Work = (gate, _) =>
        {
            bool isBus = IsOn(gate.Settings[0]), hasAny = false;
            int result = 0;
            for (int pin = 0; pin < gate.In.Length; pin++)
            {
                if (!gate.IsUsed[pin]) continue;
                int value = isBus ? ToBits(gate.In[pin]) & BusMask : gate.IsInOn(pin) ? 1 : 0;
                result = hasAny ? join(result, value) : value;
                hasAny = true;
            }
            gate.Out[0] = !hasAny ? 0f : isTurned ? ~result & (isBus ? BusMask : 1) : result;
        }
    };
}
