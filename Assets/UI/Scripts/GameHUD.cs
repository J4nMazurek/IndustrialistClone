using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

// Copy, Paste and Move are one tool: Paste starts with the last copy, Move takes the originals away
public enum ConstructionMode { None, Build, Wiring, Piping, Delete, Copy, Paste, Move }

// Owns the construction mode and the input, and shows the signs, the build menu and the recipe book.
// The recipe book is not a mode: it opens in both views, on top of whatever is going on.
[RequireComponent(typeof(PanelRenderer))]
public class GameHUD : MonoBehaviour
{
    [SerializeField] private BuildingSystemController buildingSystem;
    [SerializeField] private PlayerInput playerInput;

    public ConstructionMode CurrentMode { get; private set; }
    public BuildDefinition SelectedBuild { get; private set; }
    public bool IsMenuOpen { get; private set; }   // stays true while the recipe book is on top of it
    public bool IsBookOpen { get; private set; }
    public int PipeTier { get; private set; } = 1;
    public ResourceKind PipeKind { get; private set; } = ResourceKind.Item;
    public bool IsPanelOpen => IsMenuOpen || IsBookOpen;
    public bool CanUseWorld => isActiveAndEnabled && !IsPanelOpen &&
        Time.frameCount > lastChange && (CurrentMode == ConstructionMode.Delete ||
        (CurrentMode == ConstructionMode.Build && SelectedBuild != null));

    private PanelRenderer panel;
    private VisualElement hud, toolbar, pipeBar, status, viewSign, weatherSign, xrayLegend, undoSigns;
    private Button build, wiring, piping, delete, copy, recipes, tier1, tier2, itemPipe, fluidPipe, xraySign, undo, redo;
    private Label statusName, statusHint, viewKey, viewLabel, xrayLabel, weatherName, weatherTime;
    private HUDPanel menuPanel, bookPanel;
    private BuildMenuView menu;
    private RecipeBookView book;
    private InspectView inspect;

    private InputActionMap playerMap;
    private InputAction buildKey, pipeKey, deleteKey, recipeKey, cancelKey, wireKey;
    private readonly System.Collections.Generic.List<InputAction> enabledHere = new();
    private int version = -1, lastChange = -1;
    private bool initialized;
    private bool wasTopDown;
    private string shownHint, shownWeather;
    private int shownTime = -1;      // in steps of ten minutes
    private string notice = "";      // what undo just did, shown in the status sign for a moment
    private float noticeEnd;
    private bool showsNotice, couldUndo, couldRedo;

    private void Awake()
    {
        panel = GetComponent<PanelRenderer>();
        panel.RegisterUIReloadCallback(Bind);
        playerMap = playerInput.actions.FindActionMap("Player", true);
        buildingSystem.Finished += Cancel;
    }

    private void Start()
    {
        InputActionAsset actions = playerInput.actions;
        buildKey = actions.FindAction("Construction/BuildMode");
        wireKey = actions.FindAction("Construction/WiringMode");
        pipeKey = actions.FindAction("Construction/PipingMode");
        deleteKey = actions.FindAction("Construction/DeleteMode");
        recipeKey = actions.FindAction("UI/RecipeBook");
        cancelKey = actions.FindAction("UI/Cancel");
        if (buildKey == null || wireKey == null || pipeKey == null || deleteKey == null || recipeKey == null || cancelKey == null)
        {
            Debug.LogError("Check the BuildMode, WiringMode, PipingMode, DeleteMode, RecipeBook and Cancel actions.", this);
            enabled = false;
            return;
        }
        initialized = true;
        EnableShortcuts();
        Refresh();
    }

    private void OnEnable()
    {
        if (initialized) EnableShortcuts();
        Refresh();
    }

    private void EnableShortcuts()
    {
        enabledHere.Clear();
        foreach (InputAction key in new[] { buildKey, wireKey, pipeKey, deleteKey, recipeKey, cancelKey })
        {
            if (key.enabled) continue;
            key.Enable();
            enabledHere.Add(key);
        }
    }

