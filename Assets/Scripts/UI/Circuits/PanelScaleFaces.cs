using UnityEngine;

// The marks and numbers on the parts of a control panel in the editor. The screens on the real panel have the same ones, see
// PanelScalePage and PanelDialPage, and both get their angles from PanelTypes.
public static class PanelScaleFaces
{
    private const int KnobMarks = 9, DialParts = 5;
    private const float LeastForNumbers = 60f;   // pixels of a dial

    private static readonly Color32 White = new(244, 246, 246, 255), Yellow = new(247, 198, 0, 255), Black = new(20, 22, 24, 255), Grey = new(120, 130, 132, 255),
        Green = new(150, 235, 60, 255), DarkGreen = new(40, 110, 60, 255), Orange = new(255, 150, 30, 255), Red = new(170, 40, 32, 255), Line = new(96, 58, 20, 255);

    // Around a selector its places, and around a knob its two ends
    public static void DrawAround(Gate gate, Rect box, CircuitMesh mesh, CircuitPartFaces.TextDrawer drawText)
    {
        float size = Mathf.Min(box.width, box.height);
        bool isSelector = gate.Type.Key == PanelTypes.Selector;
        int count = isSelector ? (int)gate.Settings[0] : KnobMarks;
        for (int i = 0; i < count; i++)
        {
            Vector2 way = GetWay(gate, i / (count - 1f));
            Color32 color = isSelector && i == Mathf.RoundToInt(gate.Out[0]) ? Yellow : White;
            AddMark(mesh, box.center + way * size * 0.335f, box.center + way * size * 0.375f, size * 0.014f, color);
            if (isSelector) drawText(i.ToString(), Around(box.center + way * size * 0.435f, size * 0.2f), size * 0.13f, color, 0);
        }
        if (isSelector) return;
        Rect ends = new(box.x + size * 0.03f, box.yMax - size * 0.13f, size * 0.44f, size * 0.12f);
        drawText(PanelTypes.WriteShort(gate.Settings[0]), ends, size * 0.11f, White, 0);
        ends.x = box.xMax - size * 0.47f;
        drawText(PanelTypes.WriteShort(gate.Settings[1]), ends, size * 0.11f, White, 0);
    }

    public static void DrawDial(Gate gate, Rect box, CircuitMesh mesh, CircuitPartFaces.TextDrawer drawText)
    {
        float size = Mathf.Min(box.width, box.height);
        for (int i = 0; i <= DialParts; i++)
        {
            Vector2 way = GetWay(gate, i / (float)DialParts);
            AddMark(mesh, box.center + way * size * 0.35f, box.center + way * size * 0.4f, size * 0.01f, Black);
            if (size < LeastForNumbers) continue;
            float value = Mathf.Lerp(gate.Settings[0], gate.Settings[1], i / (float)DialParts);
            drawText(PanelTypes.WriteShort(value), Around(box.center + way * size * 0.255f, size * 0.17f), size * 0.085f, Black, 0);
        }
    }

    // Above and below a lever or slider
    public static void DrawEnds(Gate gate, Rect box, CircuitMesh mesh, CircuitPartFaces.TextDrawer drawText)
    {
        Rect end = new(box.x + box.width * 0.05f, box.y + box.height * 0.015f, box.width * 0.9f, box.height * 0.1f);
        drawText(PanelTypes.WriteShort(gate.Settings[1]), end, end.height, Black, 0);
        end.y = box.yMax - box.height * 0.115f;
        drawText(PanelTypes.WriteShort(gate.Settings[0]), end, end.height, Black, 0);
    }

    public static void DrawKeypad(Gate gate, Rect box, CircuitMesh mesh, CircuitPartFaces.TextDrawer drawText)
    {
        mesh.AddBox(box.x, box.y, box.xMax, box.yMax, Grey);
        Rect screen = new(box.x + box.width * 0.07f, box.y + box.height * 0.06f, box.width * 0.86f, box.height * 0.26f);
        mesh.AddBox(screen.x, screen.y, screen.xMax, screen.yMax, Black);
        for (int row = 0; row < 4; row++)
            for (int column = 0; column < 4; column++)
            {
                if (row == 3 && column == 3) continue;
                bool isEnter = row == 3 && column == 2;
                float x = box.x + box.width * (0.07f + column * 0.22f), y = box.y + box.height * (0.38f + row * 0.145f);
                mesh.AddBox(x, y, x + box.width * (isEnter ? 0.42f : 0.2f), y + box.height * 0.12f, isEnter ? DarkGreen : column == 3 && row < 2 ? Red : White);
            }
        Rect number = new(screen.x + screen.width * 0.04f, screen.y, screen.width * 0.92f, screen.height);
        drawText(gate.Out[0].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), number, screen.height * 0.8f, Green, 1);
    }

    // Only a hint of a line, the real one is on the screen in the world. A bigger one shows more of it, and its numbers.
    public static void DrawGraph(Gate gate, Rect box, float scale, CircuitMesh mesh, CircuitPartFaces.TextDrawer drawText)
    {
        const float step = 0.45f, text = 0.8f;   // units
        float side = box.width > 5f * scale ? 2.2f * scale : 0.3f * scale, below = box.height > 3f * scale ? text * 1.2f * scale : 0.3f * scale;
        Rect inside = Rect.MinMaxRect(box.x + side, box.y + 0.4f * scale, box.xMax - 0.3f * scale, box.yMax - below);
        int rows = PanelGraphPage.Split(inside.height, 1.6f * scale);
        for (int i = 0; i <= rows; i++)
        {
            float y = Mathf.Lerp(inside.yMax, inside.yMin, i / (float)rows);
            mesh.AddBox(inside.x, y - 0.5f, inside.xMax, y + 0.5f, Line);
            if (side < scale) continue;
            string number = PanelTypes.WriteShort(Mathf.Lerp(gate.Settings[0], gate.Settings[1], i / (float)rows));
            drawText(number, new Rect(box.x + 0.1f * scale, y - text * scale / 2f, side - 0.3f * scale, text * scale), text * scale, Orange, 1);
        }
        if (below > 0.5f * scale)
        {
            Rect time = new(inside.x, inside.yMax + 0.1f * scale, inside.width, text * scale);
            drawText($"-{gate.Settings[2].ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} min", time, text * scale, Orange, -1);
            if (inside.width > 4.2f * scale) drawText("now", time, text * scale, Orange, 1);
        }
        int count = Mathf.FloorToInt(inside.width / (step * scale));
        Vector2[] line = new Vector2[count + 1];
        for (int i = 0; i <= count; i++) line[i] = new Vector2(inside.x + i * step * scale, inside.center.y + inside.height * 0.32f * Mathf.Sin(i * 0.45f));
        mesh.AddCurve(line, Mathf.Max(1.5f, 0.14f * scale), Green);
    }

    private static Vector2 GetWay(Gate gate, float place)
    {
        float angle = PanelTypes.GetAngle(gate, place) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
    }

    private static void AddMark(CircuitMesh mesh, Vector2 from, Vector2 to, float radius, Color32 color)
    {
        for (int i = 0; i <= 3; i++) mesh.AddCircle(Vector2.Lerp(from, to, i / 3f), Mathf.Max(0.8f, radius), color);
    }

    private static Rect Around(Vector2 middle, float size) => new(middle.x - size / 2f, middle.y - size / 2f, size, size);
}
