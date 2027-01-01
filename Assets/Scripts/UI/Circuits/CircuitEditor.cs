using System;
using System.Collections.Generic;
using UnityEngine;

// Drawing on a circuit board: what is selected, what is in hand and what a click does. It knows nothing of pixels or
// keys, CircuitEditorView does that. All places are in units of the board.
// The board in the factory gets every change at once and keeps running, so the player sees what it does.
public partial class CircuitEditor
{
    private const int ChipSize = 32;            // cells to work in inside a chip
    private const float PinReach = 0.95f, WireReach = 0.6f, DragDistance = 0.6f;
    private const float PressedDragDistance = 1.4f;   // more for a button, or a shaky press would move it

    public enum Drag { None, Move, Box, Wire, Resize }

    public event Action<CircuitDesign> Changed;      // the whole board, for the building
    public event Action<string> Refused;
    public event Action SelectionChanged;
    public event Action Flushing;                    // the fields beside the board hand over what was typed

    public Func<CircuitDesign, bool> CanPay { get; set; } = _ => true;   // for the whole board, as it would become

    public DesignTask Task { get; private set; }
    public CircuitDesign Design => levels[^1];       // of the chip that is open, or the board itself
    public IReadOnlyList<int> Path => path;          // the parts that were opened to get here
    public int Version { get; private set; }         // goes up when something has to be drawn again

    public HashSet<int> Selection { get; } = new();
    public CircuitWire SelectedWire { get; private set; }

    public CircuitDesign Held { get; private set; }            // what is about to be put down, or null
    public Vector2Int HeldOffset { get; private set; }
    public bool HeldFits { get; private set; }

    public (int part, string pin, bool isInput)? WireStart { get; private set; }
    public List<Vector2Int> WireCorners { get; } = new();      // from its start
    public Vector2 Pointer { get; private set; }
    public (int part, string pin, bool isInput)? PointedPin { get; private set; }
    public int PointedPart { get; private set; }               // 0 = none
    public Drag Dragging { get; private set; }
    public Vector2 DragStart { get; private set; }
    public bool MoveFits { get; private set; }

    private readonly List<CircuitDesign> levels = new();       // copies to work in: the board, and the chips that are open
    private readonly List<int> path = new();
    private readonly List<Vector2Int> points = new();
    private readonly Dictionary<int, Vector2Int> before = new();     // places of what is moved
    private readonly Dictionary<CircuitWire, List<Vector2Int>> cornersBefore = new();
    private Vector2Int moved;
    private bool isPressed;
    private int pressedPart;        // it is the only one selected when the button comes up without a drag
    private int heldPart;           // the button or switch the mouse is pressing, 0 = none
    private bool isTouched;         // a setting changed that the board doesn't know yet

    public void Open(DesignTask task)
    {
        Task = task;
        path.Clear();
        Reload();
    }

    // After an undo, or when it opens
    public void Reload()
    {
        List<int> wanted = new(path);
        levels.Clear();
        path.Clear();
        levels.Add(Task.Design.Clone());
        foreach (int part in wanted)
            if (!TryEnter(part)) break;
        isTouched = false;
        DropAll();
        Select(null);
    }

    // ---- Chips in chips ----

    public string GetTitle(int level) => level == 0 ? null : levels[level - 1].Find(path[level - 1])?.Chip;

    public void EnterChip(int part)
    {
        Flush();
        if (!TryEnter(part)) return;
        DropAll();
        Select(null);
    }

    private bool TryEnter(int part)
    {
        if (Design.Find(part) is not { IsChip: true } chip || !Design.Chips.TryGetValue(chip.Chip, out CircuitDesign inside)) return false;
        CircuitDesign copy = inside.Clone();
        copy.Size = Mathf.Max(copy.Size, ChipSize);
        levels.Add(copy);
        path.Add(part);
        return true;
    }

    public void GoTo(int level)
    {
        if (level >= path.Count) return;
        Flush();
        levels.RemoveRange(level + 1, levels.Count - level - 1);
        path.RemoveRange(level, path.Count - level);
        DropAll();
        Select(null);
    }

