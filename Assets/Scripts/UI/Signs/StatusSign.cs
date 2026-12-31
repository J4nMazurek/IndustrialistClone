using UnityEngine;
using UnityEngine.UIElements;

// The wide sign above the toolbar: the mode, and what a click does with the current tool.
// It also shows a notice for a moment, like what was just undone.
public class StatusSign
{
    private readonly VisualElement root;
    private readonly Label title, hint, cost;
    private (long cost, bool canPay)? shownCost;

    private string shownHint;
    private string noticeTitle = "";   // only shows without a mode, which has its own title
    private string notice = "";
    private float noticeEnd;     // in Time.unscaledTime
    private bool showsNotice;    // as of the last refresh

    private bool HasNotice => Time.unscaledTime < noticeEnd;

    public bool IsOutOfDate => showsNotice != HasNotice;

    public StatusSign(VisualElement root)
    {
        this.root = root;
        title = root.Q<Label>("status-name");
        hint = root.Q<Label>("status-hint");
        cost = root.Q<Label>("status-cost");
    }

    public void ShowNotice(string title, string text, float seconds)
    {
        noticeTitle = title;
        notice = text;
        noticeEnd = Time.unscaledTime + seconds;
    }

    public void EndNotice() => noticeEnd = 0f;

    public void Refresh(ConstructionMode mode, BuildDefinition building, bool isPanelOpen)
    {
        showsNotice = HasNotice;
        title.text = GetTitle(mode, building);
        root.EnableInClassList("shown", title.text.Length > 0 && !isPanelOpen);
        root.EnableInClassList("deleting", mode == ConstructionMode.Delete);
        root.EnableInClassList("wiring", mode == ConstructionMode.Wiring);
        root.EnableInClassList("piping", mode == ConstructionMode.Piping);
        root.EnableInClassList("logic", mode == ConstructionMode.Data);
        root.EnableInClassList("copying", GameHUD.IsCopyMode(mode));
    }

    public void ShowHint(string toolHint, ConstructionMode mode, BuildDefinition building, bool canUseDefault)
    {
        if (mode == ConstructionMode.None && !showsNotice) return;   // the sign isn't there

        string newHint = showsNotice ? notice : toolHint;
        if (string.IsNullOrEmpty(newHint) && canUseDefault) newHint = GetDefaultHint(mode, building);
        if (newHint == shownHint) return;
        shownHint = newHint;
        hint.text = HUDParts.Tighten(newHint);   // a long one takes two lines
    }

    // What a click costs, or gives back if it is less than 0
    public void ShowCost(long newCost, Wallet wallet)
    {
        if (wallet.IsFree || showsNotice) newCost = 0;
        bool canPay = wallet.CanPay(newCost);
        if (shownCost == (newCost, canPay)) return;
        shownCost = (newCost, canPay);
        cost.EnableInClassList("shown", newCost != 0);
        cost.EnableInClassList("too-much", !canPay);
        cost.text = newCost < 0 ? "+" + HUDTexts.Money(-newCost) : HUDTexts.Money(newCost);
    }

    private string GetTitle(ConstructionMode mode, BuildDefinition building) => mode switch
    {
        ConstructionMode.Build => building != null ? building.Title : "",
        ConstructionMode.Wiring => "Wire mode",
        ConstructionMode.Piping => "Pipe mode",
        ConstructionMode.Delete => "Delete mode",
        ConstructionMode.Data => "Logic mode",
        ConstructionMode.Copy => "Copy mode",
        ConstructionMode.Paste => "Paste mode",
        ConstructionMode.Move => "Move mode",
        _ => showsNotice ? noticeTitle : ""
    };

    private static string GetDefaultHint(ConstructionMode mode, BuildDefinition building) => mode switch
    {
        ConstructionMode.Build when building != null && building.Power.Role == PowerRole.Pole =>
            "Click to place it, R to rotate, hold Shift to wire it to the last one",
        ConstructionMode.Build => "Click to place it, R to rotate",
        ConstructionMode.Wiring => "Click a machine or a pole",
        ConstructionMode.Piping => "Drag to draw a pipe, or click two places to connect them",
        ConstructionMode.Data => "Click a building to pick one of its signals",
        ConstructionMode.Delete => "Click what you want to remove",
        _ => ""
    };
}
