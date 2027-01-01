using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Draws the board of a CircuitEditor, and passes the mouse on to it. The wheel zooms, and the middle or right button moves
// the view. The parts are only drawn again after a change, the wires and lamps when a value changed.
public class CircuitCanvas : VisualElement
{
    private const float LeastScale = 1.5f, MostScale = 40f, ZoomStep = 1.15f, FitMargin = 24f;   // pixels per unit
    private const float LeastGrid = 9f;            // pixels per unit from which the fine grid shows
    private const float ClickDistance = 6f;        // pixels a right click can move
    private const long RefreshTime = 50;           // milliseconds
    private const float HandlePixels = 9f;         // beside the edge of a part where its handles can be grabbed

    private static readonly Color32 Around = new(17, 24, 28, 255), Board = new(12, 48, 52, 255), Grid = new(24, 66, 70, 255),
        CellLine = new(40, 92, 96, 255), Border = new(8, 14, 16, 255), Selected = new(247, 198, 0, 255), Wrong = new(226, 60, 50, 255),
        PinColor = new(214, 222, 222, 255), White = new(255, 255, 255, 255), Off = new(104, 134, 138, 255), On = new(150, 235, 60, 255),
        Number = new(255, 168, 44, 255), PinText = new(190, 214, 214, 255);

    private const int PanelCell = 4;   // units between the thick lines on a panel

    private static readonly Color32 Steel = new(148, 154, 158, 255), SteelLine = new(140, 146, 150, 255), SteelCell = new(128, 134, 138, 255);

    private readonly CircuitEditor editor;
    private readonly Layer wires, parts, values, marks;
    private readonly CircuitTextDrawer texts;
    private readonly List<float> shownValues = new(), newValues = new();
    private readonly List<Vector2Int> route = new();
    private readonly List<Vector2> line = new();

    private float scale = 10f;
    private Vector2 origin;           // the unit in the bottom-left corner
    private Vector2 dragFrom;
    private float draggedPixels;
    private int dragButton = -1;
    private int shownVersion = -1;
    private bool fitsWhenReady;

    // One drawing of its own, so the others can stay as they are
    private class Layer : VisualElement
    {
        private readonly CircuitMesh mesh = new();

