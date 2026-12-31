using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The settings of one gate: a number to type, or a button that goes to the next word. For the gates in the factory and
// for the ones on a circuit board.
public class GateSettingsView : VisualElement
{
    public event Action Changed;
    public event Action Finished;   // the player is done with it, so not after every letter

    private readonly Gate gate;

    public GateSettingsView(Gate gate, bool isInWorld)
    {
        this.gate = gate;
        AddToClassList("gate-settings");
        if (gate.Type.TextName != null) AddText();
        for (int i = 0; i < gate.Type.Settings.Length; i++)
            if (!gate.Type.Settings[i].SetsPins || !isInWorld) AddSetting(i);   // one in the factory always has the same pins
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
        Add(CreateBox("gate-setting", Text(gate.Type.TextName, "gate-setting-name"), field));
    }

    private void AddSetting(int index)
    {
        GateSetting setting = gate.Type.Settings[index];
        VisualElement row = CreateBox("gate-setting", Text(setting.Name, "gate-setting-name"));
        Add(row);
        if (setting.Options != null)
        {
            Label chosen = Text(setting.Options[(int)gate.Settings[index]]);
            row.Add(CreateButton("gate-option", () =>
            {
                Set(index, (gate.Settings[index] + 1) % setting.Options.Length);
                chosen.text = setting.Options[(int)gate.Settings[index]];
            }, chosen));
            return;
        }

        TextField field = new() { value = Write(gate.Settings[index]), isDelayed = true };
        field.AddToClassList("gate-number");
        field.RegisterValueChangedCallback(change =>
        {
            if (float.TryParse(change.newValue.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float number))
                Set(index, number);
            field.SetValueWithoutNotify(Write(gate.Settings[index]));
        });
        row.Add(field);
        if (setting.Unit.Length > 0) row.Add(Text(setting.Unit, "gate-unit"));
    }

    private void Set(int index, float value)
    {
        gate.Settings[index] = gate.Type.Settings[index].Fit(value);
        Changed?.Invoke();
        Finished?.Invoke();
    }

    private static string Write(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
