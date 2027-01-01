using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The screen to draw on a circuit board: the parts on the left, the board in the middle and what is selected on the right.
// Its elements are in GameHUD.uxml under "circuit-panel". CircuitEditor has everything that happens on the board.
public class CircuitEditorView
{
    private const long RefreshTime = 100, HintTime = 2500;   // milliseconds
    private const int LongestName = 40;
    private const string UsualHint = "Click a pin to start a wire. Drag to select or move. The wheel zooms, the right button moves the view";

    private const string PanelHint = "Drag a part to move it, or its edges to resize it. The wheel zooms, the right button moves the view";

    private static readonly (GateGroup group, string title)[] PanelGroups = { (GateGroup.Control, "To work with"), (GateGroup.Meter, "To look at") };
    private static readonly (GateGroup group, string title)[] Groups =
    {
        (GateGroup.Board, "In and out"), (GateGroup.Logic, "Gates"), (GateGroup.Memory, "Memory"), (GateGroup.Time, "Time"),
        (GateGroup.Numbers, "Numbers"), (GateGroup.Bus, "Bus of 8 bits"), (GateGroup.Panel, "Buttons and displays")
    };

    public event Action CloseWanted, UndoWanted, RedoWanted;
    public event Action<Build, CircuitDesign> DesignChanged;
    public event Action<Build> UpgradeWanted;

    private readonly VisualElement root, crumbs, side, palette, saved;
    private readonly Label count, hint;
    private readonly TextField nameField;
    private readonly Button partsTab, savedTab, upgradeButton;
    private readonly ScrollView partsScroll, savedScroll;
    private readonly CircuitCanvas canvas;
    private readonly Dictionary<string, Sprite> icons = new();   // by the key of the gate
    private readonly CircuitEditor editor = new();

    private string Noun => editor.Design.IsPanel ? "panel" : "board";

    private readonly BlueprintFiles files;
    private readonly Wallet wallet;
    private Build build;
    private GateSettingsView settings;      // of the part that is selected, or null
    private Label pressText;                // on the button that presses it, or null
    private bool isOpen;
    private string askedToDelete;
    private float hintUntil;
    private int undoSteps, redoSteps;       // only what was done since it opened, the rest belongs to the factory
    private int lastStepFrame = -1;

    public CircuitEditorView(VisualElement root, IReadOnlyList<BuildDefinition> definitions, SaveGames saves, Wallet wallet)
    {
        this.root = root;
        files = saves.Blueprints;
        crumbs = root.Q("circuit-crumbs");
        side = root.Q("circuit-side");
        palette = root.Q("circuit-parts");
        saved = root.Q("circuit-saved");
        partsScroll = palette.GetFirstAncestorOfType<ScrollView>();
        savedScroll = saved.GetFirstAncestorOfType<ScrollView>();
        count = root.Q<Label>("circuit-count");
        hint = root.Q<Label>("circuit-hint");
        nameField = root.Q<TextField>("circuit-name");
        nameField.maxLength = LongestName;
        partsTab = root.Q<Button>("circuit-parts-tab");
        savedTab = root.Q<Button>("circuit-saved-tab");
        upgradeButton = root.Q<Button>("circuit-upgrade");
        this.wallet = wallet;
        editor.CanPay = design => wallet.CanPay(Costs.OfChange(editor.Task.Design, design));
        canvas = new CircuitCanvas(editor);
        root.Q("circuit-middle").Insert(0, canvas);

        partsTab.clicked += () => ShowTab(false);
        savedTab.clicked += () => ShowTab(true);
        Bind("circuit-close", () => CloseWanted?.Invoke());
        Bind("circuit-undo", Undo);
        Bind("circuit-redo", Redo);
        Bind("circuit-fit", canvas.Fit);
        Bind("circuit-copy", CopyAll);
        Bind("circuit-paste", Paste);
        Bind("circuit-save", Save);
        Bind("circuit-upgrade", () =>
        {
            editor.Flush();
            UpgradeWanted?.Invoke(build);
        });

        editor.Changed += design =>
        {
            if (Time.frameCount != lastStepFrame) undoSteps++;   // one frame is one step
            lastStepFrame = Time.frameCount;
            redoSteps = 0;
            DesignChanged?.Invoke(build, design);
            RefreshCount();
        };
        editor.Refused += text => ShowHint(text, true);
        editor.SelectionChanged += FillSide;
        editor.Flushing += () => settings?.Take();
        // Without a field to type in, the keys are for the board
        root.RegisterCallback<FocusOutEvent>(change =>
        {
            if (change.relatedTarget == null) canvas.schedule.Execute(FocusBoard);
        });
        canvas.RegisterCallback<KeyDownEvent>(UseKey);
        root.schedule.Execute(RefreshHint).Every(RefreshTime);

        foreach (BuildDefinition definition in definitions)
            if (definition != null && definition.Task is GateTaskDefinition gate) icons[gate.Type.Key] = definition.Icon;

        void Bind(string name, Action clicked) => root.Q<Button>(name).clicked += clicked;
    }

