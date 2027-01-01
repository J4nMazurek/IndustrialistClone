using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// On the right of the editor: the number that a lever, slider, knob, selector or Number Input gives now. The player can
// type another one, which is the same as putting it there by hand. It counts as soon as the player does anything else, also
// without Enter.
public class PanelValueView : VisualElement
{
    private const long RefreshTime = 200;   // milliseconds

    private readonly CircuitEditor editor;
    private readonly PanelTask panel;
    private readonly int part;
    private readonly TextField field;
    private string typed;   // null = nothing new

    public PanelValueView(CircuitEditor editor, int part)
    {
        (this.editor, this.part, panel) = (editor, part, editor.Task as PanelTask);
        AddToClassList("gate-settings");
        field = new TextField();
        field.AddToClassList("gate-number");
        field.RegisterValueChangedCallback(change => typed = change.newValue);
        field.RegisterCallback<KeyDownEvent>(press =>
        {
            if (press.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Take(true);
        }, TrickleDown.TrickleDown);
        field.RegisterCallback<FocusOutEvent>(_ => Take(true));
        RegisterCallback<DetachFromPanelEvent>(_ => Take(false));   // another part was selected, which has done the rest already
        Add(CreateBox("gate-setting", Text("Now", "gate-setting-name"), field));
        Refresh();
        schedule.Execute(() =>
        {
            if (typed == null && (field.focusController?.focusedElement is not VisualElement focused || !field.Contains(focused))) Refresh();
        }).Every(RefreshTime);
    }

    private void Take(bool flushes)
    {
        if (typed == null) return;
        string text = typed.Replace(',', '.');
        typed = null;
        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && !float.IsNaN(number))
        {
            if (flushes) editor.Flush();   // or it still has the range from before
            panel?.SetNumber(part, number);
        }
        Refresh();
    }

    private void Refresh()
    {
        if (editor.FindGate(part) is Gate gate) field.SetValueWithoutNotify(gate.Out[0].ToString("0.######", CultureInfo.InvariantCulture));
    }
}
