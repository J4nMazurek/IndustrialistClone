using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

// Everything on screen. Sits on "UI" in the Hierarchy, next to the PanelRenderer with GameHUD.uxml.
// It owns the construction mode and the panels, and tells the signs and the ConstructionTools.
// The recipe book is not a mode: it opens in both views, on top of whatever is going on. Neither is the panel to
// pick something for a building.
// Escape opens the pause menu when there is nothing else left to close.
[RequireComponent(typeof(PanelRenderer))]
public class GameHUD : MonoBehaviour
{
    [SerializeField] private ConstructionTools constructionTools;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ControlHand controlHand;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private ManualReader manualReader;
    [SerializeField] private SaveGames saves;

    [Header("Signs")]
    [Tooltip("Seconds that a notice stays, like what was just undone.")]
    [SerializeField, Min(0f)] private float noticeTime = 2.5f;
    [Tooltip("Seconds that the sign tells what to do with the first circuit board or control panel you place.")]
    [SerializeField, Min(0f)] private float explainTime = 7f;
    [Tooltip("Seconds that the sign shows what a delivery earned. More of them in that time are added up.")]
    [SerializeField, Min(0f)] private float earnedTime = 4f;
    [Tooltip("Seconds until the sign of the machine or pipe you point at gets new numbers.")]
    [SerializeField, Min(0f)] private float inspectRefreshTime = 0.2f;
    [Tooltip("The clock goes forward in steps of this many minutes.")]
    [SerializeField, Range(1, 60)] private int clockStep = 10;

    [Header("Recipe book")]
    [Tooltip("One more takes the place of the oldest. A change counts from the next start.")]
    [SerializeField, Min(1)] private int mostPins = 4;

    [Header("Pause menu")]
    [SerializeField] private GameSettings settings = new();

    // The player is typing in a field of any panel, also to search. Whatever reads keys by itself has to look at this.
    public static bool IsTyping { get; private set; }

    public ConstructionMode CurrentMode { get; private set; }
    public BuildDefinition SelectedBuild { get; private set; }
    public bool IsMenuOpen { get; private set; }   // stays true while the recipe book is on top of it
    public bool IsBookOpen { get; private set; }
    public bool IsPaused { get; private set; }
    public bool IsChoosing => choosingFor != null;
    public bool IsChoosingRecipe => choosingFor is { Definition: { HasChoice: false } };   // and not an item
    public bool ShowsSignals => signalsOf != null;
    public bool ShowsCircuit => circuitOf != null;
    public bool IsPanelOpen => IsMenuOpen || IsBookOpen || IsChoosing || ShowsSignals || ShowsCircuit || IsPaused;
    public int PipeTier { get; private set; } = 1;
    public ResourceKind PipeKind { get; private set; } = ResourceKind.Item;

    // The keys and buttons for the kind of pipe also count for a valve and other pipe fixtures
    public bool UsesPipeChoice => CurrentMode == ConstructionMode.Piping || (SelectedBuild != null && SelectedBuild.IsFixture);

    private PanelRenderer panel;
    private int boundVersion = -1;   // of the UXML, it is loaded again after an edit
    private VisualElement hud;       // null until the UXML is loaded, and everything below with it
    private HUDSigns signs;
    private StatusSign statusSign;
    private InspectView inspect;
    private PortSigns portSigns;
    private ControlSign controlSign;
    private ManualView manual;
    private MoneySign moneySign;
    private AirSign airSign;
    private HUDTyping typing;
    private HUDPanel menuPanel, bookPanel, choicePanel, recipeChoicePanel, signalsPanel, circuitPanel, pausePanel;
    private BuildMenuView menu;
    private RecipeBookView book;
    private ChoiceView choice;
    private RecipeChoiceView recipeChoice;
    private SignalsView signals;
    private CircuitEditorView circuit;
    private PauseMenuView pauseMenu;
    private FPSSign fpsSign;
    private RecipeBook recipeBook;
    private List<string> pinsToRestore;   // these two came before the UXML
    private (string title, string text)? waitingNotice;
    private readonly HashSet<Type> explained = new();   // kinds of tasks the player heard about since the start

