using UnityEngine;
using UnityEngine.UIElements;

// The squares on the corners and sides of a part that can be made bigger or smaller, and its size while the player drags one
public static class CircuitHandles
{
    private const float Size = 9f, LeastSide = 44f;   // pixels, and from how long a side has one in its middle
    private const float PinRoom = 1.2f;               // units to a pin that is in the same place

    private static readonly Color32 Fill = new(255, 255, 255, 255), Edge = new(17, 17, 17, 255), Pointed = new(247, 198, 0, 255), Wrong = new(226, 60, 50, 255);

    public static void Draw(CircuitMesh mesh, MeshGenerationContext context, CircuitTextDrawer texts, CircuitEditor editor, CircuitPart part, Rect box, float scale)
    {
        if (editor.Dragging == CircuitEditor.Drag.Move) return;
        PartShape shape = PartShape.Of(part, editor.Design);
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0 || x == 0 && box.width < LeastSide || y == 0 && (box.height < LeastSide || HasPin(x < 0 ? shape.Inputs : shape.Outputs, shape.Size.y / 2f))) continue;
                Vector2 middle = box.center + new Vector2(x * box.width, -y * box.height) / 2f;
                bool isPointed = editor.PointedHandle == new Vector2Int(x, y);
                float half = isPointed ? Size * 0.75f : Size * 0.5f;
                mesh.AddBox(middle.x - half - 1.5f, middle.y - half - 1.5f, middle.x + half + 1.5f, middle.y + half + 1.5f, Edge);
                mesh.AddBox(middle.x - half, middle.y - half, middle.x + half, middle.y + half, isPointed ? Pointed : Fill);
            }
        if (editor.Dragging != CircuitEditor.Drag.Resize) return;

        string size = PartSizeView.Describe(shape.Size, editor.Design.IsPanel);
        Rect sign = new(box.center.x - 70f, box.yMax + 14f, 140f, 26f);
        mesh.AddBox(sign.xMin, sign.yMin, sign.xMax, sign.yMax, editor.MoveFits ? Edge : Wrong);
        mesh.Flush();
        texts.Draw(context, size, sign, 15f, Fill);
    }

    private static bool HasPin(CircuitPin[] pins, float y)
    {
        foreach (CircuitPin pin in pins)
            if (Mathf.Abs(pin.Offset.y - y) < PinRoom) return true;
        return false;
    }
}
