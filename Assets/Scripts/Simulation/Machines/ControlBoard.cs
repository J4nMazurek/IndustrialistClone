using System;
using System.Collections.Generic;
using UnityEngine;

public enum LampColor { Off, White, Green, Amber, Red, Blue }

// Everything about a building that can be read and set. The hand of the player and logic both use it (Signals), and it
// says what the buttons, levers, lamps and gauges on its model do. BuildSignals and its BuildTask fill it, and the parts
// on the model find their line by name: Lever_Feed on the model is the control "Feed" on the board.
// If two kinds of parts have the same name, the board can have the whole one, like "Slider_Pump_01".
// A part whose name ends in a number that isn't on the board uses the one without it, so there can be two of them.
public class ControlBoard
{
    // Something the player can work on the model. All values go from 0 to 1. Every one is also a signal, with the same name.
    public class Control
    {
        public string Label;            // what it is
        public Func<float> Get;
        public Action<float> Set;
        public Func<string> GetText;    // its value in words, null = in percent
        public Func<string> GetLock;    // why it can't be used now, null = it can
        public Action<float> Hold;      // for a button that does something as long as it's held, with the seconds
        public float Step = 0.05f;      // of a lever or slider, for one tick of the mouse wheel
        public float Turns = 1f;        // of a hand wheel, selector or key, from 0 to 1
        public int Stops = 2;           // places of a selector
        public NumberEntry Entry;       // for a number that is typed
        public Action Refused;          // somebody tried it while it was locked
        public Func<bool> IsHidden;     // out of reach, like a key under a shut cover

        // For its signal
        public SignalKind Kind = SignalKind.Number;
        public string Unit = "%";
        public float Most = 100f;       // what it is at 1, in that unit
        public bool OnlyByHand;         // no signal for it
        public Signal Signal { get; set; }

        // The hand of the player, so everybody can see who did it
        public void SetByHand(float value)
        {
            if (Signal != null) Signal.Set(value * Most, SetBy.Hand);
            else Set(value);
        }

        public string Text => GetText != null ? GetText() : $"{Mathf.RoundToInt(Get() * 100f)} %";
        public string Lock => GetLock?.Invoke();
    }

    public readonly struct Lamp
    {
        public readonly LampColor Color;
        public readonly bool IsBlinking;
        public readonly Color32? Mixed;   // any other colour, instead of the usual ones

        public Lamp(LampColor color, bool isBlinking = false)
        {
            Color = color;
            IsBlinking = isBlinking;
            Mixed = null;
        }

        public Lamp(Color32 mixed)
        {
            Color = LampColor.Off;
            IsBlinking = false;
            Mixed = mixed;
        }
    }

    private readonly Dictionary<string, Control> controls = new();
    private readonly Dictionary<string, Func<float>> readings = new();
    private readonly Dictionary<string, Func<Lamp>> lamps = new();
    private readonly Dictionary<string, ControlScreen> screens = new();
    private readonly Dictionary<string, Func<string>> texts = new();
    private readonly Dictionary<string, Signal> signals = new();
    private readonly List<Signal> signalList = new();

    // In a fixed order: first what every building has, then its own
    public IReadOnlyList<Signal> Signals => signalList;

    public void AddSignal(Signal signal)
    {
        signals.Add(signal.Key, signal);
        signalList.Add(signal);
    }

    public void RemoveSignal(string key)
    {
        if (signals.Remove(key, out Signal signal)) signalList.Remove(signal);
    }

    // What is on the model, but not the signals. For a control panel that the player changes.
    public void ClearParts()
    {
        controls.Clear();
        readings.Clear();
        lamps.Clear();
        screens.Clear();
    }

    // By its key, always the exact one
    public bool TryGetSignal(string key, out Signal signal) => signals.TryGetValue(key, out signal);

    public void AddNumber(string key, Func<string> getName, string unit, float min, float max, Func<float> get, Action<float> set = null) =>
        AddSignal(new Signal { Key = key, GetName = getName, Unit = unit, Min = min, Max = max, Get = get, Change = set });

    // What it reads goes from 0 to 1
    public void AddPercent(string key, Func<string> getName, Func<float> get) =>
        AddNumber(key, getName, "%", 0f, 100f, () => get() * 100f);

    public void AddOnOff(string key, string name, Func<bool> get, Action<bool> set = null, Func<string> getLock = null) => AddSignal(new Signal
    {
        Key = key, GetName = () => name, Kind = SignalKind.Switch, Get = () => get() ? 1f : 0f,
        Change = set != null ? value => set(value > 0.5f) : null, GetLock = getLock
    });

    public void AddOptions(string key, string name, string[] options, Func<int> get, Action<int> set) => AddSignal(new Signal
    {
        Key = key, GetName = () => name, Kind = SignalKind.Options, Options = options, Max = options.Length - 1,
        Get = () => get(), Change = value => set((int)value)
    });

    public void Add(string name, Control control)
    {
        controls.Add(name, control);
        if (control.OnlyByHand) return;
        bool isNumber = control.Kind == SignalKind.Number;
        if (!isNumber) (control.Unit, control.Most) = ("", 1f);
        control.Signal = new Signal
        {
            Key = name, GetName = () => control.Label, Kind = control.Kind, Unit = control.Unit, Max = control.Most,
            Get = () => control.Get() * control.Most, Change = value => control.Set(value / control.Most), GetLock = control.GetLock
        };
        AddSignal(control.Signal);
    }

    // A button: does something once
    public void AddButton(string name, string label, Action pressed, Func<string> getText = null, Func<string> getLock = null) =>
        Add(name, new Control { Kind = SignalKind.Button, Label = label, Get = () => 0f, Set = _ => pressed(), GetText = getText ?? (() => ""), GetLock = getLock });

    public void AddSwitch(string name, string label, Func<bool> get, Action<bool> set, string off = "Off", string on = "On",
        Func<string> getLock = null) =>
        Add(name, new Control
        {
            Kind = SignalKind.Switch, Label = label, Get = () => get() ? 1f : 0f, Set = value => set(value > 0.5f),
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
