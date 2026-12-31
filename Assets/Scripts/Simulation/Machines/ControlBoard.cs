using System;
using System.Collections.Generic;
using UnityEngine;

public enum LampColor { Off, White, Green, Amber, Red, Blue }

// What the buttons, levers, lamps and gauges on a machine do. A BuildTask fills it, and the parts on the model
// find their line by name: Lever_Feed on the model is the control "Feed" on the board.
// If two kinds of parts have the same name, the board can have the whole one, like "Slider_Pump_01".
// A part whose name ends in a number that isn't on the board uses the one without it, so there can be two of them.
public class ControlBoard
{
    // Something the player can work. All values go from 0 to 1.
    public class Control
    {
        public string Label;            // what it is
        public Func<float> Get;
        public Action<float> Set;
        public Func<string> GetText;    // its value in words, null = in percent
        public Func<string> GetLock;    // why it can't be used now, null = it can
        public Action<float> Hold;      // for a button that does something as long as it's held, with the seconds
        public float Step = 0.05f;      // of a lever or slider, for one tick of the mouse wheel

        public string Text => GetText != null ? GetText() : $"{Mathf.RoundToInt(Get() * 100f)} %";
        public string Lock => GetLock?.Invoke();
    }

    public readonly struct Lamp
    {
        public readonly LampColor Color;
        public readonly bool IsBlinking;

        public Lamp(LampColor color, bool isBlinking = false)
        {
            Color = color;
            IsBlinking = isBlinking;
        }
    }

    private readonly Dictionary<string, Control> controls = new();
    private readonly Dictionary<string, Func<float>> readings = new();
    private readonly Dictionary<string, Func<Lamp>> lamps = new();
    private readonly Dictionary<string, ControlScreen> screens = new();
    private readonly Dictionary<string, Func<string>> texts = new();

    public void Add(string name, Control control) => controls.Add(name, control);

    // A button: does something once
    public void AddButton(string name, string label, Action pressed, Func<string> getText = null, Func<string> getLock = null) =>
        Add(name, new Control { Label = label, Get = () => 0f, Set = _ => pressed(), GetText = getText ?? (() => ""), GetLock = getLock });

    public void AddSwitch(string name, string label, Func<bool> get, Action<bool> set, string off = "Off", string on = "On",
        Func<string> getLock = null) =>
        Add(name, new Control
        {
            Label = label, Get = () => get() ? 1f : 0f, Set = value => set(value > 0.5f),
            GetText = () => get() ? on : off, GetLock = getLock
        });

    // Needles, turning and moving parts, and how strong something glows
    public void AddReading(string name, Func<float> get) => readings.Add(name, get);

    public void AddLamp(string name, Func<Lamp> get) => lamps.Add(name, get);

    // Screen_Office on the model shows the screen "Office". Add the lines to what this returns.
    public ControlScreen AddScreen(string name, string title)
    {
        ControlScreen screen = new(title);
        screens.Add(name, screen);
        return screen;
    }

    // A number in the manuals of this machine: {WarmPressure} in the text of the manual
    public void AddText(string name, Func<string> get) => texts.Add(name, get);

    public bool TryGetText(string name, out string text)
    {
        bool isFound = texts.TryGetValue(name, out Func<string> get);
        text = isFound ? get() : null;
        return isFound;
    }

    public bool TryGetScreen(string name, out ControlScreen screen) => TryFind(screens, name, out screen);
    public bool TryGetControl(string name, out Control control) => TryFind(controls, name, out control);
    public bool TryGetReading(string name, out Func<float> get) => TryFind(readings, name, out get);
    public bool TryGetLamp(string name, out Func<Lamp> get) => TryFind(lamps, name, out get);

    private static bool TryFind<T>(Dictionary<string, T> all, string name, out T found)
    {
        if (all.TryGetValue(name, out found)) return true;
        int end = name.LastIndexOf('_');
        return end > 0 && int.TryParse(name.Substring(end + 1), out _) && all.TryGetValue(name.Substring(0, end), out found);
    }
}
