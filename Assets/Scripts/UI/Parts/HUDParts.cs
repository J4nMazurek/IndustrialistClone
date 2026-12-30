using System;
using UnityEngine;
using UnityEngine.UIElements;

// Makes the small elements that the signs and panels are built from. How they look is in GameHUD.uss:
// "style" is the name of a class in there, or several with spaces between them.
public static class HUDParts
{
    // Unity needs a moment to show the first look, or there is nothing to move from
    private const long PlayDelay = 20;   // milliseconds

    public static VisualElement CreateBox(string style, params VisualElement[] children)
    {
        VisualElement box = new() { pickingMode = PickingMode.Ignore };
        return Fill(box, style, children);
    }

    public static Button CreateButton(string style, Action clicked, params VisualElement[] children)
    {
        Button button = new(clicked) { focusable = false };   // focus stays in the search field
        return Fill(button, style, children);
    }

    public static Label Text(string text, string style = null)
    {
        Label label = new(text) { pickingMode = PickingMode.Ignore };
        return Fill(label, style);
    }

    // For a name that may take more than one line
    public static Label Name(string name, string style) => Text(Tighten(name), style);

    // The font's own line spacing is too wide for texts of more than one line
    public static string Tighten(string text) => "<line-height=1em>" + text;

    public static Image Picture(Sprite sprite, string style)
    {
        Image image = new() { sprite = sprite, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        return Fill(image, style);
    }

    private static T Fill<T>(T element, string style, params VisualElement[] children) where T : VisualElement
    {
        if (style != null)
            foreach (string name in style.Split(' ')) element.AddToClassList(name);
        foreach (VisualElement child in children) element.Add(child);
        return element;
    }

    // Starts an element in the look of a style and lets it move back to its normal one
    public static void PlayFrom(VisualElement element, string style)
    {
        element.AddToClassList(style);
        element.schedule.Execute(() => element.RemoveFromClassList(style)).StartingIn(PlayDelay);
    }

    // Not Pick(): that also finds the cards of the closed build menu
    public static bool IsOverChild(VisualElement parent, Vector2 position)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            VisualElement child = parent[i];
            if (child.resolvedStyle.visibility == Visibility.Visible && child.worldBound.Contains(position)) return true;
        }
        return false;
    }
}