    public void Open(Build build)
    {
        this.build = build;
        undoSteps = redoSteps = 0;
        hintUntil = 0f;
        editor.Open((DesignTask)build.Task);
        FillPalette();
        nameField.SetValueWithoutNotify(editor.Design.Name);
        BuildDefinition bigger = (build.Task as BoardTask)?.Definition.Bigger;
        upgradeButton.style.display = bigger != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (bigger != null) upgradeButton.text = wallet.IsFree ? "Bigger board" : $"Bigger board: {HUDTexts.ShortMoney(bigger.Price - build.Definition.Price)}";
        ShowTab(false);
        RefreshAll();
        canvas.Fit();
        isOpen = true;
        canvas.schedule.Execute(() => canvas.Focus());
    }

    private void FocusBoard()
    {
        if (isOpen && root.focusController is { focusedElement: null }) canvas.Focus();
    }

    public void Close()
    {
        isOpen = false;
        editor.Flush();
        editor.LetPartGo();
        nameField.Blur();
        canvas.Blur();
    }

    // Escape: what is in hand first, then out of the open chip. False = nothing left, so it closes.
    public bool TryGoBack()
    {
        if (editor.Cancel()) return true;
        if (editor.Path.Count == 0) return false;
        GoTo(editor.Path.Count - 1);
        return true;
    }

    private void GoTo(int level)
    {
        editor.GoTo(level);
        RefreshAll();
        canvas.Fit();
    }

    private void RefreshAll()
    {
        FillCrumbs();
        FillSide();
        RefreshCount();
        canvas.Refresh();
    }

    // ---- Keys and buttons ----

    // Only while the board has the focus, so typing a name can't delete a gate
    private void UseKey(KeyDownEvent press)
    {
        bool hasCtrl = press.ctrlKey || press.commandKey;
        switch (press.keyCode)
        {
            case KeyCode.Delete or KeyCode.Backspace: editor.Delete(); break;
            case KeyCode.C when hasCtrl: Copy(); break;
            case KeyCode.X when hasCtrl:
                if (Copy()) editor.Delete();
                break;
            case KeyCode.V when hasCtrl: Paste(); break;
            case KeyCode.A when hasCtrl: editor.SelectAll(); break;
            case KeyCode.D when hasCtrl:
                if (Copy()) Paste();
                break;
            case KeyCode.Z when hasCtrl && !press.shiftKey: Undo(); break;
            case KeyCode.Y or KeyCode.Z when hasCtrl: Redo(); break;
            case KeyCode.F when !hasCtrl: canvas.Fit(); break;
            default: return;
        }
        press.StopPropagation();
        canvas.Refresh();
    }

    private void Undo()
    {
        editor.Flush();
        if (undoSteps == 0)
        {
            ShowHint("There is nothing to undo here", true);
            return;
        }
        undoSteps--;
        redoSteps++;
        UndoWanted?.Invoke();
        AfterUndo();
    }

    private void Redo()
    {
        editor.Flush();
        if (redoSteps == 0)
        {
            ShowHint("There is nothing to redo", true);
            return;
        }
        redoSteps--;
        undoSteps++;
        RedoWanted?.Invoke();
        AfterUndo();
    }

    private void AfterUndo()
    {
        int level = editor.Path.Count;
        editor.Reload();
        RefreshAll();
        if (editor.Path.Count != level) canvas.Fit();
    }

    private bool Copy()
    {
        string text = editor.Copy();
        if (text == null) return false;
        GUIUtility.systemCopyBuffer = text;
        ShowHint($"Copied. Paste it on any {Noun}, or send the text to somebody");
        return true;
    }

    private void CopyAll()
    {
        if (editor.Design.Parts.Count == 0) return;
        GUIUtility.systemCopyBuffer = CircuitText.Write(GetNamedDesign());
        ShowHint($"The whole {Noun} is copied as text. Paste it on any other, or send it to somebody");
    }

    private void Paste()
    {
        editor.Paste(GUIUtility.systemCopyBuffer);
        canvas.Focus();
    }