    private void Bind(PanelRenderer sender, VisualElement root, int currentVersion)
    {
        if (version == currentVersion) return;
        version = currentVersion;
        hud = root.Q("hud");
        toolbar = root.Q("toolbar");
        pipeBar = root.Q("pipe-bar");
        status = root.Q("status");
        statusName = root.Q<Label>("status-name");
        statusHint = root.Q<Label>("status-hint");
        shownHint = null;
        viewSign = root.Q("view-sign");
        weatherSign = root.Q("weather-sign");
        weatherName = root.Q<Label>("weather-name");
        weatherTime = root.Q<Label>("weather-time");
        shownWeather = null;
        shownTime = -1;
        InputAction interact = playerMap.FindAction("Interact");
        inspect = new InspectView(root.Q("inspect"), interact != null ? interact.GetBindingDisplayString(0) : "E");
        viewKey = root.Q<Label>("view-key");
        viewLabel = root.Q<Label>("view-label");
        xrayLabel = root.Q<Label>("xray-label");
        xrayLegend = root.Q("xray-legend");

        build = BindButton("build-button", ToggleBuild);
        wiring = BindButton("wiring-button", ToggleWiring);
        piping = BindButton("piping-button", TogglePiping);
        delete = BindButton("delete-button", ToggleDelete);
        copy = BindButton("copy-button", ToggleCopy);
        recipes = BindButton("recipes-button", ToggleBook);
        xraySign = BindButton("xray-sign", ToggleXRay);
        undoSigns = root.Q("undo-signs");
        undo = BindButton("undo-sign", Undo);
        redo = BindButton("redo-sign", Redo);
        tier1 = BindButton("tier1-button", () => SetTier(1));
        tier2 = BindButton("tier2-button", () => SetTier(2));
        itemPipe = BindButton("item-pipe-button", () => SetPipeKind(ResourceKind.Item));
        fluidPipe = BindButton("fluid-pipe-button", () => SetPipeKind(ResourceKind.Fluid));
        BindButton("close-button", Cancel);
        BindButton("close-book-button", ToggleBook);
        hud.Query<Button>().ForEach(button => button.focusable = false);
        hud.Query<ScrollView>().ForEach(scroll => scroll.focusable = false);

        BuildRegistry registry = buildingSystem.Registry;
        RecipeBook recipeBook = new(registry.Definitions);
        VisualElement menuRoot = root.Q("build-menu"), bookRoot = root.Q("recipe-book");
        menuPanel = new HUDPanel(menuRoot);
        bookPanel = new HUDPanel(bookRoot);
        menu = new BuildMenuView(menuRoot, registry.Definitions, recipeBook);
        menu.Chosen += Select;
        menu.RecipesWanted += building =>
        {
            book.OpenFresh(building);
            SetBook(true);
        };
        book = new RecipeBookView(bookRoot, root.Q("pins"), recipeBook);
        book.BuildWanted += Select;
        book.OpenWanted += () => SetBook(true);
        Refresh();

        Button BindButton(string name, Action clicked)
        {
            Button button = root.Q<Button>(name);
            button.clicked += clicked;
            return button;
        }
    }

    private void Update()
    {
        if (!initialized || hud == null) return;
        if (wasTopDown != CameraController.IsTopDown)
        {
            wasTopDown = CameraController.IsTopDown;
            if (!wasTopDown) Cancel();   // construction ends when the player lands
            Refresh();
        }

        if (IsBookOpen) book.Search.KeepFocus();
        else if (IsMenuOpen) menu.Search.KeepFocus();

        buildingSystem.PointerOverHUD = IsPointerOverHUD();
        Build build = null;
        Pipe pipe = null;
        if (CurrentMode == ConstructionMode.None && !IsPanelOpen) buildingSystem.TryGetPointedAt(out build, out pipe);
        inspect.Show(build, pipe, buildingSystem.Weather);
        ShowWeather(buildingSystem.Weather);

        if (cancelKey.WasPressedThisFrame()) GoBack();
        else if (recipeKey.WasPressedThisFrame()) ToggleBook();
        else if (buildKey.WasPressedThisFrame()) ToggleBuild();
        else if (wireKey.WasPressedThisFrame()) ToggleWiring();
        else if (pipeKey.WasPressedThisFrame()) TogglePiping();
        else if (deleteKey.WasPressedThisFrame()) ToggleDelete();
        else if (Keyboard.current != null && CameraController.IsTopDown && !IsPanelOpen) UseKeys(Keyboard.current);
    }

