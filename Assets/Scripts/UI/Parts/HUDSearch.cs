using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

// The search field of a panel. It keeps the focus while the panel is open, so typing always searches.
// The number keys switch modes, so they never end up in the text.
public class HUDSearch
{
    public event Action Changed;
    public event Action Submitted;
    public event Action ErasedEmpty;   // backspace without any text left

    public string Query { get; private set; } = "";
    public bool HasQuery => Query.Length > 0;

    private readonly TextField field;

    public HUDSearch(TextField field)
    {
        this.field = field;
        field.userData = this;   // so HUDTyping knows it
        field.RegisterValueChangedCallback(OnTyped);
        field.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
    }

    public void Set(string text)
    {
        string query = string.Concat(text.Where(letter => !char.IsDigit(letter)));
        if (field.value != query) field.SetValueWithoutNotify(query);

        query = query.Trim();
        if (query == Query) return;
        Query = query;
        Changed?.Invoke();
    }

    public void Clear() => Set("");

    public void KeepFocus()
    {
        if (field.focusController == null) return;
        bool hasFocus = field.focusController.focusedElement is VisualElement focused &&
            (focused == field || field.Contains(focused));
        if (!hasFocus) field.Focus();
    }

    public void Blur() => field.Blur();

    private void OnTyped(ChangeEvent<string> evt)
    {
        evt.StopPropagation();
        Set(evt.newValue);
    }

    private void OnKeyDown(KeyDownEvent evt)
    {
        if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Submitted?.Invoke();
        else if (evt.keyCode == KeyCode.Backspace && field.value.Length == 0) ErasedEmpty?.Invoke();
        else if (evt.keyCode != KeyCode.Escape) return;   // the HUD handles escape, the field would undo the text
        evt.StopImmediatePropagation();
    }
}