    // ---- Texts ----

    public void ShowHint(string text, bool isProblem = false)
    {
        hint.text = text;
        hint.EnableInClassList("problem", isProblem);
        hintUntil = Time.unscaledTime + HintTime / 1000f;
    }

    private void RefreshHint()
    {
        if (editor.Task == null) return;
        if (pressText != null && editor.FindPressable(GetOnlySelected()) is Gate pressed) pressText.text = DescribePress(pressed);
        if (Time.unscaledTime < hintUntil) return;
        string text = GetHint();
        hint.RemoveFromClassList("problem");
        if (hint.text != text) hint.text = text;
    }

    private string GetHint()
    {
        if (editor.Held != null)
        {
            long price = wallet.IsFree ? 0 : editor.Held.GetPrice();
            return price > 0 ? $"Click to put it down for {HUDTexts.Money(price)}. Right click to stop" : "Click to put it down. Right click to stop";
        }
        if (editor.PointedPin is var pin && pin != null) return DescribePin(pin.Value.part, pin.Value.pin, pin.Value.isInput);
        if (editor.PointedHandle != Vector2Int.zero) return "Drag to make it bigger or smaller";
        if (editor.WireStart != null) return "Click a pin to connect it, or the board for a corner. Right click takes one back";
        if (editor.CanPressPointed) return $"Click to {DescribePress(editor.FindPressable(editor.PointedPart)).ToLowerInvariant()}, drag to move it";
        if (!editor.Design.IsPanel) return UsualHint;
        return editor.Design.Find(editor.PointedPart) is { Text: { Length: > 0 } text } ? text.Split('\n')[0] : PanelHint;
    }

    private static string DescribePress(Gate gate) => GateTypes.IsButton(gate.Type) ? "Press it" : Gate.IsOn(gate.Memory[0]) ? "Turn it off" : "Turn it on";

    private string DescribePin(int part, string key, bool isInput)
    {
        CircuitPart found = editor.Design.Find(part);
        if (found == null || !PartShape.Of(found, editor.Design).TryFindPin(key, isInput, out CircuitPin pin)) return "";
        float value = 0f;
        if (!isInput) value = editor.GetValue(part, key);
        else
            foreach (CircuitWire wire in editor.Design.Wires)
                if (wire.To == part && wire.ToPin == key) value = Mathf.Max(value, editor.GetValue(wire.From, wire.FromPin));
        return $"{(isInput ? "Input" : "Output")} {pin.Name}: {HUDTexts.Number(value)}";
    }

    private void RefreshCount()
    {
        if (editor.Task == null) return;
        int most = editor.Task.MostGates;
        string price = wallet.IsFree ? "" : $", {HUDTexts.ShortMoney(editor.Task.Design.GetPrice())}";
        count.text = (editor.Design.IsPanel ? $"{editor.Design.Parts.Count} parts" : $"{editor.Task.Design.CountGates(most)} of {most} gates") + price;
    }

    private void FillCrumbs()
    {
        crumbs.Clear();
        for (int i = 0; i <= editor.Path.Count; i++)
        {
            int level = i;
            if (i > 0) crumbs.Add(Text("›", "circuit-arrow"));
            Button crumb = CreateButton("circuit-crumb", () => GoTo(level), Text(i == 0 ? build.Definition.Title : editor.GetTitle(i)));
            crumb.EnableInClassList("last", i == editor.Path.Count);
            crumbs.Add(crumb);
        }
    }

    // ---- On the left ----

    private void ShowTab(bool isSaved)
    {
        askedToDelete = null;
        partsTab.EnableInClassList("open", !isSaved);
        savedTab.EnableInClassList("open", isSaved);
        partsScroll.style.display = isSaved ? DisplayStyle.None : DisplayStyle.Flex;
        savedScroll.style.display = isSaved ? DisplayStyle.Flex : DisplayStyle.None;
        if (isSaved) FillSaved();
    }

