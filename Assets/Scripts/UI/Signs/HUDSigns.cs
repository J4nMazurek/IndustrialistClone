using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The toolbar, the pipe choice and the signs along the edges of the screen.
// The two with more to them have their own class: StatusSign and InspectView.
public class HUDSigns
{
    private readonly VisualElement toolbar;
    private readonly Button build, wire, pipe, delete, copy, data, recipes;

    private readonly VisualElement pipeBar;
    private readonly Button tier1, tier2, itemPipe, fluidPipe;

    private readonly VisualElement undoSigns;
    private readonly Button undo, redo;
    private bool showsUndo, showsRedo;

    private readonly VisualElement viewSign;
    private readonly Label viewKey, viewLabel;
    private readonly InputAction switchView;

    private readonly VisualElement xraySign, xrayLegend;
    private readonly Label xrayLabel;

    private readonly VisualElement weatherSign;
    private readonly Label weatherName, weatherTime;
    private readonly VisualElement moneySign;   // what is on it is up to MoneySign
    private string shownWeather;
    private int? shownMinutes = -1;   // since midnight, null = there is no clock, -1 = nothing shown yet

    public HUDSigns(VisualElement root, InputAction switchView)
    {
        this.switchView = switchView;

        toolbar = root.Q("toolbar");
        build = root.Q<Button>("build-button");
        wire = root.Q<Button>("wiring-button");
        pipe = root.Q<Button>("piping-button");
        delete = root.Q<Button>("delete-button");
        copy = root.Q<Button>("copy-button");
        data = root.Q<Button>("data-button");
        recipes = root.Q<Button>("recipes-button");

        pipeBar = root.Q("pipe-bar");
        tier1 = root.Q<Button>("tier1-button");
        tier2 = root.Q<Button>("tier2-button");
        itemPipe = root.Q<Button>("item-pipe-button");
        fluidPipe = root.Q<Button>("fluid-pipe-button");

        undoSigns = root.Q("undo-signs");
        undo = root.Q<Button>("undo-sign");
        redo = root.Q<Button>("redo-sign");

        viewSign = root.Q("view-sign");
        viewKey = root.Q<Label>("view-key");
        viewLabel = root.Q<Label>("view-label");

        xraySign = root.Q("xray-sign");
        xrayLabel = root.Q<Label>("xray-label");
        xrayLegend = root.Q("xray-legend");

        weatherSign = root.Q("weather-sign");
        moneySign = root.Q("money-sign");
        weatherName = root.Q<Label>("weather-name");
        weatherTime = root.Q<Label>("weather-time");
    }

    public bool IsOutOfDate(ConstructionTools tools) => showsUndo != tools.CanUndo || showsRedo != tools.CanRedo;

    public void Refresh(GameHUD hud, ConstructionTools tools)
    {
        ConstructionMode mode = hud.CurrentMode;
        build.EnableInClassList("selected", mode == ConstructionMode.Build && !hud.IsBookOpen);
        wire.EnableInClassList("selected", mode == ConstructionMode.Wiring);
        pipe.EnableInClassList("selected", mode == ConstructionMode.Piping);
        delete.EnableInClassList("selected", mode == ConstructionMode.Delete);
        copy.EnableInClassList("selected", GameHUD.IsCopyMode(mode));
        data.EnableInClassList("selected", mode == ConstructionMode.Data);
        recipes.EnableInClassList("selected", hud.IsBookOpen);

        pipeBar.EnableInClassList("shown", hud.UsesPipeChoice && !hud.IsPanelOpen);
        tier1.EnableInClassList("selected", hud.PipeTier == 1);
        tier2.EnableInClassList("selected", hud.PipeTier == 2);
        itemPipe.EnableInClassList("selected", hud.PipeKind == ResourceKind.Item);
        fluidPipe.EnableInClassList("selected", hud.PipeKind == ResourceKind.Fluid);

        showsUndo = tools.CanUndo;
        showsRedo = tools.CanRedo;
        undo.EnableInClassList("hidden", !showsUndo);
        redo.EnableInClassList("hidden", !showsRedo);
        // Null leaves it to the style sheet, which also hides them in first person
        undoSigns.style.display = hud.IsPanelOpen ? DisplayStyle.None : StyleKeyword.Null;

        // The sign says what the key switches to, not where you are
        if (switchView != null) viewKey.text = switchView.GetBindingDisplayString(0);
        viewLabel.text = CameraController.IsTopDown ? "Operate mode" : "Construction mode";
        viewSign.EnableInClassList("hidden", hud.IsPanelOpen);   // the key is off while a panel is open

        xrayLabel.text = tools.XRay.IsEnabled ? "Hide x-ray" : "Show x-ray";
        xrayLegend.EnableInClassList("hidden", !tools.XRay.IsEnabled);
        xraySign.EnableInClassList("hidden", hud.IsPanelOpen);

        weatherSign.EnableInClassList("hidden", hud.IsPanelOpen);
        moneySign.EnableInClassList("hidden", hud.IsPanelOpen);
    }

    // Called every frame, but the time goes in steps so there is only a new text now and then
    public void ShowWeather(Weather weather, int minutesPerStep)
    {
        string title = weather.Title;
        if (title != shownWeather) weatherName.text = shownWeather = title;

        // It is always noon without a clock
        int? minutes = weather.Clock.IsRunning
            ? (int)(weather.Clock.Hour * (60f / minutesPerStep)) * minutesPerStep
            : null;
        if (minutes == shownMinutes) return;
        shownMinutes = minutes;
        weatherTime.style.display = minutes == null ? DisplayStyle.None : DisplayStyle.Flex;
        weatherTime.text = $"{minutes / 60:00}:{minutes % 60:00}";
    }

    public bool IsUnder(Vector2 position, bool showsPipeBar) =>
        HUDParts.IsOverChild(toolbar, position) ||
        (showsPipeBar && HUDParts.IsOverChild(pipeBar, position)) ||
        (CameraController.IsTopDown &&
            (xraySign.worldBound.Contains(position) || HUDParts.IsOverChild(undoSigns, position)));
}
