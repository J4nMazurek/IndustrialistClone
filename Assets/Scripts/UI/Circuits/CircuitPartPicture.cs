using UnityEngine;
using UnityEngine.UIElements;

// A small picture of a part for a control panel, for the list of parts: the same drawing as on the panel itself.
public class CircuitPartPicture : VisualElement
{
    private const float MostScale = 15f;   // pixels per unit, so a small lamp doesn't look as big as a graph

    private readonly CircuitMesh mesh = new();
    private readonly CircuitTextDrawer texts;
    private readonly Gate gate;

    public CircuitPartPicture(GateType type)
    {
        pickingMode = PickingMode.Ignore;
        AddToClassList("circuit-icon");
        texts = new CircuitTextDrawer(this);
        gate = new Gate(type) { Text = type.Key == PanelTypes.Label ? "Label" : type.HasLines ? "Text" : "" };
        for (int i = 0; i < gate.In.Length && !type.HasLines; i++) gate.In[i] = type.Settings.Length > 1 && type.Settings[1].Usual > 1f ? 65f : 1f;
        if (gate.Memory.Length > 0) gate.Memory[0] = 0.6f;
        generateVisualContent += Draw;
    }

    private void Draw(MeshGenerationContext context)
    {
        mesh.Begin(context);
        Vector2 size = PanelTypes.GetSize(gate.Type, gate.Settings);
        float scale = Mathf.Min(MostScale, contentRect.width / size.x, contentRect.height / size.y);
        Rect box = new(contentRect.center - size * scale / 2f, size * scale);
        CircuitPartFaces.Draw(gate, box, scale, mesh, (text, place, height, color, side) =>
        {
            mesh.Flush();
            texts.Draw(context, text, place, height, color, side);
        });
        mesh.Flush();
    }
}
