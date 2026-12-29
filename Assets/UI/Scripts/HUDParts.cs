using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

// Small building blocks shared by the parts of the HUD
public static class HUDParts
{
    public static VisualElement Box(string style, params VisualElement[] children)
    {
        VisualElement box = new() { pickingMode = PickingMode.Ignore };
        return Fill(box, style, children);
    }

    public static Button Press(string style, Action clicked, params VisualElement[] children)
    {
        Button button = new(clicked) { focusable = false };   // focus stays in the search field
        return Fill(button, style, children);
    }

    public static Label Text(string text, string style = null)
    {
        Label label = new(text) { pickingMode = PickingMode.Ignore };
        return Fill(label, style);
    }

    // A name that may take more than one line. The font's own line spacing is too wide for that.
    public static Label Name(string name, string style) => Text("<line-height=1em>" + name, style);

    public static Image Picture(Sprite sprite, string style) =>
        Fill(new Image { sprite = sprite, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }, style);

    private static T Fill<T>(T element, string style, params VisualElement[] children) where T : VisualElement
    {
        if (style != null)
            foreach (string name in style.Split(' ')) element.AddToClassList(name);
        foreach (VisualElement child in children) element.Add(child);
        return element;
    }

    public static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    public static string Rate(float perSecond) =>
        perSecond.ToString(perSecond >= 100f ? "0" : "G3", CultureInfo.InvariantCulture) + "/s";

    public static string Degrees(float temperature) =>
        temperature.ToString("0", CultureInfo.InvariantCulture) + " °C";

    // From kW to "40 kW" or "1.5 MW", and from kJ to "12 MJ"
    public static string Power(float kilowatts) => Scale(kilowatts, "kW", "MW");
    public static string Energy(float kilojoules) => Scale(kilojoules, "kJ", "MJ");

    private static string Scale(float value, string small, string big)
    {
        if (Mathf.Abs(value) >= 999.5f)
            return (value / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + " " + big;
        return value.ToString("0", CultureInfo.InvariantCulture) + " " + small;
    }

    // What a building does with power in one line. Null if it does nothing with it.
    public static string DescribePower(PowerDefinition power) => power.Role switch
    {
        PowerRole.User when power.Power > 0f => $"uses {Power(power.Power)}",
        PowerRole.Generator when power.Source is PowerSource.Sun or PowerSource.Wind =>
            $"makes up to {Power(power.Power)}",
        PowerRole.Generator => $"makes {Power(power.Power)}",
        PowerRole.Battery => $"stores {Energy(power.Stores)}, gives {Power(power.Power)}",
        PowerRole.Pole => $"carries {Power(power.Power)}, reaches {power.Range:0} m" +
            (!power.HasHigh ? "" : power.HasNormal ? ", joins high voltage to the rest" : ", needs a Substation"),
        _ => null
    };

    // What the wires of a building can go to
    public static string DescribeWires(PowerDefinition power) =>
        !power.HasHigh ? "Connects to everything except high voltage"
        : power.HasNormal ? "Joins high voltage to everything else"
        : "Connects to high voltage poles and Substations";

    public static bool Matches(string name, string query) =>
        name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

    // Starts an element in the look of a style and lets it move back to its normal one
    public static void PlayFrom(VisualElement element, string style)
    {
        element.AddToClassList(style);
        element.schedule.Execute(() => element.RemoveFromClassList(style)).StartingIn(20);
    }
}

// Fades a panel in and out. It is hidden once it has faded, so it can't be in the way.
public class HUDPanel
{
    private const long FadeTime = 200;   // a bit longer than the transition in the style sheet

    private readonly VisualElement element;
    private IVisualElementScheduledItem hideTask;
    private bool isOpen;

    public HUDPanel(VisualElement element) => this.element = element;

    public void SetOpen(bool open)
    {
        if (isOpen == open) return;
        isOpen = open;
        hideTask?.Pause();
        element.EnableInClassList("open", open);
        if (open) element.style.visibility = Visibility.Visible;
        else hideTask = element.schedule.Execute(() => element.style.visibility = Visibility.Hidden)
            .StartingIn(FadeTime);
    }
}

// The search field of a panel. It keeps the focus while the panel is open, so typing always searches.
// The number keys switch modes, so they never end up in the text.
public class HUDSearch
{
    private readonly TextField field;

    public string Query { get; private set; } = "";

    public event Action Changed;
    public event Action Submitted;
    public event Action ErasedEmpty;   // backspace without any text left

    public HUDSearch(TextField field)
    {
        this.field = field;
        field.RegisterValueChangedCallback(evt =>
        {
            evt.StopPropagation();
            Set(evt.newValue);
        });
        field.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
    }

    public void Set(string text)
    {
        string query = "";
        foreach (char letter in text)
            if (!char.IsDigit(letter)) query += letter;
        if (field.value != query) field.SetValueWithoutNotify(query);

        query = query.Trim();
        if (query == Query) return;
        Query = query;
        Changed?.Invoke();
    }

    public void KeepFocus()
    {
        if (field.focusController == null) return;
        if (field.focusController.focusedElement is VisualElement focused &&
            (focused == field || field.Contains(focused))) return;
        field.Focus();
    }

    public void Blur() => field.Blur();

    private void OnKeyDown(KeyDownEvent evt)
    {
        if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Submitted?.Invoke();
        else if (evt.keyCode == KeyCode.Backspace && field.value.Length == 0) ErasedEmpty?.Invoke();
        else if (evt.keyCode != KeyCode.Escape) return;   // the HUD handles escape, the field would undo the text
        evt.StopImmediatePropagation();
    }
}
