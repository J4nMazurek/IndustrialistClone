using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The settings of one gate: a number to type, two buttons next to each other, or a list to pick from. For the gates in
// the factory and for the ones on a circuit board.
// A number only counts when the player is done with it, or a gate that works would get 8 on the way to 80. Whoever shows
// this calls Take before it goes away, so what was typed is never lost.
public class GateSettingsView : VisualElement
{
    public event Action Changed;
    public event Action Finished;   // the player is done with it, so not after every letter

    private readonly Gate gate;
    private readonly List<Action> takes = new();       // of the fields with a number
    private readonly List<Action> refreshes = new();   // of the settings that don't always matter

    public GateSettingsView(Gate gate, bool isInWorld)
    {
        this.gate = gate;
        AddToClassList("gate-settings");
        if (gate.Type.TextName != null) AddText();
        for (int i = 0; i < gate.Type.Settings.Length; i++)
            if (!gate.Type.Settings[i].SetsPins || !isInWorld) AddSetting(i);   // one in the factory always has the same pins
    }

    // Uses the numbers that were typed and not entered yet
    public void Take()
    {
        foreach (Action take in takes) take();
    }

    private void AddText()
    {
        TextField field = new() { value = gate.Text, maxLength = Gate.LongestText, multiline = gate.Type.HasLines };
        field.AddToClassList("gate-text");
        field.EnableInClassList("lines", gate.Type.HasLines);
        field.RegisterValueChangedCallback(change =>
        {
            gate.Text = change.newValue;
            Changed?.Invoke();
        });
        field.RegisterCallback<FocusOutEvent>(_ => Finished?.Invoke());
        if (!gate.Type.HasLines) StopAtEnter(field);
        Add(CreateBox("gate-setting", Text(gate.Type.TextName, "gate-setting-name"), field));
    }

    private void AddSetting(int index)
    {
        GateSetting setting = gate.Type.Settings[index];
        VisualElement value = setting.Options == null ? CreateNumber(index) : setting.Options.Length == 2 ? CreatePair(index) : CreateList(index);
        VisualElement row = CreateBox("gate-setting", Text(setting.Name, "gate-setting-name"), value);
        Add(row);
        if (setting.IsUsed == null) return;

        Label unused = Name(setting.UnusedText, "gate-about");
        Add(unused);
        refreshes.Add(Refresh);
        Refresh();

        void Refresh()
        {
            bool isUsed = setting.IsUsed(gate.Settings);
            row.style.display = isUsed ? DisplayStyle.Flex : DisplayStyle.None;
            unused.style.display = isUsed ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }

    private VisualElement CreateNumber(int index)
    {
        string shown = Write(gate.Settings[index]);
        TextField field = new() { value = shown };
        field.AddToClassList("gate-number");
        field.RegisterCallback<FocusOutEvent>(_ => Take());
        StopAtEnter(field);
        takes.Add(Take);
        string unit = gate.Type.Settings[index].Unit;
        return unit.Length > 0 ? CreateBox("gate-value", field, Text(unit, "gate-unit")) : field;

        void Take()
        {
            if (field.value == shown) return;
            bool isNumber = float.TryParse(field.value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
            shown = Write(isNumber ? gate.Type.Settings[index].Fit(number) : gate.Settings[index]);
            field.SetValueWithoutNotify(shown);   // first, because what hears of it can come back here
            if (isNumber) Set(index, number);
        }
    }

    private VisualElement CreatePair(int index)
    {
        string[] options = gate.Type.Settings[index].Options;
        Button[] buttons = new Button[options.Length];
        for (int i = 0; i < options.Length; i++)
        {
            int option = i;
            buttons[i] = CreateButton("gate-option", () => Pick(option), Name(options[i], null));
        }
        Show();
        return CreateBox("gate-pair", buttons);

        void Pick(int option)
        {
            Set(index, option);
            Show();
        }

        void Show()
        {
            for (int i = 0; i < buttons.Length; i++) buttons[i].EnableInClassList("chosen", i == (int)gate.Settings[index]);
        }
    }

    private VisualElement CreateList(int index)
    {
        GateSetting setting = gate.Type.Settings[index];
        DropDown list = new(setting.Options, (int)gate.Settings[index], setting.Groups, setting.GroupOrder);
        list.Opening += Take;
        list.Picked += option => Set(index, option);
        return list;
    }

    // Enter is done with it, and the keys are for the rest of the panel again
    private static void StopAtEnter(TextField field) => field.RegisterCallback<KeyDownEvent>(press =>
    {
        if (press.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter)) return;
        press.StopImmediatePropagation();
        field.Blur();
    }, TrickleDown.TrickleDown);

    private void Set(int index, float value)
    {
        gate.Settings[index] = gate.Type.Settings[index].Fit(value);
        foreach (Action refresh in refreshes) refresh();
        Changed?.Invoke();
        Finished?.Invoke();
    }

    private static string Write(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
