using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

// Writes texts in a drawing in the UI, in the font of the element it belongs to.
public class CircuitTextDrawer
{
    private const float LeastSize = 7f;      // pixels, smaller can't be read
    private const float MeasureSize = 100f;

    private readonly VisualElement owner;
    private readonly Label measure = new();
    private readonly Dictionary<string, float> widths = new();   // for a letter of one pixel high
    private FontAsset font;

    public CircuitTextDrawer(VisualElement owner)
    {
        this.owner = owner;
        measure.pickingMode = PickingMode.Ignore;
        measure.style.visibility = Visibility.Hidden;
        measure.style.position = Position.Absolute;
        measure.style.fontSize = MeasureSize;
        measure.style.whiteSpace = WhiteSpace.Pre;
        owner.Add(measure);
    }

    // side is -1 for the left, 0 for the middle and 1 for the right. Too long becomes smaller.
    public void Draw(MeshGenerationContext context, string text, Rect place, float size, Color32 color, int side = 0)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (!widths.TryGetValue(text, out float width))
        {
            width = measure.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x / MeasureSize;
            widths.Add(text, width);
        }
        size = Mathf.Min(size, place.width / Mathf.Max(width, 0.01f));
        if (size < LeastSize) return;
        if (font == null) font = FontAsset.CreateFontAsset(owner.resolvedStyle.unityFontDefinition.font);
        float left = side < 0 ? place.x : side > 0 ? place.xMax - width * size : place.center.x - width * size / 2f;
        context.DrawText(text, new Vector2(left, place.center.y - size * 0.55f), size, color, font);
    }
}
