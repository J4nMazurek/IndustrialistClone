using System;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The open list of a DropDown. It lies over the whole screen, so a click anywhere else closes it and does nothing more.
// It goes below its button, or above it when there is more room, and scrolls when it is too long for that.
public class DropDownList : VisualElement
{
    private const float Gap = 4f, Edge = 12f, LeastWidth = 290f;   // pixels of the panel

    private readonly VisualElement button, box;
    private readonly ScrollView scroll = new(ScrollViewMode.Vertical) { focusable = false, horizontalScrollerVisibility = ScrollerVisibility.Hidden, mouseWheelScrollSize = 45f };
    private readonly Action<int> picked;
    private VisualElement chosen;
    private bool hasPlaced;

    public DropDownList(VisualElement button, Action<int> picked)
    {
        this.button = button;
        this.picked = picked;
        AddToClassList("drop-down-layer");
        Add(box = CreateBox("drop-down-list", scroll));
        RegisterCallback<PointerDownEvent>(press =>
        {
            if (press.target != this) return;
            Close();
            press.StopPropagation();
        });
        RegisterCallback<WheelEvent>(wheel => wheel.StopPropagation());
        RegisterCallback<GeometryChangedEvent>(_ => Place());
        scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => Place());
        button.panel.visualTree.Q("hud").Add(this);
    }

    // For escape. False = there is none.
    public static bool TryClose(VisualElement hud)
    {
        if (hud.Q<DropDownList>() is not { } list) return false;
        list.Close();
        return true;
    }

    public void Close() => RemoveFromHierarchy();

    public void AddHeading(string title) => scroll.Add(Text(title, "drop-down-heading"));

    public void AddOption(int index, string name, bool isChosen)
    {
        Button option = CreateButton("drop-down-option", () =>
        {
            Close();
            picked(index);
        }, Name(name, null));
        option.EnableInClassList("chosen", isChosen);
        if (isChosen) chosen = option;
        scroll.Add(option);
    }

    private void Place()
    {
        if (scroll.childCount == 0 || float.IsNaN(layout.height)) return;
        Rect from = this.WorldToLocal(button.worldBound);
        // Not the height of the container, because that gives in while there is no room yet
        float wanted = scroll[scroll.childCount - 1].layout.yMax + box.resolvedStyle.borderTopWidth + box.resolvedStyle.borderBottomWidth;
        float below = layout.height - from.yMax - Gap - Edge, above = from.yMin - Gap - Edge;
        bool isAbove = wanted > below && above > below;
        float height = Mathf.Min(wanted, isAbove ? above : below), width = Mathf.Max(from.width, LeastWidth);
        box.style.height = height;
        box.style.width = width;
        box.style.top = isAbove ? from.yMin - Gap - height : from.yMax + Gap;
        box.style.left = Mathf.Clamp(from.x, Edge, Mathf.Max(Edge, layout.width - width - Edge));
        if (chosen != null && !hasPlaced) schedule.Execute(() => scroll.ScrollTo(chosen));
        hasPlaced = true;
    }
}