    private void FillPalette()
    {
        palette.Clear();
        foreach ((GateGroup group, string title) in editor.Design.IsPanel ? PanelGroups : Groups)
        {
            palette.Add(Text(title, "circuit-group"));
            VisualElement tiles = CreateBox("circuit-tiles");
            palette.Add(tiles);
            foreach (GateType type in editor.Design.IsPanel ? PanelTypes.All : GateTypes.All)
            {
                if (type.Group != group) continue;
                Button tile = CreateButton("circuit-tile", () => Hold(type));
                if (editor.Design.IsPanel) tile.Add(new CircuitPartPicture(type));
                else if (icons.TryGetValue(type.Key, out Sprite icon)) tile.Add(Picture(icon, "circuit-icon"));
                else tile.AddToClassList(type.Key == GateTypes.BoardInput ? "circuit-in" : "circuit-out");
                tile.Add(Name(type.Name.Replace(" Gate", ""), "circuit-tile-name"));
                int price = PartPrices.GetPrice(type.Key), room = PartPrices.GetRoom(type.Key);
                if (price > 0 && !wallet.IsFree)
                {
                    tile.AddToClassList("priced");
                    tile.Add(Text(HUDTexts.ShortMoney(price), "circuit-tile-price"));
                }
                string needs = room > 1 ? $". Takes the room of {room} gates" : "";
                tile.RegisterCallback<PointerEnterEvent>(_ => ShowHint($"{type.Name}: {type.Description}{needs}"));
                tile.RegisterCallback<PointerLeaveEvent>(_ => hintUntil = 0f);
                tiles.Add(tile);
            }
        }
    }

    private void Hold(GateType type)
    {
        editor.Hold(type);
        canvas.Focus();
        canvas.Refresh();
    }

    // The player's own boards, and below them the examples that came with the game: one click gives it as a chip, or as
    // loose parts to change
    private void FillSaved()
    {
        saved.Clear();
        saved.Add(Text("Yours", "circuit-group"));
        List<string> names = files.GetAll(editor.Task.FileEnding);
        if (names.Count == 0) saved.Add(Name($"Nothing yet. Make a {Noun}, give it a name at the top and save it", "circuit-empty"));
        foreach (string name in names) saved.Add(CreateRow(files, name, true));
        List<string> examples = files.Examples?.GetAll(editor.Task.FileEnding) ?? new List<string>();
        if (examples.Count == 0) return;
        saved.Add(Text("Examples", "circuit-group"));
        foreach (string name in examples) saved.Add(CreateRow(files.Examples, name, false));
    }

    private VisualElement CreateRow(BlueprintFiles from, string name, bool canDelete)
    {
        bool isPanel = editor.Design.IsPanel, isAsked = askedToDelete == name;
        VisualElement buttons = CreateBox("circuit-saved-buttons");
        if (!isPanel) buttons.Add(CreateButton("circuit-small", () => Load(from, name, true), Text("Chip")));
        buttons.Add(CreateButton("circuit-small", () => Load(from, name, false), Text(isPanel ? "Use it" : "Parts")));
        if (canDelete) buttons.Add(CreateButton(isAsked ? "circuit-small asked" : "circuit-small", () => Delete(name), Text(isAsked ? "Delete it?" : "×")));
        return CreateBox("circuit-saved-row", Name(name, "circuit-saved-name"), buttons);
    }

    private void Load(BlueprintFiles from, string name, bool isChip)
    {
        string problem;
        try
        {
            if (CircuitText.TryRead(from.Read(name, editor.Task.FileEnding), out CircuitDesign design, out problem))
            {
                design.Name = name;
                if (isChip) editor.HoldChip(design);
                else editor.Hold(design);
                canvas.Focus();
                return;
            }
        }
        catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
        {
            problem = exception.Message;
        }
        ShowHint(problem, true);
    }

    private void Delete(string name)
    {
        if (askedToDelete != name) askedToDelete = name;
        else
        {
            askedToDelete = null;
            try
            {
                files.Delete(name, editor.Task.FileEnding);
            }
            catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
            {
                ShowHint("It can't be deleted. " + exception.Message, true);
            }
        }
        FillSaved();
    }

    private void Save()
    {
        editor.Flush();
        string name = nameField.value.Trim();
        if (editor.Design.Parts.Count == 0) ShowHint($"There is nothing on the {Noun} yet", true);
        else if (name.Length == 0)
        {
            ShowHint("Give it a name first", true);
            nameField.Focus();
        }
        else
        {
            try
            {
                bool wasThere = files.Exists(name, editor.Task.FileEnding);
                files.Write(name, editor.Task.FileEnding, CircuitText.Write(GetNamedDesign()));
                ShowTab(true);
                ShowHint(wasThere ? $"Saved over the old {name}" : $"Saved as {name}. You can use it on every {Noun}, in every factory");
            }
            catch (Exception exception) when (SaveFiles.IsFileProblem(exception))
            {
                ShowHint("It isn't saved. " + exception.Message, true);
            }
        }
    }

    private CircuitDesign GetNamedDesign()
    {
        CircuitDesign named = editor.Design.Clone();
        named.Name = nameField.value.Trim();
        return named;
    }