    private Build choosingFor;       // the building the player is picking something for, or null
    private Build signalsOf;         // the building whose signals are on screen, or null
    private Build circuitOf;         // the circuit board the player draws on, or null
    private InputActionMap playerMap;
    private InputAction interact;
    private HUDShortcuts shortcuts;
    private bool wasTopDown;
    private int lastChangeFrame = -1;     // the frame in which a mode or panel last changed

    // One tool does all three of them
    public static bool IsCopyMode(ConstructionMode mode) =>
        mode is ConstructionMode.Copy or ConstructionMode.Paste or ConstructionMode.Move;

    private void Awake()
    {
        IsTyping = false;
        panel = GetComponent<PanelRenderer>();
        panel.RegisterUIReloadCallback(BindUI);
        playerMap = playerInput.actions.FindActionMap("Player", true);
        interact = playerMap.FindAction("Interact", true);
        shortcuts = new HUDShortcuts(playerInput.actions);
        constructionTools.Finished += LeaveMode;
        controlHand.ChoiceWanted += ChooseFor;
        controlHand.SignalsWanted += ShowSignals;
        controlHand.CircuitWanted += ShowCircuit;
        constructionTools.DataTool.SignalsWanted += ShowSignals;
        constructionTools.BuildTool.Placed += ExplainPlaced;
        settings.Load();
    }

    private void OnEnable()
    {
        shortcuts.Enable();
        Refresh();
    }

    private void OnDisable()
    {
        bool wasPanelOpen = IsPanelOpen;
        CurrentMode = ConstructionMode.None;
        SelectedBuild = null;
        IsMenuOpen = false;
        IsBookOpen = false;
        choosingFor = signalsOf = null;
        CloseCircuit();
        IsPaused = false;
        Time.timeScale = 1f;

        // The other objects may be gone already when the game closes
        if (wasPanelOpen && playerInput != null && playerInput.isActiveAndEnabled) GiveControlToPlayer(true);
        if (constructionTools != null)
        {
            constructionTools.IsPaused = false;
            constructionTools.StartMode(ConstructionMode.None);
        }
        shortcuts.Disable();
        Refresh();
    }

    private void OnDestroy()
    {
        panel.UnregisterUIReloadCallback(BindUI);
        if (constructionTools != null)
        {
            constructionTools.Finished -= LeaveMode;
            constructionTools.DataTool.SignalsWanted -= ShowSignals;
            constructionTools.BuildTool.Placed -= ExplainPlaced;
        }
        if (controlHand == null) return;
        controlHand.ChoiceWanted -= ChooseFor;
        controlHand.SignalsWanted -= ShowSignals;
        controlHand.CircuitWanted -= ShowCircuit;
    }