    // The time goes in steps of ten minutes, which is a new text every ten seconds or so
    private void ShowWeather(Weather weather)
    {
        string title = weather.Title;
        if (title != shownWeather) weatherName.text = shownWeather = title;

        int time = weather.Clock.IsRunning ? (int)(weather.Clock.Hour * 6f) : -2;   // it is always noon without a clock
        if (time == shownTime) return;
        shownTime = time;
        weatherTime.style.display = time < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        weatherTime.text = $"{time / 6:00}:{time % 6 * 10:00}";
    }

    // Shortcuts that only work from above, and never while the keyboard belongs to a search field
    private void UseKeys(Keyboard keys)
    {
        if (keys.ctrlKey.isPressed)
        {
            if (keys.cKey.wasPressedThisFrame) Change(ConstructionMode.Copy, null, false);
            else if (keys.xKey.wasPressedThisFrame) Change(ConstructionMode.Move, null, false);
            else if (WasPressed("y", keys.yKey) || (keys.shiftKey.isPressed && WasPressed("z", keys.zKey))) Redo();
            else if (WasPressed("z", keys.zKey)) Undo();
            else if (keys.vKey.wasPressedThisFrame)   // without a copy there is something to select first
                Change(buildingSystem.HasCopy ? ConstructionMode.Paste : ConstructionMode.Copy, null, false);
            return;
        }

        if (keys.xKey.wasPressedThisFrame) ToggleXRay();
        if (CurrentMode != ConstructionMode.Piping) return;
        if (keys.tKey.wasPressedThisFrame) SetTier(PipeTier == 1 ? 2 : 1);
        if (keys.fKey.wasPressedThisFrame)
            SetPipeKind(PipeKind == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item);
    }

    // Z and Y trade places on some keyboards, so these two go by what is printed on the key
    private static bool WasPressed(string letter, KeyControl usual) =>
        (Keyboard.current.FindKeyOnCurrentKeyboardLayout(letter) ?? usual).wasPressedThisFrame;

    private void Undo() => ShowNotice(buildingSystem.Undo() ?? "There is nothing to undo");
    private void Redo() => ShowNotice(buildingSystem.Redo() ?? "There is nothing to redo");

    private void ShowNotice(string text)
    {
        notice = text;
        noticeEnd = Time.unscaledTime + 2.5f;
        Refresh();
    }

    // After the tools have run, so the sign never lags behind them
    private void LateUpdate()
    {
        if (!initialized || hud == null) return;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) noticeEnd = 0f;
        if (showsNotice != Time.unscaledTime < noticeEnd ||
            couldUndo != buildingSystem.CanUndo || couldRedo != buildingSystem.CanRedo) Refresh();
        if ((CurrentMode == ConstructionMode.None && !showsNotice) || IsPanelOpen) return;

