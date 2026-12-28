using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

public enum ConstructionMode { None, Build, Wiring, Piping, Delete }

[RequireComponent(typeof(PanelRenderer))]
public class GameHUD : MonoBehaviour
{
    public enum Category {Power, Factory, Extractor, Pipe }
    [System.Serializable]
    public struct BuildingEntry
    {
        public BuildDefinition definition;
        public Category category;
        public Sprite icon;
    }

    [SerializeField] private BuildingSystemController buildingSystem;
    [SerializeField] private PlayerInput playerInput;
    [Tooltip("Optional imported TTF or OTF to override the runtime theme font.")]
    [SerializeField] private Font hudFont;
    [Tooltip("Existing buildings default to Factory unless listed in Entries.")]
    public BuildDefinition[] definitions;
    [SerializeField] private BuildingEntry[] entries;

    public ConstructionMode CurrentMode { get; private set; }
    public BuildDefinition SelectedBuild { get; private set; }
    public bool IsMenuOpen { get; private set; }
    public int PipeTier { get; private set; } = 1;
    public ResourceKind PipeKind { get; private set; } = ResourceKind.Item;
    public bool CanUseWorld => isActiveAndEnabled && !IsMenuOpen &&
        Time.frameCount > lastChange && (CurrentMode == ConstructionMode.Delete ||
        (CurrentMode == ConstructionMode.Build && SelectedBuild != null));

    private PanelRenderer panel;
    private VisualElement hud, menu, grid, pipeBar;
    private Button build, piping, delete, close, tier1, tier2, itemPipe, fluidPipe;
    private Label status, count;
    private ScrollView scroll;
    private readonly Button[] tabs = new Button[3];
    private readonly System.Collections.Generic.List<BuildingEntry> items = new();
    private InputActionMap playerMap;
    private InputAction buildKey, pipeKey, deleteKey, cancelKey, look;
    private bool ownBuild, ownPipe, ownDelete, ownCancel, restoreLook, oldVisible;
    private CursorLockMode oldLock;
    private int version = -1, columns = 4, lastChange = -1;
    private Category category = Category.Factory;
    private bool initialized;
    private IVisualElementScheduledItem hideMenuTask;


    private void Awake()
    {
        panel = GetComponent<PanelRenderer>();
        panel.RegisterUIReloadCallback(Bind);
        playerMap = playerInput.actions.FindActionMap("Player", true);
    }

