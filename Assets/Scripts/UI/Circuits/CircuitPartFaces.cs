using UnityEngine;

// What the parts that show something or are worked by hand look like in the editor, on a board and on a control panel.
public static class CircuitPartFaces
{
    public delegate void TextDrawer(string text, Rect place, float size, Color32 color, int side);

    private static readonly Color32 Red = new(255, 70, 50, 255), DarkRed = new(150, 32, 26, 255),
        Paper = new(200, 235, 200, 255), Green = new(150, 235, 60, 255), Grey = new(120, 130, 132, 255), Metal = new(196, 202, 204, 255),
        Black = new(20, 22, 24, 255), White = new(244, 246, 246, 255), Yellow = new(247, 198, 0, 255), Slot = new(44, 48, 52, 255), Glass = new(180, 214, 226, 70);

    public static void Draw(Gate gate, Rect box, float scale, CircuitMesh mesh, TextDrawer drawText)
    {
        Vector2 middle = box.center;
        float size = Mathf.Min(box.width, box.height);
        float place = gate.Memory.Length > 0 ? gate.Memory[0] : 0f;
        switch (gate.Type.Key)
        {
            // On a circuit board
            case "Lamp":
                mesh.AddCircle(middle, size * 0.36f, GateFaces.GetLamp(gate));
                break;
            case "ColorLamp":
                mesh.AddCircle(middle, size * 0.36f, GateFaces.GetColor(gate));
                break;
            case "Button":
                mesh.AddCircle(middle, size * 0.36f, Metal);
                mesh.AddCircle(middle, size * (gate.IsHeld ? 0.22f : 0.29f), gate.IsHeld || gate.Out[0] > 0.5f ? Red : DarkRed);
                break;
            case "Switch" or "PanelToggle":
                mesh.AddBox(middle.x - size * 0.16f, middle.y - size * 0.34f, middle.x + size * 0.16f, middle.y + size * 0.34f, place > 0.5f ? Green : Grey);
                float knob = middle.y + (place > 0.5f ? -0.16f : 0.16f) * size;
                mesh.AddBox(middle.x - size * 0.22f, knob - size * 0.13f, middle.x + size * 0.22f, knob + size * 0.13f, Metal);
                break;
            case "Display" or "PanelDigits":
                Fill(Black);
                drawText(GateFaces.GetNumber(gate), Shrink(box, 0.25f * scale), box.height * 0.75f, Red, 1);
                break;
            case "TextDisplay" or "PanelText":
                Fill(Black);
                drawText(GateFaces.GetText(gate), Shrink(box, 0.3f * scale), Mathf.Min(box.height * 0.5f, Mathf.Max(2.2f * scale, box.height * 0.3f)), Paper, 0);
                break;

            // Only on a control panel
            case "PanelButton":
                Fill(Black);
                Color32 cap = GetColor(PanelTypes.GetColor(gate));
                if (gate.Out[0] < 0.5f && !gate.IsInOn(0)) cap = Color32.Lerp(cap, Black, 0.4f);
                mesh.AddBox(box.x + size * 0.14f, box.y + size * 0.14f, box.xMax - size * 0.14f, box.yMax - size * 0.14f, cap);
                break;
            case "PanelEmergency":
                Fill(Yellow);
                mesh.AddCircle(middle, size * 0.38f, DarkRed);
                mesh.AddCircle(middle, size * (place > 0.5f ? 0.26f : 0.32f), Red);
                break;
            case "PanelKey":
                mesh.AddCircle(middle, size * 0.42f, Metal);
                if (place > 0.5f) mesh.AddBox(middle.x - size * 0.26f, middle.y - size * 0.07f, middle.x + size * 0.26f, middle.y + size * 0.07f, Black);
                else mesh.AddBox(middle.x - size * 0.07f, middle.y - size * 0.26f, middle.x + size * 0.07f, middle.y + size * 0.26f, Black);
                break;
            case PanelTypes.Selector or PanelTypes.Knob:
                Fill(Black);
                PanelScaleFaces.DrawAround(gate, box, mesh, drawText);
                mesh.AddCircle(middle, size * 0.31f, Grey);
                mesh.AddCircle(middle, size * 0.26f, Black);
                AddNeedle(place, size * 0.27f, White);
                break;
            case PanelTypes.Number:
                PanelScaleFaces.DrawKeypad(gate, box, mesh, drawText);
                break;
            case "PanelLever" or "PanelSlider":
                Fill(Metal);
                PanelScaleFaces.DrawEnds(gate, box, mesh, drawText);
                mesh.AddBox(middle.x - box.width * 0.12f, box.y + box.height * 0.13f, middle.x + box.width * 0.12f, box.yMax - box.height * 0.13f, Slot);
                float handle = Mathf.Lerp(box.yMax - box.height * 0.2f, box.y + box.height * 0.2f, place);
                mesh.AddBox(middle.x - box.width * 0.36f, handle - box.height * 0.07f, middle.x + box.width * 0.36f, handle + box.height * 0.07f, gate.Type.Key == "PanelLever" ? Red : Black);
                break;
            case PanelTypes.Cover:
                Fill(Glass);
                mesh.AddFrame(box, Mathf.Max(1f, size * 0.05f), Red);
                break;
            case "PanelLamp":
                mesh.AddCircle(middle, size * 0.44f, Black);
                mesh.AddCircle(middle, size * 0.34f, gate.IsInOn(0) ? GetColor(PanelTypes.GetColor(gate)) : Color32.Lerp(GetColor(PanelTypes.GetColor(gate)), Black, 0.65f));
                break;
            case "PanelGauge":
                mesh.AddCircle(middle, size * 0.48f, Black);
                mesh.AddCircle(middle, size * 0.42f, White);
                PanelScaleFaces.DrawDial(gate, box, mesh, drawText);
                AddNeedle(PanelTypes.GetPart(gate), size * 0.36f, Red);
                break;
            case "PanelBar":
                Fill(Black);
                Rect bar = Shrink(box, size * 0.2f);
                mesh.AddBox(bar.x, Mathf.Lerp(bar.yMax, bar.yMin, PanelTypes.GetPart(gate)), bar.xMax, bar.yMax, Green);
                break;
            case PanelTypes.Graph:
                Fill(Black);
                PanelScaleFaces.DrawGraph(gate, box, scale, mesh, drawText);
                break;
            case PanelTypes.Label:
                Fill(Black);
                drawText(gate.Text, Shrink(box, 0.12f * scale), box.height * 0.7f, White, 0);
                break;
        }

        void Fill(Color32 color) => mesh.AddBox(box.x, box.y, box.xMax, box.yMax, color);

        // From the bottom left over the top to the bottom right
        void AddNeedle(float part, float length, Color32 color)
        {
            float angle = PanelTypes.GetAngle(gate, part) * Mathf.Deg2Rad;
            Vector2 way = new(Mathf.Sin(angle), -Mathf.Cos(angle));
            for (int i = 0; i <= 12; i++) mesh.AddCircle(middle + way * (length * i / 12f), Mathf.Max(1f, size * 0.022f), color);
        }
    }

    private static Color32 GetColor(LampColor color) => color switch
    {
        LampColor.Red => new Color32(240, 60, 44, 255),
        LampColor.Green => new Color32(60, 210, 80, 255),
        LampColor.Amber => new Color32(255, 170, 40, 255),
        LampColor.Blue => new Color32(60, 140, 250, 255),
        _ => White
    };

    private static Rect Shrink(Rect box, float by) => new(box.x + by, box.y + by, box.width - 2f * by, box.height - 2f * by);
}