    // The gate that runs for a part that is on screen, or null
    public Gate FindGate(int part) => Task.FindGate(path, part);

    public float GetValue(int part, string pin) => Task.GetValue(path, part, pin);

    // ---- The mouse ----

    public void PointAt(Vector2 place)
    {
        Pointer = place;
        PointedPin = FindPin(place);
        PointedPart = PointedPin?.part ?? FindPart(place);
        PointedHandle = Dragging == Drag.Resize ? grabbed : PointedPin == null ? FindHandle(place) : Vector2Int.zero;
        if (Held != null) MoveHeld();
        else if (isPressed && Dragging == Drag.None && Vector2.Distance(place, DragStart) > (heldPart != 0 ? PressedDragDistance : DragDistance)) StartDrag();
        if (Dragging == Drag.Move) MoveSelection();
        else if (Dragging == Drag.Resize) ResizePart();
        Version++;
    }

    public void Press(Vector2 place, bool adds)
    {
        Flush();
        PointAt(place);
        if (Held != null) PutDown();
        else if (WireStart != null) ContinueWire();
        else
        {
            isPressed = true;
            DragStart = place;
            pressedPart = 0;
            grabbed = PointedHandle;
            if (PointedPin is var pin && pin != null) StartWire(pin.Value);
            else if (grabbed != Vector2Int.zero) pressedPart = Resizable.Id;
            else if (PointedPart != 0)
            {
                pressedPart = PointedPart;
                if (adds && Selection.Contains(PointedPart)) Selection.Remove(PointedPart);
                else if (!Selection.Contains(PointedPart))
                {
                    if (!adds) Selection.Clear();
                    Selection.Add(PointedPart);
                }
                SelectedWire = null;
                Tell();
                if (!adds && Selection.Count == 1) PressPart(PointedPart);
            }
            else if (FindWire(place) is CircuitWire wire)
            {
                Select(null);
                SelectedWire = wire;
                Tell();
            }
            else if (!adds) Select(null);
        }
        Version++;
    }

    public void Release(Vector2 place, bool adds)
    {
        if (!isPressed) return;
        PointAt(place);
        isPressed = false;
        LetPartGo();
        switch (Dragging)
        {
            case Drag.Wire:   // dragged from pin to pin; let go anywhere else it stays in hand
                if (PointedPin is var pin && pin != null && pin.Value.isInput != WireStart?.isInput) ContinueWire();
                break;
            case Drag.Move: EndMove(); break;
            case Drag.Resize: EndResize(); break;
            case Drag.Box: SelectBox(adds); break;
            case Drag.None when pressedPart != 0 && !adds && Selection.Count > 1: Select(new[] { pressedPart }); break;
        }
        Dragging = Drag.None;
        Version++;
    }

    // Puts away what is in hand, or takes one corner back. False = there was nothing.
    public bool Cancel()
    {
        Version++;
        if (Held != null) Held = null;
        else if (WireCorners.Count > 0) WireCorners.RemoveAt(WireCorners.Count - 1);
        else if (WireStart != null) WireStart = null;
        else if (Dragging == Drag.Move)
        {
            PutBack();
            Dragging = Drag.None;
            isPressed = false;
        }
        else if (Dragging == Drag.Resize)
        {
            PutSizeBack();
            Dragging = Drag.None;
            isPressed = false;
        }
        else return false;
        return true;
    }

    private void DropAll()
    {
        LetPartGo();
        Held = null;
        WireStart = null;
        WireCorners.Clear();
        Dragging = Drag.None;
        isPressed = false;
        Version++;
    }

    private void StartDrag()
    {
        // It is moved and not pressed after all, so a switch goes back
        if (FindPressable(heldPart) is Gate held && GateTypes.IsSwitch(held.Type)) Task.Press(path, heldPart);
        LetPartGo();
        if (WireStart != null) Dragging = Drag.Wire;
        else if (grabbed != Vector2Int.zero) StartResize();
        else if (pressedPart != 0 && Selection.Contains(pressedPart)) StartMove();
        else if (SelectedWire == null) Dragging = Drag.Box;
    }

