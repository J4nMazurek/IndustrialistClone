using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// On the right of the editor: how big the selected part is, and how to change that
public class PartSizeView : VisualElement
{
    private const int Centimetres = 5;   // of one unit on a panel

    public PartSizeView(CircuitEditor editor, CircuitPart part)
    {
        AddToClassList("gate-settings");
        Add(CreateBox("gate-setting", Text("Size", "gate-setting-name"), Text(Describe(PartShape.Of(part, editor.Design).Size, editor.Design.IsPanel))));
        Add(Name("Drag its corners or sides to change it", "gate-about"));
        if (part.Size != Vector2Int.zero) Add(CreateButton("circuit-action", editor.UseUsualSize, Text("Usual size")));
    }

    public static string Describe(Vector2Int size, bool isPanel) => isPanel ? $"{size.x * Centimetres} × {size.y * Centimetres} cm" : $"{size.x} × {size.y}";
}