    private void Start()
    {
        if (playerInput == null || playerInput.actions == null)
        {
            Debug.LogError("GameHUD needs a PlayerInput with an actions asset.", this);
            enabled = false;
            return;
        }
        var actions = playerInput.actions;
        buildKey = actions.FindAction("UI/BuildMode") ?? actions.FindAction("Construction/BuildMode");
        pipeKey = actions.FindAction("UI/PipingMode") ?? actions.FindAction("Construction/PipingMode");
        deleteKey = actions.FindAction("UI/DeleteMode") ?? actions.FindAction("Construction/DeleteMode");
        cancelKey = actions.FindAction("Construction/Cancel") ?? actions.FindAction("UI/Cancel");
        look = actions.FindAction("Player/Look");
        if (buildKey == null || pipeKey == null || deleteKey == null || cancelKey == null || look == null)
        {
            Debug.LogError("Check BuildMode, PipingMode, DeleteMode, Cancel and Player/Look actions.", this);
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
        ownBuild = !buildKey.enabled;
        ownPipe = !pipeKey.enabled;
        ownDelete = !deleteKey.enabled;
        ownCancel = !cancelKey.enabled;
        buildKey.Enable();
        pipeKey.Enable();
        deleteKey.Enable();
        cancelKey.Enable();
    }

    private void Bind(PanelRenderer sender, VisualElement root, int currentVersion)
    {
        if (version == currentVersion) return;
        Unbind();
        version = currentVersion;
        hud = root.Q("hud");
        menu = root.Q("build-menu");
        grid = root.Q("build-container");
        scroll = root.Q<ScrollView>("build-scroll");
        status = root.Q<Label>("status");
        count = root.Q<Label>("count");
        build = root.Q<Button>("build-button");
        delete = root.Q<Button>("delete-button");
        close = root.Q<Button>("close-button");
        root.Q<Button>("wiring-button").SetEnabled(false);
        piping = root.Q<Button>("piping-button");
        pipeBar = root.Q("pipe-bar");
        tier1 = root.Q<Button>("tier1-button");
        tier2 = root.Q<Button>("tier2-button");
        itemPipe = root.Q<Button>("item-pipe-button");
        fluidPipe = root.Q<Button>("fluid-pipe-button");
        tabs[0] = root.Q<Button>("power-tab");
        tabs[1] = root.Q<Button>("factory-tab");
        tabs[2] = root.Q<Button>("extractor-tab");
        tabs[0].clicked += Power;
        tabs[1].clicked += Factory;
        tabs[2].clicked += Extractor;
        build.clicked += ToggleBuild;
        piping.clicked += TogglePiping;
        tier1.clicked += UseTier1;
        tier2.clicked += UseTier2;
        itemPipe.clicked += UseItemPipe;
        fluidPipe.clicked += UseFluidPipe;
        delete.clicked += ToggleDelete;
        close.clicked += Cancel;
        hud.Query<Button>().ForEach(button => { button.focusable = false; });
        scroll.focusable = false;
        ApplyFont(hud);
        hud.RegisterCallback<GeometryChangedEvent>(ResizeHUD);
        grid.RegisterCallback<GeometryChangedEvent>(ResizeGrid);
        RefreshBuildings();
        Refresh();
    }

    private void ApplyFont(VisualElement parent)
    {
        if (hudFont == null) return;
        var font = FontDefinition.FromFont(hudFont);
        parent.Query<TextElement>().ForEach(text => {
            text.style.unityFontDefinition = new StyleFontDefinition(font);
        });
    }

    private void AnimateMenu(bool open)
    {
        bool wasOpen = menu.ClassListContains("menu-open");

        menu.SetEnabled(open);

        if (wasOpen == open)
            return;

        hideMenuTask?.Pause();

        if (open)
        {
            menu.style.visibility = Visibility.Visible;
            menu.AddToClassList("menu-open");
        }
        else
        {
            menu.RemoveFromClassList("menu-open");

            VisualElement closingMenu = menu;

            hideMenuTask = closingMenu.schedule.Execute(() =>
            {
                closingMenu.style.visibility = Visibility.Hidden;
            }).StartingIn(200);
        }
    }

    private void ResizeHUD(GeometryChangedEvent evt)
    {
        hud.EnableInClassList("compact", evt.newRect.width < 720f);
    }

    private void ResizeGrid(GeometryChangedEvent evt)
    {
        if (evt.newRect.width <= 0f) return;
        int n = Mathf.Max(1, Mathf.FloorToInt(evt.newRect.width / 152f));
        if (columns == n) return;
        columns = n;
        foreach (var child in grid.Children())
            if (child.ClassListContains("cell"))
                child.style.width = Length.Percent(100f / columns);
    }

    public void RefreshBuildings()
    {
        if (grid == null) return;
        items.Clear();
        if (entries != null)
            foreach (var entry in entries) AddUnique(entry);
        if (definitions != null)
            foreach (var def in definitions)
                AddUnique(new BuildingEntry { definition = def, category = Category.Factory });
        if (items.Count > 0 && !items.Exists(e => e.category == category))
            category = items[0].category;
        ShowCategory(category);
    }

    private void AddUnique(BuildingEntry entry)
    {
        if (entry.definition == null) return;
        foreach (var existing in items)
            if (existing.definition == entry.definition) return;
        items.Add(entry);
    }

    private void Power() => ShowCategory(Category.Power);
    private void Factory() => ShowCategory(Category.Factory);
    private void Extractor() => ShowCategory(Category.Extractor);

    private void ShowCategory(Category next)
    {
        category = next;
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].EnableInClassList("selected", i == (int)next);
        grid.Clear();
        scroll.scrollOffset = Vector2.zero;
        int total = 0;
        foreach (var item in items)
        {
            if (item.category != next || item.definition == null) continue;
            var def = item.definition;
            var cell = new VisualElement();
            cell.AddToClassList("cell");
            cell.style.width = Length.Percent(100f / columns);
            var card = new Button(() => Select(def)) { tooltip = Title(def) };
            card.AddToClassList("build-option");
            if (item.icon != null)
            {
                var image = new Image { sprite = item.icon, scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore };
                image.AddToClassList("build-icon");
                card.Add(image);
            }
            var label = new Label(Title(def)) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("build-name");
            card.Add(label);
            cell.Add(card);
            card.focusable = false;
            ApplyFont(cell);
            grid.Add(cell);
            total++;
        }
        count.text = total == 1 ? "1 building" : total + " buildings";
        if (total == 0)
        {
            var empty = new Label("No buildings available in this category.");
            empty.AddToClassList("empty");
            grid.Add(empty);
            ApplyFont(grid);
        }
    }