    // ---- Buttons and switches on the board ----

    // Null = it is something else
    public Gate FindPressable(int part) => part != 0 && FindGate(part) is Gate gate && GateTypes.IsPressable(gate.Type) ? gate : null;

    // The mouse is on one, and pressing it would work
    public bool CanPressPointed => Held == null && WireStart == null && PointedPin == null && Dragging == Drag.None && FindPressable(PointedPart) != null;

    // A button stays in until LetPartGo
    public void PressPart(int part)
    {
        if (FindPressable(part) == null) return;
        Task.Press(path, part);
        heldPart = part;
        Version++;
    }

    public void LetPartGo()
    {
        if (heldPart != 0) Task.LetGo(path, heldPart);
        heldPart = 0;
        Version++;
    }

    // ---- Finding ----

    private (int, string, bool)? FindPin(Vector2 place)
    {
        float closest = PinReach;
        (int, string, bool)? found = null;
        foreach (CircuitPart part in Design.Parts)
        {
            PartShape shape = PartShape.Of(part, Design);
            if (!new Rect(part.Position - Vector2.one, shape.Size + 2 * Vector2.one).Contains(place)) continue;
            Look(shape.Inputs, true);
            Look(shape.Outputs, false);

            void Look(CircuitPin[] pins, bool isInput)
            {
                foreach (CircuitPin pin in pins)
                {
                    float distance = Vector2.Distance(part.Position + pin.Offset, place);
                    if (distance >= closest) continue;
                    closest = distance;
                    found = (part.Id, pin.Key, isInput);
                }
            }
        }
        return found;
    }

    private int FindPart(Vector2 place)
    {
        int found = 0;
        foreach (CircuitPart part in Design.Parts)
        {
            if (!new Rect(part.Position, PartShape.Of(part, Design).Size).Contains(place)) continue;
            if (part.Type != PanelTypes.Cover) return part.Id;
            found = part.Id;   // what is under it goes first, and beside that it is the cover
        }
        return found;
    }

    private CircuitWire FindWire(Vector2 place)
    {
        CircuitWire found = null;
        float closest = WireReach;
        foreach (CircuitWire wire in Design.Wires)
        {
            if (!CircuitRoute.TryFill(Design, wire, points)) continue;
            float distance = CircuitRoute.GetDistance(points, place);
            if (distance >= closest) continue;
            closest = distance;
            found = wire;
        }
        return found;
    }

    // ---- Selecting ----

    public void Select(IEnumerable<int> parts)
    {
        Selection.Clear();
        SelectedWire = null;
        if (parts != null) Selection.UnionWith(parts);
        Tell();
    }

    public void SelectAll()
    {
        Flush();
        Select(Design.Parts.ConvertAll(part => part.Id));
    }

    private void SelectBox(bool adds)
    {
        Rect box = Rect.MinMaxRect(Mathf.Min(DragStart.x, Pointer.x), Mathf.Min(DragStart.y, Pointer.y), Mathf.Max(DragStart.x, Pointer.x), Mathf.Max(DragStart.y, Pointer.y));
        HashSet<int> found = adds ? new(Selection) : new();
        foreach (CircuitPart part in Design.Parts)
            if (box.Overlaps(new Rect(part.Position, PartShape.Of(part, Design).Size))) found.Add(part.Id);
        Select(found);
    }

    private void Tell()
    {
        Version++;
        SelectionChanged?.Invoke();
    }

    // ---- Moving ----

    private void StartMove()
    {
        Dragging = Drag.Move;
        moved = Vector2Int.zero;
        MoveFits = true;
        before.Clear();
        cornersBefore.Clear();
        foreach (CircuitPart part in Design.Parts)
            if (Selection.Contains(part.Id)) before.Add(part.Id, part.Position);
        foreach (CircuitWire wire in Design.Wires)
            if (Selection.Contains(wire.From) && Selection.Contains(wire.To)) cornersBefore.Add(wire, new List<Vector2Int>(wire.Corners));
    }

