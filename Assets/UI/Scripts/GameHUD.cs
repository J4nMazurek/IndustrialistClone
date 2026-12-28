using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

public enum ConstructionMode { None, Build, Wiring, Piping, Delete }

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
    private VisualElement hud, toolbar, pipeBar, status, viewSign;
    private Button build, wiring, piping, delete, recipes, tier1, tier2, itemPipe, fluidPipe;
    private Label statusName, statusHint, viewKey, viewLabel;
    private HUDPanel menuPanel, bookPanel;
    private BuildMenuView menu;
    private RecipeBookView book;
    private InspectView inspect;

    private InputActionMap playerMap;
    private InputAction buildKey, pipeKey, deleteKey, recipeKey, cancelKey;
    private readonly System.Collections.Generic.List<InputAction> enabledHere = new();
    private int version = -1, lastChange = -1;
    private bool initialized;
    private bool wasTopDown;

    private void Awake()
    {
        panel = GetComponent<PanelRenderer>();
        panel.RegisterUIReloadCallback(Bind);
        playerMap = playerInput.actions.FindActionMap("Player", true);
    }

    private void Start()
    {
        InputActionAsset actions = playerInput.actions;
        buildKey = actions.FindAction("Construction/BuildMode");
        pipeKey = actions.FindAction("Construction/PipingMode");
        deleteKey = actions.FindAction("Construction/DeleteMode");
        recipeKey = actions.FindAction("UI/RecipeBook");
        cancelKey = actions.FindAction("UI/Cancel");
        if (buildKey == null || pipeKey == null || deleteKey == null || recipeKey == null || cancelKey == null)
        {
            Debug.LogError("Check the BuildMode, PipingMode, DeleteMode, RecipeBook and Cancel actions.", this);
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
        foreach (InputAction key in new[] { buildKey, pipeKey, deleteKey, recipeKey, cancelKey })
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
        viewSign = root.Q("view-sign");
        inspect = new InspectView(root.Q("inspect"));
        viewKey = root.Q<Label>("view-key");
        viewLabel = root.Q<Label>("view-label");

        build = BindButton("build-button", ToggleBuild);
        wiring = root.Q<Button>("wiring-button");
        wiring.SetEnabled(false);
        piping = BindButton("piping-button", TogglePiping);
        delete = BindButton("delete-button", ToggleDelete);
        recipes = BindButton("recipes-button", ToggleBook);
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
        inspect.Show(build, pipe);

        if (cancelKey.WasPressedThisFrame()) GoBack();
        else if (recipeKey.WasPressedThisFrame()) ToggleBook();
        else if (buildKey.WasPressedThisFrame()) ToggleBuild();
        else if (pipeKey.WasPressedThisFrame()) TogglePiping();
        else if (deleteKey.WasPressedThisFrame()) ToggleDelete();
        // Shortcuts for the pipe bar
        else if (CurrentMode == ConstructionMode.Piping && !IsPanelOpen && Keyboard.current != null)
        {
            if (Keyboard.current.tKey.wasPressedThisFrame) SetTier(PipeTier == 1 ? 2 : 1);
            if (Keyboard.current.fKey.wasPressedThisFrame)
                SetPipeKind(PipeKind == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item);
        }
    }

    private bool IsPointerOverHUD()
    {
        if (IsPanelOpen) return true;
        if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null || hud.panel == null) return false;
        Vector2 position = Mouse.current.position.ReadValue();
        position.y = Screen.height - position.y;   // panels count from the top
        position = RuntimePanelUtils.ScreenToPanel(hud.panel, position);
        // Not Pick(): that also finds the cards of the closed build menu
        return IsOverChild(toolbar, position) || IsOverChild(book.Pins, position) ||
            (CurrentMode == ConstructionMode.Piping && IsOverChild(pipeBar, position));
    }

    private static bool IsOverChild(VisualElement parent, Vector2 position)
    {
        foreach (VisualElement child in parent.Children())
            if (child.worldBound.Contains(position)) return true;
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

    private void TogglePiping() => Change(CurrentMode == ConstructionMode.Piping
        ? ConstructionMode.None : ConstructionMode.Piping, null, false);

    private void ToggleDelete() => Change(CurrentMode == ConstructionMode.Delete
        ? ConstructionMode.None : ConstructionMode.Delete, null, false);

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
            case ConstructionMode.Piping:
                buildingSystem.SetPipe(PipeKind, PipeTier);
                buildingSystem.StartPiping();
                break;
            case ConstructionMode.Delete:
                buildingSystem.StartDeleting();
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
        piping.EnableInClassList("selected", isPiping);
        delete.EnableInClassList("selected", CurrentMode == ConstructionMode.Delete);
        recipes.EnableInClassList("selected", IsBookOpen);

        pipeBar.EnableInClassList("shown", isPiping && !IsPanelOpen);
        tier1.EnableInClassList("selected", PipeTier == 1);
        tier2.EnableInClassList("selected", PipeTier == 2);
        itemPipe.EnableInClassList("selected", PipeKind == ResourceKind.Item);
        fluidPipe.EnableInClassList("selected", PipeKind == ResourceKind.Fluid);

        bool isDeleting = CurrentMode == ConstructionMode.Delete;
        statusName.text = SelectedBuild != null ? SelectedBuild.Title : isDeleting ? "Delete mode" : "";
        statusHint.text = isDeleting ? "Click what you want to remove" : "R to rotate";
        status.EnableInClassList("shown", statusName.text.Length > 0 && !IsPanelOpen);
        status.EnableInClassList("deleting", isDeleting);

        // The sign says what the key switches to, not where you are
        InputAction switchView = playerMap.FindAction("SwitchCamera");
        if (switchView != null) viewKey.text = switchView.GetBindingDisplayString(0);
        viewLabel.text = isTopDown ? "Operate mode" : "Construction mode";
        viewSign.EnableInClassList("hidden", IsPanelOpen);   // the key is off while a panel is open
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

    private void OnDestroy() => panel.UnregisterUIReloadCallback(Bind);
}