    private static string Title(BuildDefinition def) =>
        string.IsNullOrWhiteSpace(def.DisplayName) ? def.name : def.DisplayName;

    private void Update()
    {
        if (!initialized || hud == null) return;
        buildingSystem.PointerOverHUD = IsPointerOverHUD();
        if (cancelKey.WasPressedThisFrame()) Cancel();
        else if (buildKey.WasPressedThisFrame()) ToggleBuild();
        else if (pipeKey.WasPressedThisFrame()) TogglePiping();
        else if (deleteKey.WasPressedThisFrame()) ToggleDelete();
        // The cursor is locked in first person, so the pipe bar needs keys too.
        else if (CurrentMode == ConstructionMode.Piping && Keyboard.current != null)
        {
            if (Keyboard.current.tKey.wasPressedThisFrame) SetTier(PipeTier == 1 ? 2 : 1);
            if (Keyboard.current.fKey.wasPressedThisFrame)
                SetPipeKind(PipeKind == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item);
        }
    }

    private bool IsPointerOverHUD()
    {
        if (Cursor.lockState == CursorLockMode.Locked || Mouse.current == null || hud.panel == null) return false;
        Vector2 position = Mouse.current.position.ReadValue();
        position.y = Screen.height - position.y;   // panels count from the top
        position = RuntimePanelUtils.ScreenToPanel(hud.panel, position);
        // Not Pick(): that also finds the cards of the closed build menu
        return IsMenuOpen || build.parent.worldBound.Contains(position) ||
            (CurrentMode == ConstructionMode.Piping && pipeBar.worldBound.Contains(position));
    }

    private void ToggleBuild()
    {
        if (IsMenuOpen) Cancel();
        else Change(ConstructionMode.Build, null, true);
    }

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
    
    private void TogglePiping() => Change(CurrentMode == ConstructionMode.Piping
        ? ConstructionMode.None : ConstructionMode.Piping, null, false);
    private void UseTier1() => SetTier(1);
    private void UseTier2() => SetTier(2);

    private void SetTier(int tier)
    {
        PipeTier = tier;
        buildingSystem.SetPipe(PipeKind, PipeTier);
        Refresh();
    }

    private void UseItemPipe() => SetPipeKind(ResourceKind.Item);
    private void UseFluidPipe() => SetPipeKind(ResourceKind.Fluid);

    private void SetPipeKind(ResourceKind kind)
    {
        PipeKind = kind;
        buildingSystem.SetPipe(PipeKind, PipeTier);
        Refresh();
    }

    private void ToggleDelete() => Change(CurrentMode == ConstructionMode.Delete
        ? ConstructionMode.None : ConstructionMode.Delete, null, false);
    private void Cancel() => Change(ConstructionMode.None, null, false);
    private void Select(BuildDefinition def)
    {
       Change(ConstructionMode.Build, def, false);
    } 