        public Layer(Action<CircuitMesh, MeshGenerationContext> draw)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("circuit-layer");
            generateVisualContent += context =>
            {
                mesh.Begin(context);
                draw(mesh, context);
                mesh.Flush();
            };
        }
    }

    public CircuitCanvas(CircuitEditor editor)
    {
        this.editor = editor;
        name = "circuit-canvas";
        focusable = true;
        Add(new Layer(DrawBoard) { name = "circuit-ground" });
        Add(wires = new Layer(DrawWires));
        Add(parts = new Layer(DrawParts));
        Add(values = new Layer(DrawValues));
        Add(marks = new Layer(DrawMarks));
        texts = new CircuitTextDrawer(this);

        RegisterCallback<PointerDownEvent>(PressDown);
        RegisterCallback<PointerMoveEvent>(Move);
        RegisterCallback<PointerUpEvent>(LetGo);
        RegisterCallback<WheelEvent>(Zoom);
        RegisterCallback<GeometryChangedEvent>(_ =>
        {
            if (fitsWhenReady) Fit();
        });
        schedule.Execute(Refresh).Every(RefreshTime);
    }

    // ---- The view ----

    public void Fit()
    {
        fitsWhenReady = float.IsNaN(contentRect.width) || contentRect.width < 10f;
        if (fitsWhenReady) return;
        // In a chip the work space is far bigger than what is in it
        RectInt box = editor.Path.Count > 0 && editor.Design.Parts.Count > 0 ? CircuitEdit.GetBox(editor.Design) : new RectInt(Vector2Int.zero, editor.Design.Area);
        scale = Mathf.Clamp(Mathf.Min((contentRect.width - 2f * FitMargin) / box.width, (contentRect.height - 2f * FitMargin) / box.height), LeastScale, MostScale * 0.6f);
        origin = box.center - contentRect.size / (2f * scale);
        RefreshAll();
    }

    public Vector2 ToUnits(Vector2 pixels) => new(origin.x + pixels.x / scale, origin.y + (contentRect.height - pixels.y) / scale);
    public Vector2 ToPixels(Vector2 units) => new((units.x - origin.x) * scale, contentRect.height - (units.y - origin.y) * scale);

    private Rect ToPixels(Vector2 position, Vector2 size)
    {
        Vector2 corner = ToPixels(new Vector2(position.x, position.y + size.y));
        return new Rect(corner, size * scale);
    }

    private bool IsInView(Rect pixels) => pixels.xMax > 0f && pixels.yMax > 0f && pixels.xMin < contentRect.width && pixels.yMin < contentRect.height;

    private void Zoom(WheelEvent wheel)
    {
        Vector2 place = ToUnits(wheel.localMousePosition);
        scale = Mathf.Clamp(scale * Mathf.Pow(ZoomStep, -Mathf.Sign(wheel.delta.y)), LeastScale, MostScale);
        origin = place - new Vector2(wheel.localMousePosition.x, contentRect.height - wheel.localMousePosition.y) / scale;
        RefreshAll();
        wheel.StopPropagation();
    }

    // ---- The mouse ----

    private void PressDown(PointerDownEvent press)
    {
        editor.Flush();   // before the field loses the focus, and maybe its place on the screen
        Focus();
        editor.HandleReach = HandlePixels / scale;
        if (press.button == 0) editor.Press(ToUnits(press.localPosition), press.shiftKey);
        else if (dragButton < 0)
        {
            dragButton = press.button;
            dragFrom = press.localPosition;
            draggedPixels = 0f;
        }
        this.CapturePointer(press.pointerId);
        Refresh();
        press.StopPropagation();
    }

    private void Move(PointerMoveEvent move)
    {
        if (dragButton >= 0)
        {
            Vector2 step = (Vector2)move.localPosition - dragFrom;
            dragFrom = move.localPosition;
            draggedPixels += step.magnitude;
            origin -= new Vector2(step.x, -step.y) / scale;
            RefreshAll();
        }
        editor.HandleReach = HandlePixels / scale;
        editor.PointAt(ToUnits(move.localPosition));
        Refresh();
    }

    private void LetGo(PointerUpEvent release)
    {
        if (release.button == 0) editor.Release(ToUnits(release.localPosition), release.shiftKey);
        else if (release.button == dragButton)
        {
            if (dragButton == 1 && draggedPixels < ClickDistance && !editor.Cancel()) editor.Select(null);
            dragButton = -1;
        }
        if (release.pressedButtons == 0) this.ReleasePointer(release.pointerId);
        Refresh();
    }

    // ---- Drawing ----

    private void RefreshAll()
    {
        shownVersion = -1;
        foreach (VisualElement child in Children()) child.MarkDirtyRepaint();
        Refresh();
    }

    public void Refresh()
    {
        if (editor.Task == null || resolvedStyle.visibility != Visibility.Visible) return;
        bool isChanged = shownVersion != editor.Version;
        shownVersion = editor.Version;
        if (isChanged)
        {
            parts.MarkDirtyRepaint();
            marks.MarkDirtyRepaint();
        }

        newValues.Clear();
        foreach (CircuitWire wire in editor.Design.Wires) newValues.Add(editor.GetValue(wire.From, wire.FromPin));
        foreach (CircuitPart part in editor.Design.Parts)
            if (IsLive(part) && editor.FindGate(part.Id) is Gate gate)
            {
                newValues.AddRange(gate.In);
                newValues.AddRange(gate.Memory);
                newValues.AddRange(gate.Out);   // a button that is let go
            }
        bool hasNewValues = newValues.Count != shownValues.Count;
        for (int i = 0; !hasNewValues && i < newValues.Count; i++) hasNewValues = newValues[i] != shownValues[i];
        if (!isChanged && !hasNewValues) return;
        shownValues.Clear();
        shownValues.AddRange(newValues);
        wires.MarkDirtyRepaint();
        values.MarkDirtyRepaint();
    }

    private static bool IsLive(CircuitPart part) =>
        !part.IsChip && (part.IsInput || part.IsOutput || GateTypes.TryFind(part.Type, out GateType type) && type.Group is GateGroup.Panel or GateGroup.Control or GateGroup.Meter);

    private void DrawBoard(CircuitMesh mesh, MeshGenerationContext context)
    {
        if (editor.Task == null) return;
        mesh.AddBox(0f, 0f, contentRect.width, contentRect.height, Around);
        CircuitDesign design = editor.Design;
        Color32 thin = design.IsPanel ? SteelLine : Grid, thick = design.IsPanel ? SteelCell : CellLine;
        Rect board = ToPixels(Vector2.zero, design.Area);
        mesh.AddBox(board.xMin, board.yMin, board.xMax, board.yMax, design.IsPanel ? Steel : Board);
        int cell = design.IsPanel ? PanelCell : CircuitDesign.UnitsPerCell, step = scale >= LeastGrid ? 1 : cell;
        for (int i = 0; i <= design.Area.x; i += step)
        {
            float x = ToPixels(new Vector2(i, 0f)).x;
            if (x >= 0f && x <= contentRect.width) mesh.AddBox(x - 0.5f, Mathf.Max(0f, board.yMin), x + 0.5f, Mathf.Min(contentRect.height, board.yMax), i % cell == 0 ? thick : thin);
        }
        for (int i = 0; i <= design.Area.y; i += step)
        {
            float y = ToPixels(new Vector2(0f, i)).y;
            if (y >= 0f && y <= contentRect.height) mesh.AddBox(Mathf.Max(0f, board.xMin), y - 0.5f, Mathf.Min(contentRect.width, board.xMax), y + 0.5f, i % cell == 0 ? thick : thin);
        }
        mesh.AddFrame(new Rect(board.x - 3f, board.y - 3f, board.width + 6f, board.height + 6f), 3f, thick);
        // Between two plates
        for (int i = 0, seam = 0; design.IsPanel && i < design.Plates.Length - 1; i++)
        {
            float y = ToPixels(new Vector2(0f, seam += design.Plates[i].y)).y;
            mesh.AddBox(board.xMin, y - 2.5f, board.xMax, y + 2.5f, Around);
        }
    }

    private void DrawWires(CircuitMesh mesh, MeshGenerationContext context)
    {
        if (editor.Task == null) return;
        foreach (CircuitWire wire in editor.Design.Wires)
        {
            if (!CircuitRoute.TryFill(editor.Design, wire, route)) continue;
            float value = editor.GetValue(wire.From, wire.FromPin);
            if (wire == editor.SelectedWire) AddRoute(mesh, 0.75f, Selected);
            AddRoute(mesh, IsNumber(value) ? 0.45f : 0.3f, GetColor(value));
        }
    }

    private void AddRoute(CircuitMesh mesh, float width, Color32 color)
    {
        line.Clear();
        foreach (Vector2Int point in route) line.Add(ToPixels(point));
        mesh.AddLine(line, Mathf.Max(1.5f, width * scale), color);
    }

    private static bool IsNumber(float value) => value != 0f && value != 1f;
    private static Color32 GetColor(float value) => IsNumber(value) ? Number : value == 0f ? Off : On;

    private void DrawParts(CircuitMesh mesh, MeshGenerationContext context)
    {
        if (editor.Task == null) return;
        foreach (CircuitPart part in editor.Design.Parts)
        {
            bool isMoving = editor.Dragging is CircuitEditor.Drag.Move or CircuitEditor.Drag.Resize && editor.Selection.Contains(part.Id);
            Color32 frame = isMoving && !editor.MoveFits ? Wrong : editor.Selection.Contains(part.Id) ? Selected : Border;
            DrawPart(mesh, part, part.Position, editor.Design, frame, 255);
        }
        mesh.Flush();
        foreach (CircuitPart part in editor.Design.Parts) DrawTexts(context, part, part.Position, editor.Design);
    }

    private void DrawPart(CircuitMesh mesh, CircuitPart part, Vector2 position, CircuitDesign design, Color32 frame, byte alpha)
    {
        PartShape shape = PartShape.Of(part, design);
        Rect box = ToPixels(position, shape.Size);
        if (!IsInView(box)) return;
        Color32 fill = CircuitLook.GetColor(part);
        if (part.Type == PanelTypes.Cover) return;   // or what is under it would be gone
        fill.a = alpha;
        mesh.AddBox(box.xMin, box.yMin, box.xMax, box.yMax, fill);
        mesh.AddFrame(box, Mathf.Max(1f, (frame.Equals(Border) ? 0.2f : 0.35f) * scale), frame);
        if (scale < 3f) return;
        foreach (CircuitPin pin in shape.Inputs) mesh.AddCircle(ToPixels(position + pin.Offset), 0.42f * scale, PinColor);
        foreach (CircuitPin pin in shape.Outputs) mesh.AddCircle(ToPixels(position + pin.Offset), 0.42f * scale, PinColor);
    }

    // What is on a part that isn't live: its name, and those of its pins when there is something to tell
    private void DrawTexts(MeshGenerationContext context, CircuitPart part, Vector2 position, CircuitDesign design)
    {
        PartShape shape = PartShape.Of(part, design);
        Rect box = ToPixels(position, shape.Size);
        if (!IsInView(box)) return;
        string title = CircuitLook.GetName(part);
        if (title.Length == 0) return;
        if (!shape.HasHeader)
        {
            texts.Draw(context, title, new Rect(box.x + scale, box.y, box.width - 2f * scale, box.height), 1.7f * scale, White);
            return;
        }
        const float sides = 0.5f;   // the part of the width for the names of the pins
        texts.Draw(context, title, new Rect(box.x + 0.6f * scale, box.y + 0.4f * scale, box.width - 1.2f * scale, PartShape.HeaderHeight * scale), 1.6f * scale, White);
        foreach (CircuitPin pin in shape.Inputs)
            texts.Draw(context, pin.Name, new Rect(box.x + 0.7f * scale, ToPixels(position + pin.Offset).y - scale, box.width * sides - 0.8f * scale, 2f * scale), 1.1f * scale, PinText, -1);
        foreach (CircuitPin pin in shape.Outputs)
            texts.Draw(context, pin.Name, new Rect(box.xMax - box.width * sides + 0.1f * scale, ToPixels(position + pin.Offset).y - scale, box.width * sides - 0.8f * scale, 2f * scale), 1.1f * scale, PinText, 1);
    }

    // Lamps, displays, buttons, and what is on the connections of the board
    private void DrawValues(CircuitMesh mesh, MeshGenerationContext context)
    {
        if (editor.Task == null) return;
        foreach (CircuitPart part in editor.Design.Parts)
        {
            if (!IsLive(part) || editor.FindGate(part.Id) is not Gate gate) continue;
            Rect box = ToPixels(part.Position, PartShape.Of(part, editor.Design).Size);
            if (!IsInView(box)) continue;
            if (part.IsInput || part.IsOutput)
            {
                float side = part.IsInput ? box.xMin : box.xMax - 0.9f * scale;
                mesh.AddBox(side, box.yMin, side + 0.9f * scale, box.yMax, GetColor(gate.Out[0]));
                continue;
            }
            DrawFace(mesh, context, gate, box);
            if (editor.Design.IsPanel && editor.Selection.Contains(part.Id)) mesh.AddFrame(box, Mathf.Max(2f, 0.12f * scale),
                editor.Dragging is CircuitEditor.Drag.Move or CircuitEditor.Drag.Resize && !editor.MoveFits ? Wrong : Selected);
        }
    }

    private void DrawFace(CircuitMesh mesh, MeshGenerationContext context, Gate gate, Rect box)
    {
        mesh.Flush();
        CircuitPartFaces.Draw(gate, box, scale, mesh, (text, place, size, color, side) =>
        {
            mesh.Flush();
            texts.Draw(context, text, place, size, color, side);
        });
        mesh.Flush();
    }

    private static Rect Shrink(Rect box, float by) => new(box.x + by, box.y + by, box.width - 2f * by, box.height - 2f * by);

    // What the mouse is busy with: the wire or parts in hand, and the box
    private void DrawMarks(CircuitMesh mesh, MeshGenerationContext context)
    {
        if (editor.Task == null) return;
        if (editor.Held != null)
        {
            foreach (CircuitWire wire in editor.Held.Wires)
            {
                if (!CircuitRoute.TryFill(editor.Held, wire, route)) continue;
                for (int i = 0; i < route.Count; i++) route[i] += editor.HeldOffset;
                AddRoute(mesh, 0.3f, Off);
            }
            foreach (CircuitPart part in editor.Held.Parts)
                DrawPart(mesh, part, part.Position + editor.HeldOffset, editor.Held, editor.HeldFits ? Selected : Wrong, 190);
            mesh.Flush();
            foreach (CircuitPart part in editor.Held.Parts)
            {
                if (editor.Held.IsPanel && GateTypes.TryFind(part.Type, out GateType panelType))
                {
                    DrawFace(mesh, context, new Gate(panelType, part.Settings) { Text = part.Text }, Shrink(ToPixels(part.Position + editor.HeldOffset, PartShape.Of(part, editor.Held).Size), 0.35f * scale));
                    continue;
                }
                DrawTexts(context, part, part.Position + editor.HeldOffset, editor.Held);
                if (GateTypes.TryFind(part.Type, out GateType type) && type.Group is GateGroup.Panel)
                    texts.Draw(context, type.Name, ToPixels(part.Position + editor.HeldOffset, PartShape.Of(part, editor.Held).Size), 1.3f * scale, White);
            }
        }
        if (editor.WireStart is var start && start != null) DrawNewWire(mesh, start.Value);
        if (editor.PointedPin is var pin && pin != null && CircuitRoute.TryGetPin(editor.Design, pin.Value.part, pin.Value.pin, pin.Value.isInput, out Vector2Int place, out _))
            mesh.AddCircle(ToPixels(place), 0.7f * scale, Selected);
        if (editor.CanPressPointed)
        {
            Rect button = ToPixels(editor.Design.Find(editor.PointedPart).Position, PartShape.Of(editor.Design.Find(editor.PointedPart), editor.Design).Size);
            mesh.AddFrame(Shrink(button, -0.25f * scale), Mathf.Max(2f, 0.25f * scale), White);
        }
        if (editor.Resizable is { } resizable) CircuitHandles.Draw(mesh, context, texts, editor, resizable, ToPixels(resizable.Position, PartShape.Of(resizable, editor.Design).Size), scale);
        if (editor.Dragging != CircuitEditor.Drag.Box) return;
        Vector2 from = ToPixels(editor.DragStart), to = ToPixels(editor.Pointer);
        Rect box = Rect.MinMaxRect(Mathf.Min(from.x, to.x), Mathf.Min(from.y, to.y), Mathf.Max(from.x, to.x), Mathf.Max(from.y, to.y));
        mesh.AddBox(box.xMin, box.yMin, box.xMax, box.yMax, new Color32(247, 198, 0, 40));
        mesh.AddFrame(box, 2f, Selected);
    }

    private void DrawNewWire(CircuitMesh mesh, (int part, string pin, bool isInput) start)
    {
        if (!CircuitRoute.TryGetPin(editor.Design, start.part, start.pin, start.isInput, out Vector2Int from, out int lane)) return;
        Vector2Int to = Vector2Int.RoundToInt(editor.Pointer);
        if (editor.PointedPin is var pin && pin != null && pin.Value.isInput != start.isInput)
            CircuitRoute.TryGetPin(editor.Design, pin.Value.part, pin.Value.pin, pin.Value.isInput, out to, out lane);
        List<Vector2Int> corners = new(editor.WireCorners);
        if (start.isInput)
        {
            corners.Reverse();
            CircuitRoute.Fill(to, from, corners, lane, route);
        }
        else CircuitRoute.Fill(from, to, corners, lane, route);
        AddRoute(mesh, 0.35f, Selected);
    }
}