    // ---- On the right ----

    private void FillSide()
    {
        side.Clear();
        settings = null;
        pressText = null;
        CircuitDesign design = editor.Design;
        CircuitPart part = design.Find(GetOnlySelected());

        if (part is { IsChip: true })
        {
            side.Add(Name(part.Chip, "circuit-side-title"));
            side.Add(Name($"A chip with {design.Chips[part.Chip].CountGates(CircuitRunner.MostGates)} gates. A change in it counts for every {part.Chip} on this board", "gate-about"));
            side.Add(CreateButton("circuit-action", () =>
            {
                editor.EnterChip(part.Id);
                RefreshAll();
                canvas.Fit();
            }, Text("Open it")));
        }
        else if (part != null && GateTypes.TryFind(part.Type, out GateType type))
        {
            Gate gate = new(type, part.Settings) { Text = part.Text };
            side.Add(Name(type.Name, "circuit-side-title"));
            side.Add(Name(type.Description, "gate-about"));
            if (editor.FindPressable(part.Id) is Gate pressable)
                side.Add(CreateButton("circuit-action press", () =>
                {
                    editor.PressPart(part.Id);
                    editor.LetPartGo();
                }, pressText = Text(DescribePress(pressable))));
            settings = new GateSettingsView(gate, isInWorld: false);
            settings.Changed += () =>
            {
                if (!editor.ChangeSettings(part.Id, gate)) FillSide();   // with what it still is
            };
            settings.Finished += editor.Flush;
            side.Add(settings);
            if (PanelTypes.HasNumber(type)) side.Add(new PanelValueView(editor, part.Id));
            if (type.CanResize()) side.Add(new PartSizeView(editor, part));
        }
        else if (editor.Selection.Count > 1 && design.IsPanel) side.Add(Name($"{editor.Selection.Count} parts", "circuit-side-title"));
        else if (editor.Selection.Count > 1) AddChipMaker();
        else if (editor.SelectedWire != null) side.Add(Name("Wire", "circuit-side-title"));
        else AddHelp();

        if (editor.Selection.Count > 0) side.Add(CreateButton("circuit-action", () => Copy(), Text("Copy")));
        if (editor.Selection.Count > 0 || editor.SelectedWire != null) side.Add(CreateButton("circuit-action danger", editor.Delete, Text("Delete")));
    }

    // 0 = nothing, or more than one
    private int GetOnlySelected()
    {
        foreach (int id in editor.Selection)
            if (editor.Selection.Count == 1) return id;
        return 0;
    }

    private void AddChipMaker()
    {
        TextField field = new() { maxLength = LongestName };
        field.AddToClassList("gate-text");
        field.textEdition.placeholder = "Name of the chip";
        side.Add(Name($"{editor.Selection.Count} parts", "circuit-side-title"));
        side.Add(Name("Put them together in one chip. It takes less room, and you can use it again", "gate-about"));
        side.Add(field);
        side.Add(CreateButton("circuit-action", () => editor.MakeChip(field.value.Trim().Length > 0 ? field.value.Trim() : "Chip"), Text("Make a chip")));
    }

    private void AddHelp()
    {
        if (editor.Design.IsPanel)
        {
            side.Add(Name("Your own panel", "circuit-side-title"));
            side.Add(Name("Everything you put on it is on the panel in the factory at once. Walk up to it to use it", "gate-about"));
            side.Add(Name("Buttons and levers tell a signal, lamps and dials listen to one. Lay data cables to them", "gate-about"));
            side.Add(Name("Give everything a name, so you find it back between the signals", "gate-about"));
            side.Add(Name("Ctrl C, X, V\nCtrl Z, Y\nDelete\nF: see everything", "gate-about"));
            return;
        }
        side.Add(Name("Wires", "circuit-side-title"));
        side.Add(CreateLegend("off", "Off"));
        side.Add(CreateLegend("on", "On"));
        side.Add(CreateLegend("number", "A number, like a bus"));
        side.Add(Name("The board is running, and wires light up at once. Click a button or switch on it to use it, here or when you stand in front of the board", "gate-about"));
        side.Add(Name("Inputs and outputs are what the board has in the factory. Lay data cables to them", "gate-about"));
        side.Add(Name("Ctrl C, X, V\nCtrl Z, Y\nDelete\nF: see everything", "gate-about"));
    }

    private static VisualElement CreateLegend(string kind, string text) => CreateBox("circuit-legend", CreateBox("circuit-line " + kind), Text(text));
}