    private void MoveSelection()
    {
        moved = Vector2Int.RoundToInt(Pointer - DragStart);
        MoveFits = true;
        foreach (CircuitPart part in Design.Parts)
            if (before.TryGetValue(part.Id, out Vector2Int place)) part.Position = place + moved;
        foreach ((CircuitWire wire, List<Vector2Int> corners) in cornersBefore)
            for (int i = 0; i < corners.Count; i++) wire.Corners[i] = corners[i] + moved;
        foreach (CircuitPart part in Design.Parts)
            if (before.ContainsKey(part.Id) && !Design.IsFree(PartShape.Of(part, Design).GetArea(part.Position), part.Type == PanelTypes.Cover, other => before.ContainsKey(other.Id))) MoveFits = false;
    }

    private void PutBack()
    {
        foreach (CircuitPart part in Design.Parts)
            if (before.TryGetValue(part.Id, out Vector2Int place)) part.Position = place;
        foreach ((CircuitWire wire, List<Vector2Int> corners) in cornersBefore)
            for (int i = 0; i < corners.Count; i++) wire.Corners[i] = corners[i];
    }

    private void EndMove()
    {
        if (moved == Vector2Int.zero) return;
        if (MoveFits) Commit();
        else
        {
            PutBack();
            Refused?.Invoke("There is no room there");
        }
    }

    // ---- Putting parts down ----

    public void Hold(GateType type) => Hold(new CircuitDesign { Plates = Design.Plates, Parts = { new CircuitPart { Id = 1, Type = type.Key, Settings = type.GetUsualSettings() } } });

    public void HoldChip(CircuitDesign chip)
    {
        CircuitDesign holder = new();
        holder.Parts.Add(new CircuitPart { Id = 1, Chip = holder.AddChip(chip) });
        Hold(holder);
    }

    public void Hold(CircuitDesign parts)
    {
        if (parts.Parts.Count == 0) return;
        Flush();
        DropAll();
        Select(null);
        Held = parts;
        MoveHeld();
    }

    private void MoveHeld()
    {
        RectInt box = CircuitEdit.GetBox(Held);
        HeldOffset = Vector2Int.RoundToInt(Pointer - (Vector2)box.size / 2f) - box.min;
        HeldFits = CircuitEdit.Fits(Design, Held, HeldOffset);
    }

    private void PutDown()
    {
        if (!HeldFits)
        {
            Refused?.Invoke("There is no room there");
            return;
        }
        if (!HasGatesFor(Held)) return;
        CircuitDesign old = Design.Clone();
        List<int> placed = CircuitEdit.Put(Design, Held, HeldOffset);
        if (!TryCommit(old)) return;
        if (Held.Parts.Count > 1)
        {
            Held = null;
            Select(placed);
        }
        else MoveHeld();   // one part stays in hand, for the next
    }

    private bool HasGatesFor(CircuitDesign added)
    {
        int most = Task.MostGates;
        if (levels[0].CountGates(most) + added.CountGates(most) <= most) return true;
        Refused?.Invoke($"This board has room for {most} gates");
        return false;
    }

    // ---- Wires ----

    private void StartWire((int part, string pin, bool isInput) pin)
    {
        Select(null);
        WireStart = pin;
        WireCorners.Clear();
    }

    private void ContinueWire()
    {
        (int part, string pin, bool isInput) = WireStart.Value;
        if (PointedPin is var other && other != null)
        {
            if (other.Value.isInput == isInput)
            {
                if (other.Value != WireStart.Value) Refused?.Invoke(isInput ? "That is an input too, a wire goes to an output" : "That is an output too, a wire goes to an input");
                return;
            }
            Connect(other.Value.part, other.Value.pin);
        }
        else if (isInput && FindWire(Pointer) is CircuitWire wire) Connect(wire.From, wire.FromPin);   // a branch of it
        else if (PointedPart == 0) WireCorners.Add(ClampToBoard(Vector2Int.RoundToInt(Pointer)));

        void Connect(int otherPart, string otherPin)
        {
            List<Vector2Int> corners = new(WireCorners);
            if (isInput) corners.Reverse();
            CircuitWire made = isInput ? new() { From = otherPart, FromPin = otherPin, To = part, ToPin = pin, Corners = corners }
                : new() { From = part, FromPin = pin, To = otherPart, ToPin = otherPin, Corners = corners };
            WireStart = null;
            WireCorners.Clear();
            Design.Wires.RemoveAll(made.IsSameAs);
            Design.Wires.Add(made);
            Commit();
        }
    }

