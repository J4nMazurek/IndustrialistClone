using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The panel with the signals of one building: what it tells on the left, what it listens to on the right, with the
// cables on them. In logic mode a click on one starts or ends a cable. At the top are the settings of a gate.
public class SignalsView
{
    private const long RefreshTime = 100;   // milliseconds, as long as a step of the world

    public event Action<DataEnd, bool> Picked;       // true = it was clicked as something that listens
    public event Action<DataWire> RemoveWanted;

    private readonly VisualElement root, settings, tells, listens;
    private readonly Label title, hint;
    private readonly ScrollView scroll;
    private readonly List<(Signal signal, Label label)> values = new();

    private GateSettingsView gateSettings;   // or null
    private Build build;
    private DataEnd? start;
    private bool startsAtInput, canPick;

    public SignalsView(VisualElement root)
    {
        this.root = root;
        title = root.Q<Label>("signals-title");
        hint = root.Q<Label>("signals-hint");
        settings = root.Q("signals-settings");
        tells = root.Q("signals-tell");
        listens = root.Q("signals-listen");
        scroll = root.Q<ScrollView>("signals-scroll");
        root.schedule.Execute(RefreshValues).Every(RefreshTime);
    }

    // start is the other end of the cable in hand, null = none. Without canPick it only shows them.
    public void Open(Build build, DataEnd? start, bool startsAtInput, bool canPick)
    {
        Close();
        (this.build, this.start, this.startsAtInput, this.canPick) = (build, start, startsAtInput, canPick);
        title.text = build.Definition.Title;
        scroll.scrollOffset = Vector2.zero;
        FillSettings();
        Fill();
    }

    // Every time it closes, whatever closed it
    public void Close()
    {
        gateSettings?.Take();
        gateSettings = null;
    }

    // After a cable came or went
    public void Fill()
    {
        values.Clear();
        tells.Clear();
        listens.Clear();
        hint.text = Tighten(GetHint());
        foreach (Signal signal in build.Board.Signals)
        {
            if (DataWires.CanRead(signal)) tells.Add(CreateRow(signal, false));
            if (DataWires.CanSet(signal)) listens.Add(CreateRow(signal, true));
        }
        if (tells.childCount == 0) tells.Add(Text("Nothing", "empty"));
        if (listens.childCount == 0) listens.Add(Text("Nothing", "empty"));
        tells.parent.EnableInClassList("faded", start != null && !startsAtInput);
        listens.parent.EnableInClassList("faded", start != null && startsAtInput);
    }

    private string GetHint()
    {
        if (!canPick) return "Lay cables in logic mode";
        if (start is not DataEnd other || !other.TryGetSignal(out Signal signal)) return "Click a signal to start a cable there";
        string name = $"{other.Build.Definition.Title}, {signal.Name}";
        return startsAtInput ? $"Click what goes to: {name}" : $"Click what listens to: {name}";
    }

    private VisualElement CreateRow(Signal signal, bool isListening)
    {
        DataEnd end = new(build, signal.Key);
        Label value = Text(signal.Text, "signal-value");
        values.Add((signal, value));
        bool fits = canPick && (start == null || startsAtInput != isListening);
        Button button = CreateButton("signal", () => Picked?.Invoke(end, isListening), Name(signal.Name, "signal-name"), value);
        button.SetEnabled(fits);

        VisualElement row = CreateBox("signal-row", button);
        foreach (DataWire wire in build.DataWires)
        {
            DataEnd own = isListening ? wire.To : wire.From, other = isListening ? wire.From : wire.To;
            if (!own.Equals(end)) continue;
            Signal otherSignal = isListening ? wire.Source : wire.Target;
            row.Add(CreateBox("signal-cable",
                Name($"{(isListening ? "From" : "To")} {other.Build.Definition.Title}, {otherSignal.Name}", "signal-other"),
                CreateButton("signal-remove", () => RemoveWanted?.Invoke(wire), Text("Remove"))));
        }
        return row;
    }

    private void RefreshValues()
    {
        if (root.resolvedStyle.visibility != Visibility.Visible) return;
        foreach ((Signal signal, Label label) in values)
        {
            string text = signal.Text;
            if (label.text != text) label.text = text;
        }
    }

    // ---- Settings ----

    private void FillSettings()
    {
        settings.Clear();
        if (build.Task is not GateTask task)
        {
            settings.style.display = DisplayStyle.None;
            return;
        }
        settings.style.display = DisplayStyle.Flex;
        settings.Add(Name(task.Gate.Type.Description, "gate-about"));
        settings.Add(gateSettings = new GateSettingsView(task.Gate, isInWorld: true));
    }
}