        string hint = showsNotice ? notice : buildingSystem.Hint;
        // A tool that just started may only fill it in on its next frame
        if (string.IsNullOrEmpty(hint) && Time.frameCount > lastChange + 1) hint = GetDefaultHint();
        if (hint == shownHint) return;
        shownHint = hint;
        statusHint.text = "<line-height=1em>" + hint;   // a long one takes two lines
    }

    private string GetDefaultHint() => CurrentMode switch
    {
        ConstructionMode.Build when SelectedBuild != null && SelectedBuild.Power.Role == PowerRole.Pole =>
            "Click to place it, R to rotate, hold Shift to wire it to the last one",
        ConstructionMode.Build => "Click to place it, R to rotate",
        ConstructionMode.Wiring => "Click a machine or a pole",
        ConstructionMode.Piping => "Drag to draw a pipe, or click two places to connect them",
        ConstructionMode.Delete => "Click what you want to remove",
        _ => ""
    };

    private bool IsPointerOverHUD()
    {
        if (IsPanelOpen) return true;
        if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null || hud.panel == null) return false;
        Vector2 position = Mouse.current.position.ReadValue();
        position.y = Screen.height - position.y;   // panels count from the top
        position = RuntimePanelUtils.ScreenToPanel(hud.panel, position);
        // Not Pick(): that also finds the cards of the closed build menu
        return IsOverChild(toolbar, position) || IsOverChild(book.Pins, position) ||
            (CurrentMode == ConstructionMode.Piping && IsOverChild(pipeBar, position)) ||
            (CameraController.IsTopDown && (xraySign.worldBound.Contains(position) || IsOverChild(undoSigns, position)));
    }

    private static bool IsOverChild(VisualElement parent, Vector2 position)
    {
        foreach (VisualElement child in parent.Children())
            if (child.resolvedStyle.visibility == Visibility.Visible && child.worldBound.Contains(position)) return true;
        return false;
    }

    // The keyboard belongs to the search field while a panel is open, and the mouse to the panel
    private void SetPlayerInput(bool active)
    {
        if (active)
            playerMap.Enable();
        else
            playerMap.Disable();

        Cursor.lockState = active
            ? CameraController.IsTopDown ? CursorLockMode.Confined : CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !active || CameraController.IsTopDown;
    }

    private void ToggleBuild()
    {
        if (IsMenuOpen && !IsBookOpen) Cancel();
        else Change(ConstructionMode.Build, null, true);
    }

    private void ToggleWiring() => Change(CurrentMode == ConstructionMode.Wiring
        ? ConstructionMode.None : ConstructionMode.Wiring, null, false);

    private void TogglePiping() => Change(CurrentMode == ConstructionMode.Piping
        ? ConstructionMode.None : ConstructionMode.Piping, null, false);

    private void ToggleDelete() => Change(CurrentMode == ConstructionMode.Delete
        ? ConstructionMode.None : ConstructionMode.Delete, null, false);

    private void ToggleCopy() => Change(IsCopyMode ? ConstructionMode.None : ConstructionMode.Copy, null, false);

    private bool IsCopyMode => CurrentMode is ConstructionMode.Copy or ConstructionMode.Paste or ConstructionMode.Move;

    // Not a mode: it stays the way the player wants it, whatever tool they use
    private void ToggleXRay()
    {
        if (buildingSystem.Blueprint == null) return;
        buildingSystem.Blueprint.IsEnabled = !buildingSystem.Blueprint.IsEnabled;
        Refresh();
    }

    private void ToggleBook() => SetBook(!IsBookOpen);

    private void Select(BuildDefinition building) => Change(ConstructionMode.Build, building, false);

    private void Cancel() => Change(ConstructionMode.None, null, false);

    // Escape takes one step back: the search, then the recipe book, then the rest
    private void GoBack()
    {
        HUDSearch search = IsBookOpen ? book.Search : IsMenuOpen ? menu.Search : null;
        if (search != null && search.Query.Length > 0) search.Set("");
        else if (IsBookOpen) SetBook(false);
        else Cancel();
    }

    private void SetTier(int tier)
    {
        PipeTier = tier;
        buildingSystem.SetPipe(PipeKind, PipeTier);
        Refresh();
    }

    private void SetPipeKind(ResourceKind kind)
    {
        PipeKind = kind;
        buildingSystem.SetPipe(PipeKind, PipeTier);
        Refresh();
    }

    // Leaves the mode and the tool alone, so building carries on when the book closes
    private void SetBook(bool open)
    {
        if (!initialized || !isActiveAndEnabled) return;
        IsBookOpen = open;
        ApplyPanels();
    }

    private void Change(ConstructionMode mode, BuildDefinition building, bool openMenu)
    {
        if (!initialized || !isActiveAndEnabled) return;
        if (mode != ConstructionMode.None && !CameraController.IsTopDown) return;   // no building in first person
        noticeEnd = 0f;
        CurrentMode = mode;
        SelectedBuild = building;
        IsMenuOpen = openMenu;
        IsBookOpen = false;
        ApplyPanels();

        switch (mode)
        {
            case ConstructionMode.Build:
                if (building != null) buildingSystem.StartBuildPreview(building);
                else buildingSystem.StopAll();   // the menu is open, so clicks belong to it
                break;
            case ConstructionMode.Wiring:
                buildingSystem.StartWiring();
                break;
            case ConstructionMode.Piping:
                buildingSystem.SetPipe(PipeKind, PipeTier);
                buildingSystem.StartPiping();
                break;
            case ConstructionMode.Delete:
                buildingSystem.StartDeleting();
                break;
            case ConstructionMode.Copy:
                buildingSystem.StartCopying();
                break;
            case ConstructionMode.Paste:
                buildingSystem.StartPasting();
                break;
            case ConstructionMode.Move:
                buildingSystem.StartMoving();
                break;
            default:
                buildingSystem.StopAll();
                break;
        }
    }

    private void ApplyPanels()
    {
        lastChange = Time.frameCount;
        if (menu != null)
        {
            menu.Search.Set("");
            book.Search.Set("");
            if (!IsMenuOpen || IsBookOpen) menu.Search.Blur();
            if (!IsBookOpen) book.Search.Blur();
        }
        buildingSystem.Paused = IsPanelOpen;
        SetPlayerInput(!IsPanelOpen);
        Refresh();
    }

    private void Refresh()
    {
        if (hud == null) return;
        bool isTopDown = CameraController.IsTopDown;
        bool isPiping = CurrentMode == ConstructionMode.Piping;
        hud.style.display = isActiveAndEnabled && initialized ? DisplayStyle.Flex : DisplayStyle.None;
        hud.EnableInClassList("first-person", !isTopDown);   // hides what only works from above

        menuPanel.SetOpen(IsMenuOpen && !IsBookOpen);
        bookPanel.SetOpen(IsBookOpen);

        build.EnableInClassList("selected", CurrentMode == ConstructionMode.Build && !IsBookOpen);
        wiring.EnableInClassList("selected", CurrentMode == ConstructionMode.Wiring);
        piping.EnableInClassList("selected", isPiping);
        delete.EnableInClassList("selected", CurrentMode == ConstructionMode.Delete);
        copy.EnableInClassList("selected", IsCopyMode);
        recipes.EnableInClassList("selected", IsBookOpen);

        pipeBar.EnableInClassList("shown", isPiping && !IsPanelOpen);
        tier1.EnableInClassList("selected", PipeTier == 1);
        tier2.EnableInClassList("selected", PipeTier == 2);
        itemPipe.EnableInClassList("selected", PipeKind == ResourceKind.Item);
        fluidPipe.EnableInClassList("selected", PipeKind == ResourceKind.Fluid);

        showsNotice = Time.unscaledTime < noticeEnd;
        couldUndo = buildingSystem.CanUndo;
        couldRedo = buildingSystem.CanRedo;
        undo.EnableInClassList("hidden", !couldUndo);
        redo.EnableInClassList("hidden", !couldRedo);
        undoSigns.style.display = IsPanelOpen ? DisplayStyle.None : StyleKeyword.Null;

        statusName.text = CurrentMode switch
        {
            ConstructionMode.Build => SelectedBuild != null ? SelectedBuild.Title : "",
            ConstructionMode.Wiring => "Wire mode",
            ConstructionMode.Piping => "Pipe mode",
            ConstructionMode.Delete => "Delete mode",
            ConstructionMode.Copy => "Copy mode",
            ConstructionMode.Paste => "Paste mode",
            ConstructionMode.Move => "Move mode",
            _ => showsNotice ? "Undo" : ""
        };
        status.EnableInClassList("shown", statusName.text.Length > 0 && !IsPanelOpen);
        status.EnableInClassList("deleting", CurrentMode == ConstructionMode.Delete);
        status.EnableInClassList("wiring", CurrentMode == ConstructionMode.Wiring);
        status.EnableInClassList("piping", isPiping);
        status.EnableInClassList("copying", IsCopyMode);

        // The sign says what the key switches to, not where you are
        InputAction switchView = playerMap.FindAction("SwitchCamera");
        if (switchView != null) viewKey.text = switchView.GetBindingDisplayString(0);
        viewLabel.text = isTopDown ? "Operate mode" : "Construction mode";
        weatherSign.EnableInClassList("hidden", IsPanelOpen);
        viewSign.EnableInClassList("hidden", IsPanelOpen);   // the key is off while a panel is open

        bool hasXRay = buildingSystem.Blueprint == null || buildingSystem.Blueprint.IsEnabled;
        xrayLabel.text = hasXRay ? "Hide x-ray" : "Show x-ray";
        xrayLegend.EnableInClassList("hidden", !hasXRay);
        xraySign.EnableInClassList("hidden", IsPanelOpen);
    }

    private void OnDisable()
    {
        bool wasOpen = IsPanelOpen;
        CurrentMode = ConstructionMode.None;
        SelectedBuild = null;
        IsMenuOpen = IsBookOpen = false;
        if (wasOpen && playerInput != null && playerInput.isActiveAndEnabled) SetPlayerInput(true);
        if (buildingSystem)
        {
            buildingSystem.Paused = false;
            buildingSystem.StopAll();
        }
        foreach (InputAction key in enabledHere) key.Disable();
        enabledHere.Clear();
        Refresh();
    }

    private void OnDestroy()
    {
        panel.UnregisterUIReloadCallback(Bind);
        if (buildingSystem) buildingSystem.Finished -= Cancel;
    }
}