    private Vector2Int ClampToBoard(Vector2Int place) => Vector2Int.Max(Vector2Int.zero, Vector2Int.Min(place, Design.Area));

    // ---- Everything else that changes the design ----

    public void Delete()
    {
        Flush();
        if (SelectedWire != null) Design.Wires.Remove(SelectedWire);
        else if (Selection.Count > 0) CircuitEdit.Remove(Design, Selection);
        else return;
        Select(null);
        Commit();
    }

    // As text, so it can go to another board, another factory or another player. Null = nothing is selected.
    public string Copy()
    {
        Flush();
        return Selection.Count > 0 ? CircuitText.Write(CircuitEdit.Take(Design, Selection)) : null;
    }

    public void Paste(string text)
    {
        if (!CircuitText.TryRead(text, out CircuitDesign design, out string problem)) Refused?.Invoke(problem);
        else if (design.IsPanel != Design.IsPanel) Refused?.Invoke(design.IsPanel ? "This is a control panel, it doesn't go on a circuit board" : "This is a circuit, it doesn't go on a control panel");
        else Hold(design);
    }

    public void MakeChip(string name)
    {
        Flush();
        CircuitDesign old = Design.Clone();
        if (!CircuitEdit.TryMakeChip(Design, Selection, name, out int chip, out string problem)) Refused?.Invoke(problem);
        else if (TryCommit(old)) Select(new[] { chip });
    }

    // While the player types it isn't on the board yet, because every change there is a step to undo
    // False = it doesn't fit, and everything stays as it was.
    public bool ChangeSettings(int part, Gate gate)
    {
        CircuitPart changed = Design.Find(part);
        if (changed == null) return true;
        (float[] settings, string text) = (changed.Settings, changed.Text);
        changed.Settings = (float[])gate.Settings.Clone();
        changed.Text = gate.Text;
        bool fits = Design.IsFree(PartShape.Of(changed, Design).GetArea(changed.Position), changed.Type == PanelTypes.Cover, other => other == changed);
        if (fits) isTouched = true;
        else
        {
            (changed.Settings, changed.Text) = (settings, text);
            Refused?.Invoke("There is no room for more inputs");
        }
        Version++;
        return fits;
    }

    // Before anything else happens: what was typed counts
    public void Flush()
    {
        Flushing?.Invoke();
        if (!isTouched) return;
        isTouched = false;
        CircuitEdit.RemoveLooseWires(Design);
        Commit();
    }

    // Undoes it again when it became too big
    private bool TryCommit(CircuitDesign old)
    {
        bool isTooBig = !Design.IsPanel && new CircuitRunner(Join()).IsTooBig;
        if (!isTooBig && CanPay(Join()))
        {
            Commit();
            return true;
        }
        levels[^1] = old;
        Refused?.Invoke(isTooBig ? "That is too much for one board" : "You don't have enough money for that");
        return false;
    }

    private void Commit()
    {
        isTouched = false;
        Version++;
        Changed?.Invoke(Join());
    }

    // Puts the open chip back in the one around it, and so on up to the board. The levels around it lose the wires to
    // connections that are gone.
    private CircuitDesign Join()
    {
        for (int i = levels.Count - 1; i > 0; i--)
        {
            CircuitDesign around = levels[i - 1];
            around.Chips[around.Find(path[i - 1]).Chip] = levels[i].Clone();
            CircuitEdit.RemoveLooseWires(around);
        }
        return levels[0].Clone();
    }
}