    private void BindUI(PanelRenderer sender, VisualElement root, int version)
    {
        if (boundVersion == version) return;
        boundVersion = version;
        hud = root.Q("hud");
        typing = new HUDTyping(hud);

        inspect = new InspectView(root.Q("inspect"),
            interact.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions),   // or it says "Hold E"
            constructionTools.XRay.GetPowerColor);
        portSigns = new PortSigns(root.Q("port-signs"));
        controlSign = new ControlSign(root);
        manual = new ManualView(root.Q("manual"),
            interact.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions));
        statusSign = new StatusSign(root.Q("status"));
        signs = new HUDSigns(root, playerMap.FindAction("SwitchCamera"));
        moneySign = new MoneySign(root);
        airSign = new AirSign(root);
        fpsSign = new FPSSign(root.Q<Label>("fps-sign"));
        BindPanels(root);
        BindButtons(root);
        hud.Query<Button>().ForEach(button => button.focusable = false);
        hud.Query<ScrollView>().ForEach(scroll => scroll.focusable = false);
        Refresh();
        if (waitingNotice is (string title, string text)) ShowNotice(title, text);
    }

    private void BindPanels(VisualElement root)
    {
        BuildRegistry registry = constructionTools.Registry;
        recipeBook = new RecipeBook(registry.Definitions);
        VisualElement menuRoot = root.Q("build-menu");
        VisualElement bookRoot = root.Q("recipe-book");

        menuPanel = new HUDPanel(menuRoot);
        menu = new BuildMenuView(menuRoot, registry.Definitions, recipeBook);
        menu.BuildWanted += Select;
        menu.RecipesWanted += building =>
        {
            book.OpenFresh(building);
            SetBook(true);
        };

        bookPanel = new HUDPanel(bookRoot);
        book = new RecipeBookView(bookRoot, new PinnedRecipes(root.Q("pins"), mostPins), recipeBook);
        book.BuildWanted += Select;
        book.OpenWanted += () => SetBook(true);

        VisualElement choiceRoot = root.Q("choice-panel");
        choicePanel = new HUDPanel(choiceRoot);
        choice = new ChoiceView(choiceRoot, recipeBook.Resources);
        choice.Picked += Pick;

        VisualElement recipeChoiceRoot = root.Q("recipe-choice-panel");
        recipeChoicePanel = new HUDPanel(recipeChoiceRoot);
        recipeChoice = new RecipeChoiceView(recipeChoiceRoot);
        recipeChoice.Picked += PickRecipe;

        VisualElement signalsRoot = root.Q("signals-panel");
        signalsPanel = new HUDPanel(signalsRoot);
        signals = new SignalsView(signalsRoot);
        signals.Picked += PickSignal;
        signals.RemoveWanted += wire =>
        {
            constructionTools.WorldController.Remove(wire.InstanceID);
            signals.Fill();
        };

        VisualElement circuitRoot = root.Q("circuit-panel");
        circuitPanel = new HUDPanel(circuitRoot);
        circuit = new CircuitEditorView(circuitRoot, registry.Definitions, saves, constructionTools.World.Wallet);
        circuit.CloseWanted += () => ShowCircuit(null);
        circuit.UpgradeWanted += UpgradeBoard;
        circuit.UndoWanted += () => constructionTools.Undo();
        circuit.RedoWanted += () => constructionTools.Redo();
        circuit.DesignChanged += (build, design) => constructionTools.WorldController.SetDesign(build, design);

        VisualElement pauseRoot = root.Q("pause-menu");
        pausePanel = new HUDPanel(pauseRoot);
        pauseMenu = new PauseMenuView(pauseRoot, settings, saves, constructionTools.World.Wallet);
        pauseMenu.ResumeWanted += () => SetPaused(false);
        pauseMenu.SampleWanted += constructionTools.Effects.PlaySample;
        if (pinsToRestore != null) SetPins(pinsToRestore);
    }

    private void BindButtons(VisualElement root)
    {
        BindButton("build-button", ToggleBuildMenu);
        BindButton("wiring-button", () => ToggleMode(ConstructionMode.Wiring));
        BindButton("piping-button", () => ToggleMode(ConstructionMode.Piping));
        BindButton("delete-button", () => ToggleMode(ConstructionMode.Delete));
        BindButton("copy-button",
            () => SetMode(IsCopyMode(CurrentMode) ? ConstructionMode.None : ConstructionMode.Copy));
        BindButton("data-button", () => ToggleMode(ConstructionMode.Data));
        BindButton("close-signals-button", () => ShowSignals(null));
        BindButton("recipes-button", ToggleBook);
        BindButton("close-button", LeaveMode);
        BindButton("close-book-button", ToggleBook);
        BindButton("close-choice-button", () => ChooseFor(null));
        BindButton("close-recipe-choice-button", () => ChooseFor(null));
        BindButton("xray-sign", ToggleXRay);
        BindButton("undo-sign", Undo);
        BindButton("redo-sign", Redo);
        BindButton("tier1-button", () => SetPipe(PipeKind, 1));
        BindButton("tier2-button", () => SetPipe(PipeKind, 2));
        BindButton("item-pipe-button", () => SetPipe(ResourceKind.Item, PipeTier));
        BindButton("fluid-pipe-button", () => SetPipe(ResourceKind.Fluid, PipeTier));

        void BindButton(string buttonName, Action clicked) => root.Q<Button>(buttonName).clicked += clicked;
    }

    private void Update()
    {
        if (hud == null) return;
        if (wasTopDown != CameraController.IsTopDown)
        {
            wasTopDown = CameraController.IsTopDown;
            if (!wasTopDown) LeaveMode();   // construction ends when the player lands
            Refresh();
        }

        typing.Refresh();
        IsTyping = typing.IsTyping || controlHand.IsTyping;
        if (IsBookOpen) book.Search.KeepFocus();
        else if (IsMenuOpen) menu.Search.KeepFocus();
        else if (IsChoosing && !IsChoosingRecipe && !IsInteractHeld()) choice.Search.KeepFocus();   // or that key types a letter

        constructionTools.IsPointerOverHUD = IsPointerOverHUD();
        Weather weather = constructionTools.World.Weather;
        Build build = null;
        Pipe pipe = null;
        if (CurrentMode == ConstructionMode.None && !IsPanelOpen)
            constructionTools.TryGetPointedAt(out build, out pipe);
        // In a building its screens tell all of that
        if (build != null && operating.Inside?.Build == build) build = null;
        inspect.Show(build, pipe, weather, inspectRefreshTime);
        portSigns.Show(FindBuildWithSigns(build), constructionTools.XRay.PortHeight);
        controlSign.Show(controlHand, IsPanelOpen);
        manual.Show(manualReader, IsPanelOpen);
        signs.ShowWeather(weather, clockStep);
        airSign.Show(constructionTools.World.Air, IsPanelOpen);
        moneySign.Show(constructionTools.World.Wallet, earnedTime);
        fpsSign.Show(settings.ShowsFPS);

        // In first person ControlHand does this with the interact key
        if (build != null && WasClickedFromAbove()) controlHand.Interact(build);
        else UseShortcuts();
    }

    // Whose ports get names: the building that is about to be placed, or the one the player points at, also at the cell
    // where a pipe to it goes
    private Build FindBuildWithSigns(Build pointedAt)
    {
        if (!CameraController.IsTopDown || IsPanelOpen) return null;
        if (constructionTools.XRay.Guided != null) return constructionTools.XRay.Guided;
        if (!constructionTools.XRay.IsEnabled || CurrentMode is not (ConstructionMode.None or ConstructionMode.Piping)) return null;
        if (pointedAt == null) constructionTools.TryGetPointedAt(out pointedAt, out _);
        return pointedAt ?? constructionTools.FindPortAtCursor();
    }

    private bool WasClickedFromAbove() => CameraController.IsTopDown && !constructionTools.IsPointerOverHUD &&
        Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

    // Also while a panel is open and the action itself is off
    private bool IsInteractHeld()
    {
        foreach (InputControl control in interact.controls)
            if (control.IsPressed()) return true;
        return false;
    }

    private bool IsPointerOverHUD()
    {
        if (IsPanelOpen) return true;
        if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null || hud.panel == null) return false;

        Vector2 position = Mouse.current.position.ReadValue();
        position.y = Screen.height - position.y;   // panels count from the top
        position = RuntimePanelUtils.ScreenToPanel(hud.panel, position);
        return signs.IsUnder(position, UsesPipeChoice) || book.Pins.IsUnder(position);
    }

    private void UseShortcuts()
    {
        if (controlHand.IsTyping) return;   // a number on a panel, and ControlHand does its Escape
        if (shortcuts.WasBackPressed) GoBack();
        // In the build menu and the recipe book the number keys go on, and the search leaves them out of its text
        else if (IsTyping && !(typing.IsSearching && (IsMenuOpen || IsBookOpen))) return;
        else if (IsPaused || ShowsCircuit) return;   // the board has its own keys
        else if (shortcuts.WasSavePressed) SaveQuickly();
        else if (shortcuts.WasLoadPressed) OpenLoadPage();
        else if (shortcuts.WasRecipeBookPressed) ToggleBook();
        else if (IsChoosingRecipe) recipeChoice.TryUseKeys();
        else if (ShowsSignals || manualReader.IsOpen) return;   // the numbers are for the settings of a gate or the tabs of the manual then
        else if (shortcuts.WasBuildPressed) ToggleBuildMenu();
        else if (shortcuts.WasWirePressed) ToggleMode(ConstructionMode.Wiring);
        else if (shortcuts.WasPipePressed) ToggleMode(ConstructionMode.Piping);
        else if (shortcuts.WasDeletePressed) ToggleMode(ConstructionMode.Delete);
        else if (shortcuts.WasDataPressed) ToggleMode(ConstructionMode.Data);
        else if (CameraController.IsTopDown && !IsPanelOpen) UseTopDownShortcuts();
    }

    // These only work from above, and never while the keyboard belongs to a search field
    private void UseTopDownShortcuts()
    {
        if (shortcuts.WasCopyPressed) SetMode(ConstructionMode.Copy);
        else if (shortcuts.WasMovePressed) SetMode(ConstructionMode.Move);
        else if (shortcuts.WasRedoPressed) Redo();
        else if (shortcuts.WasUndoPressed) Undo();
        else if (shortcuts.WasPastePressed)   // without a copy there is something to select first
            SetMode(constructionTools.HasCopy ? ConstructionMode.Paste : ConstructionMode.Copy);

        if (shortcuts.WasXRayPressed) ToggleXRay();
        if (!UsesPipeChoice) return;
        if (shortcuts.WasPipeTierPressed) SetPipe(PipeKind, PipeTier == 1 ? 2 : 1);
        if (shortcuts.WasPipeKindPressed)
            SetPipe(PipeKind == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item, PipeTier);
    }

    // After the tools have run, so the signs never lag behind them
    private void LateUpdate()
    {
        if (hud == null) return;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) statusSign.EndNotice();
        if (statusSign.IsOutOfDate || signs.IsOutOfDate(constructionTools)) Refresh();
        if (IsMenuOpen) menu.ShowPrices(constructionTools.World.Wallet);
        if (IsPanelOpen) return;

        // A tool that just started may only fill in its hint on its next frame
        bool canUseDefault = Time.frameCount > lastChangeFrame + 1;
        statusSign.ShowHint(constructionTools.Hint, CurrentMode, SelectedBuild, canUseDefault);
        statusSign.ShowCost(constructionTools.Cost, constructionTools.World.Wallet);
    }

    private void ToggleBuildMenu()
    {
        if (IsMenuOpen && !IsBookOpen) LeaveMode();
        else SetMode(ConstructionMode.Build, openMenu: true);
    }

    private void ToggleMode(ConstructionMode mode) => SetMode(CurrentMode == mode ? ConstructionMode.None : mode);

    private void Select(BuildDefinition building) => SetMode(ConstructionMode.Build, building);

    private void LeaveMode() => SetMode(ConstructionMode.None);

    // Takes one step back: the search, then the recipe book, then the rest. With nothing left it pauses.
    private void GoBack()
    {
        if (DropDownList.TryClose(hud)) return;
        if (IsPaused && pauseMenu.TryGoBack()) return;
        if (!IsPaused && typing.TryCancel()) return;
        if (IsPaused) SetPaused(false);
        else if (IsBookOpen && book.Search.HasQuery) book.Search.Clear();
        else if (IsBookOpen) SetBook(false);
        else if (IsChoosing && choice.Search.HasQuery) choice.Search.Clear();
        else if (IsChoosing) ChooseFor(null);
        else if (ShowsSignals) ShowSignals(null);
        else if (ShowsCircuit)
        {
            if (!circuit.TryGoBack()) ShowCircuit(null);
        }
        else if (IsMenuOpen && menu.Search.HasQuery) menu.Search.Clear();
        else if (manualReader.IsOpen) manualReader.Close();
        else if (CurrentMode != ConstructionMode.None) LeaveMode();
        else SetPaused(true);
    }

    private void Undo() => ShowNotice("Undo", constructionTools.Undo() ?? "There is nothing to undo");

    private void Redo() => ShowNotice("Redo", constructionTools.Redo() ?? "There is nothing to redo");

    private void SaveQuickly()
    {
        string name = saves.SuggestName();
        string problem = saves.Save(name);
        ShowNotice(problem == null ? "Saved" : "Not saved", problem ?? name);
    }

    private void OpenLoadPage()
    {
        SetPaused(true);
        if (IsPaused) pauseMenu.OpenToLoad();
    }

    // For a save: the keys of the machine and the recipe
    public List<string> GetPins()
    {
        List<string> keys = new();
        if (book == null) return keys;
        foreach (RecipeBook.Entry entry in book.Pins.All) keys.Add($"{entry.Machine.Key} {entry.Recipe.Key}");
        return keys;
    }

    public void SetPins(List<string> keys)
    {
        pinsToRestore = book == null ? keys : null;
        if (book == null) return;
        List<RecipeBook.Entry> pins = new();
        foreach (string key in keys)
            if (recipeBook.Find(entry => $"{entry.Machine.Key} {entry.Recipe.Key}" == key) is RecipeBook.Entry found) pins.Add(found);
        book.Pins.Set(pins);
    }

    public void ShowNotice(string title, string text)
    {
        waitingNotice = hud == null ? (title, text) : null;
        if (hud == null) return;
        statusSign.ShowNotice(title, text, noticeTime);
        Refresh();
    }

    // Not a mode: it stays the way the player wants it, whatever tool they use
    private void ToggleXRay()
    {
        constructionTools.XRay.IsEnabled = !constructionTools.XRay.IsEnabled;
        Refresh();
    }

    private void SetPipe(ResourceKind kind, int tier)
    {
        PipeKind = kind;
        PipeTier = tier;
        constructionTools.SetPipe(kind, tier);
        Refresh();
    }

    private void ToggleBook() => SetBook(!IsBookOpen);

    // Leaves the mode and the tool alone, so building carries on when the book closes
    private void SetBook(bool open)
    {
        if (!isActiveAndEnabled) return;
        IsBookOpen = open;
        choosingFor = signalsOf = null;
        ApplyPanels();
    }

    // Opens the panel to pick something for this building, or closes it without one
    private void ChooseFor(Build build)
    {
        if (!isActiveAndEnabled) return;
        choosingFor = build;
        if (IsChoosingRecipe) recipeChoice.Open(build);
        else if (build != null) choice.Open(build);
        ApplyPanels();
    }

    private void Pick(ResourceDefinition resource, bool isHot)
    {
        if (choosingFor == null) return;
        constructionTools.WorldController.SetChoice(choosingFor, resource, isHot);
        ChooseFor(null);
    }

    private void PickRecipe(RecipeDefinition recipe)
    {
        if (choosingFor == null) return;
        constructionTools.WorldController.SetRecipe(choosingFor, recipe);
        ChooseFor(null);
    }

    // Null closes it
    private void ShowSignals(Build build)
    {
        if (!isActiveAndEnabled) return;
        signalsOf = build;
        DataTool tool = constructionTools.DataTool;
        if (build != null) signals.Open(build, tool.Start, tool.StartsAtInput, CurrentMode == ConstructionMode.Data);
        ApplyPanels();
    }

    // Null closes it
    private void ShowCircuit(Build build)
    {
        if (!isActiveAndEnabled) return;
        CloseCircuit();
        circuitOf = build;
        if (build != null) circuit.Open(build);
        ApplyPanels();
    }

    // What nobody would guess, once for boards and once for panels
    private void ExplainPlaced(Build build)
    {
        if (build.Task is not DesignTask || !explained.Add(build.Task.GetType())) return;
        string what = build.Task is BoardTask ? "to draw your circuit on it" : "to put buttons and lamps on it";
        statusSign?.ShowNotice(build.Definition.Title, $"Right click to stop building, then click it {what}", explainTime);
        Refresh();
    }

    private void UpgradeBoard(Build board)
    {
        BoardUpgrade result = constructionTools.WorldController.TryUpgrade(board, out Build bigger);
        if (result == BoardUpgrade.Done)
        {
            ShowCircuit(bigger);
            circuit.ShowHint($"This is a {bigger.Definition.Title} now. Everything is where it was");
        }
        else circuit.ShowHint(result == BoardUpgrade.NoRoom ? "There is no room next to it for a bigger board" : "You don't have enough money for a bigger board", true);
    }

    private void CloseCircuit()
    {
        if (circuitOf != null) circuit.Close();
        circuitOf = null;
    }

    private void PickSignal(DataEnd end, bool isListening)
    {
        DataTool tool = constructionTools.DataTool;
        if (tool.Start == null && isListening) tool.StartAtInput(end);
        else tool.Pick(end);
        ShowSignals(null);
    }

    private void SetPaused(bool isPaused)
    {
        if (!isActiveAndEnabled || hud == null) return;
        IsPaused = isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        if (isPaused) pauseMenu.Open();
        else pauseMenu.Close();
        ApplyPanels();
    }

    // Every change of the mode goes through here. Without a building, Build is only the open menu.
    private void SetMode(ConstructionMode mode, BuildDefinition building = null, bool openMenu = false)
    {
        if (!isActiveAndEnabled) return;
        if (mode != ConstructionMode.None && !CameraController.IsTopDown) return;   // no building in first person

        statusSign?.EndNotice();
        CurrentMode = mode;
        SelectedBuild = building;
        IsMenuOpen = openMenu;
        IsBookOpen = false;
        choosingFor = signalsOf = null;
        CloseCircuit();
        ApplyPanels();

        if (UsesPipeChoice) constructionTools.SetPipe(PipeKind, PipeTier);
        constructionTools.StartMode(mode, building);
    }

    private void ApplyPanels()
    {
        lastChangeFrame = Time.frameCount;
        if (hud != null)
        {
            menu.Search.Clear();
            book.Search.Clear();
            choice.Search.Clear();
            if (!IsMenuOpen || IsBookOpen) menu.Search.Blur();
            if (!IsBookOpen) book.Search.Blur();
            if (!IsChoosing) choice.Search.Blur();
            if (!ShowsSignals) signals.Close();
            DropDownList.TryClose(hud);
        }
        constructionTools.IsPaused = IsPanelOpen;
        GiveControlToPlayer(!IsPanelOpen);
        Refresh();
    }

    // While a panel is open the keyboard belongs to its search field, and the mouse to the panel
    private void GiveControlToPlayer(bool hasControl)
    {
        if (hasControl) playerMap.Enable();
        else playerMap.Disable();

        bool isTopDown = CameraController.IsTopDown;
        CursorLockMode lockWhilePlaying = isTopDown ? CursorLockMode.Confined : CursorLockMode.Locked;
        Cursor.lockState = hasControl ? lockWhilePlaying : CursorLockMode.None;
        Cursor.visible = !hasControl || isTopDown;
    }

    private void Refresh()
    {
        if (hud == null) return;
        hud.style.display = isActiveAndEnabled ? DisplayStyle.Flex : DisplayStyle.None;
        hud.EnableInClassList("first-person", !CameraController.IsTopDown);   // hides what only works from above

        menuPanel.SetOpen(IsMenuOpen && !IsBookOpen);
        bookPanel.SetOpen(IsBookOpen);
        choicePanel.SetOpen(IsChoosing && !IsChoosingRecipe);
        recipeChoicePanel.SetOpen(IsChoosingRecipe);
        signalsPanel.SetOpen(ShowsSignals);
        circuitPanel.SetOpen(ShowsCircuit);
        hud.EnableInClassList("drawing", ShowsCircuit);   // that needs the whole screen
        pausePanel.SetOpen(IsPaused);
        statusSign.Refresh(CurrentMode, SelectedBuild, IsPanelOpen);
        signs.Refresh(this, constructionTools);
    }
}
