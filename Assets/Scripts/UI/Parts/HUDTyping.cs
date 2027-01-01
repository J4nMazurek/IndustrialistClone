using UnityEngine;
using UnityEngine.UIElements;

// Knows in which text field the player is typing, in every panel. The HUD does nothing else with the keys then, and
// escape puts back what was in the field before.
public class HUDTyping
{
    private TextField field;
    private string before;

    public bool IsTyping => field != null;
    public bool IsSearching => field is { userData: HUDSearch };   // those have rules of their own

    public HUDTyping(VisualElement hud)
    {
        hud.RegisterCallback<FocusInEvent>(change => Follow(change.target as VisualElement));
        hud.RegisterCallback<FocusOutEvent>(_ => field = null);
        // The HUD handles escape. The field would do it too, and then the HUD takes one more step back.
        hud.RegisterCallback<KeyDownEvent>(press =>
        {
            if (IsTyping && !IsSearching && press.keyCode == KeyCode.Escape) press.StopImmediatePropagation();
        }, TrickleDown.TrickleDown);
    }

    private void Follow(VisualElement focused)
    {
        field = focused as TextField ?? focused?.GetFirstAncestorOfType<TextField>();
        before = field?.value;
    }

    // False = the player isn't typing something
    public bool TryCancel()
    {
        if (!IsTyping || IsSearching) return false;
        TextField cancelled = field;
        cancelled.value = before;
        cancelled.Blur();
        field = null;
        return true;
    }

    // The field can be gone without telling it, when its panel is filled again
    public void Refresh()
    {
        if (field != null && field.panel == null) field = null;
    }
}
