using UnityEngine.UIElements;

// The dot in the middle of the screen in operate mode, and below it what you look at and how to use it
public class ControlSign
{
    private readonly VisualElement dot, root;
    private readonly Label title, value, hint;
    private string shownTitle, shownValue, shownHint;

    public ControlSign(VisualElement hud)
    {
        dot = hud.Q("aim-dot");
        root = hud.Q("control-sign");
        title = hud.Q<Label>("control-title");
        value = hud.Q<Label>("control-value");
        hint = hud.Q<Label>("control-hint");
    }

    // Called every frame, so it only touches what changed
    public void Show(ControlHand hand, bool isPanelOpen)
    {
        bool isShown = hand.Title != null && !isPanelOpen;
        dot.EnableInClassList("shown", (hand.IsNearControls || isShown) && !isPanelOpen);
        dot.EnableInClassList("aiming", isShown);
        root.EnableInClassList("shown", isShown);
        root.EnableInClassList("locked", hand.IsLocked);
        root.EnableInClassList("holding", hand.IsHolding);
        if (!isShown) return;

        Set(title, ref shownTitle, hand.Title);
        if (Set(value, ref shownValue, hand.Value)) value.style.display = hand.Value.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (Set(hint, ref shownHint, hand.Hint)) hint.style.display = hand.Hint.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private static bool Set(Label label, ref string shown, string text)
    {
        if (shown == text) return false;
        label.text = shown = text;
        return true;
    }
}