    private void Change(ConstructionMode mode, BuildDefinition def, bool open)
    {
        if (!initialized || !isActiveAndEnabled) return;
        CurrentMode = mode;
        SelectedBuild = def;
        lastChange = Time.frameCount;
        if (open && !IsMenuOpen)
        {
            oldLock = Cursor.lockState;
            oldVisible = Cursor.visible;
            restoreLook = look.enabled;
            look.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            IsMenuOpen = true;
        }
        else if (!open) ReleaseMenu();
        SetPlayerInput(!IsMenuOpen);
        Refresh();

        switch (mode)
        {
            case ConstructionMode.Build:
            if(def != null) buildingSystem.StartBuildPreview(def);
            else buildingSystem.StopAll();   // the menu is open, so clicks belong to it
            break;
            case ConstructionMode.Piping:
            buildingSystem.SetPipe(PipeKind, PipeTier);
            buildingSystem.StartPiping();
            break;
            case ConstructionMode.Wiring:

            break;
            case ConstructionMode.Delete:
            buildingSystem.StartDeleting();
            break;
            default:
            buildingSystem.StopAll();
            break;
        }
    }

    private void ReleaseMenu()
    {
        if (!IsMenuOpen) return;
        IsMenuOpen = false;
        if (restoreLook && playerInput != null && playerInput.isActiveAndEnabled &&
            look.actionMap.enabled) look.Enable();
        Cursor.lockState = oldLock;
        Cursor.visible = oldVisible;
    }

    private void Refresh()
    {
        if (hud == null) return;
        hud.style.display = isActiveAndEnabled && initialized ? DisplayStyle.Flex : DisplayStyle.None;
        AnimateMenu(IsMenuOpen);
        build.EnableInClassList("selected", CurrentMode == ConstructionMode.Build);
        delete.EnableInClassList("selected", CurrentMode == ConstructionMode.Delete);
        bool isPiping = CurrentMode == ConstructionMode.Piping;
        piping.EnableInClassList("selected", isPiping);
        pipeBar.EnableInClassList("open", isPiping);
        tier1.EnableInClassList("selected", PipeTier == 1);
        tier2.EnableInClassList("selected", PipeTier == 2);
        itemPipe.EnableInClassList("selected", PipeKind == ResourceKind.Item);
        fluidPipe.EnableInClassList("selected", PipeKind == ResourceKind.Fluid);
        status.text = SelectedBuild != null ? Title(SelectedBuild) :
            CurrentMode == ConstructionMode.Delete ? "Delete mode" : "";
        status.style.display = status.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        // A locked FPS cursor uses shortcuts. Avoid accidental UI submits during play.

        if (!IsMenuOpen) { build.Blur(); piping.Blur(); delete.Blur(); }
    }

    private void OnDisable()
    {
        ReleaseMenu();
        if (buildingSystem) buildingSystem.StopAll();
        if (ownBuild) buildKey.Disable();
        if (ownPipe) pipeKey.Disable();
        if (ownDelete) deleteKey.Disable();
        if (ownCancel) cancelKey.Disable();
        CurrentMode = ConstructionMode.None;
        SelectedBuild = null;
        Refresh();
    }

    private void Unbind()
    {
        if (hud == null) return;
        build.clicked -= ToggleBuild;
        piping.clicked -= TogglePiping;
        tier1.clicked -= UseTier1;
        tier2.clicked -= UseTier2;
        itemPipe.clicked -= UseItemPipe;
        fluidPipe.clicked -= UseFluidPipe;
        delete.clicked -= ToggleDelete;
        close.clicked -= Cancel;
        tabs[0].clicked -= Power;
        tabs[1].clicked -= Factory;
        tabs[2].clicked -= Extractor;
        hud.UnregisterCallback<GeometryChangedEvent>(ResizeHUD);
        grid.UnregisterCallback<GeometryChangedEvent>(ResizeGrid);
        grid.Clear();
    }

    private void OnDestroy()
    {
        panel.UnregisterUIReloadCallback(Bind);
        Unbind();
    }
}
