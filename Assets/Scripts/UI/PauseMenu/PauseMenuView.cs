using System;
using UnityEngine;
using UnityEngine.UIElements;

// The pause menu: saving and loading, sound, picture, and leaving the game. Every change counts right away.
// Its rows are in GameHUD.uxml.
public class PauseMenuView
{
    private const float VolumeStep = 5f;   // percent

    public event Action ResumeWanted;
    public event Action SampleWanted;   // to hear how loud it is now

    private readonly GameSettings settings;
    private readonly ScreenSettings screen = new();

    private readonly Slider volume;
    private readonly Label volumeNumber;
    private readonly VisualElement window, resolution, vSync, frameRate, showsFPS, pays;
    private readonly Wallet wallet;
    private readonly Button quit, startNew;
    private readonly VisualElement mainPage, savesPage;
    private readonly Label title, factoryName;
    private readonly SaveGames saves;
    private readonly SavesView savesView;

    private bool hasNewVolume;   // since the last sample
    private bool isQuitAsked, isNewAsked;

    public PauseMenuView(VisualElement root, GameSettings settings, SaveGames saves, Wallet wallet)
    {
        this.settings = settings;
        this.saves = saves;
        this.wallet = wallet;

        volume = root.Q<Slider>("volume");
        volumeNumber = root.Q<Label>("volume-number");
        volume.focusable = false;
        volume.RegisterValueChangedCallback(evt => ChangeVolume(evt.newValue));
        volume.RegisterCallback<PointerCaptureOutEvent>(_ => PlaySample());

        window = BindChoice("window-choice", screen.SetFullscreen);
        resolution = BindStepper("resolution-choice", screen.Step);
        vSync = BindChoice("vsync-choice", settings.SetVSync);
        frameRate = BindStepper("fps-limit-choice", settings.StepFrameRate);
        showsFPS = BindChoice("show-fps-choice", settings.SetShowsFPS);
        pays = BindChoice("cost-choice", isPaying => wallet.IsFree = !isPaying);

        title = root.Q<Label>("pause-title");
        factoryName = root.Q<Label>("factory-name");
        mainPage = root.Q("pause-body");
        savesPage = root.Q("saves-body");
        savesView = new SavesView(savesPage, title, saves);
        savesView.Saved += () => ResumeWanted?.Invoke();
        root.Q<Button>("open-save-button").clicked += OpenToSave;
        root.Q<Button>("open-load-button").clicked += OpenToLoad;
        root.Q<Button>("saves-back-button").clicked += ShowMainPage;
        startNew = root.Q<Button>("new-button");
        startNew.clicked += StartNew;

        quit = root.Q<Button>("quit-button");
        quit.clicked += Quit;
        root.Q<Button>("resume-button").clicked += () => ResumeWanted?.Invoke();

        // Two buttons, of which the first one means yes
        VisualElement BindChoice(string name, Action<bool> choose)
        {
            VisualElement row = root.Q(name);
            row.Q<Button>(className: "yes").clicked += () => Change(() => choose(true));
            row.Q<Button>(className: "no").clicked += () => Change(() => choose(false));
            return row;
        }

        // A value with an arrow on both sides
        VisualElement BindStepper(string name, Action<int> step)
        {
            VisualElement row = root.Q(name);
            row.Q<Button>(className: "less").clicked += () => Change(() => step(-1));
            row.Q<Button>(className: "more").clicked += () => Change(() => step(1));
            return row;
        }
    }

    public void Open()
    {
        hasNewVolume = false;
        screen.Read();
        ShowMainPage();
    }

    public void OpenToSave()
    {
        savesView.OpenToSave();
        ShowPage();
    }

    public void OpenToLoad()
    {
        savesView.OpenToLoad();
        ShowPage();
    }

    // False if there is nothing to go back to
    public bool TryGoBack()
    {
        if (!savesView.IsOpen) return false;
        ShowMainPage();
        return true;
    }

    private void ShowMainPage()
    {
        isQuitAsked = isNewAsked = false;
        savesView.Close();
        title.text = "Paused";
        ShowPage();
        Refresh();
    }

    private void ShowPage()
    {
        mainPage.style.display = savesView.IsOpen ? DisplayStyle.None : DisplayStyle.Flex;
        savesPage.style.display = savesView.IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public void Close()
    {
        savesView.Close();
        settings.Save();
    }

    private void Change(Action change)
    {
        change();
        isQuitAsked = isNewAsked = false;
        Refresh();
    }

    private void ChangeVolume(float percent)
    {
        float newVolume = Mathf.Round(percent / VolumeStep) * VolumeStep / 100f;
        hasNewVolume |= !Mathf.Approximately(newVolume, settings.Volume);
        Change(() => settings.SetVolume(newVolume));
    }

    private void PlaySample()
    {
        if (hasNewVolume) SampleWanted?.Invoke();
        hasNewVolume = false;
    }

    // Both save automatically first, but one wrong click shouldn't throw anybody out
    private void StartNew()
    {
        if (isNewAsked)
        {
            saves.StartNew();
            return;
        }
        isNewAsked = true;
        isQuitAsked = false;
        Refresh();
    }

    private void Quit()
    {
        if (!isQuitAsked)
        {
            isQuitAsked = true;
            isNewAsked = false;
            Refresh();
            return;
        }

        settings.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Refresh()
    {
        volume.SetValueWithoutNotify(settings.Volume * 100f);
        volumeNumber.text = Mathf.RoundToInt(settings.Volume * 100f) + "%";

        ShowChoice(window, screen.IsFullscreen);
        window.SetEnabled(screen.CanChange);
        ShowStepper(resolution, screen.CanChange ? $"{screen.Size.x} × {screen.Size.y}" : "Only in a build",
            screen.CanChange, screen.CanStep);

        ShowChoice(vSync, settings.HasVSync);
        string limit = settings.FrameRate > 0 ? settings.FrameRate.ToString() : "No limit";
        ShowStepper(frameRate, settings.HasVSync ? "Set by V-sync" : limit,
            !settings.HasVSync, settings.CanStepFrameRate);
        ShowChoice(showsFPS, settings.ShowsFPS);
        ShowChoice(pays, !wallet.IsFree);

        factoryName.text = saves.FactoryName.Length > 0 ? saves.FactoryName : "Not saved yet";
        startNew.text = isNewAsked ? "Leave this one?" : "New";
        startNew.EnableInClassList("asked", isNewAsked);
        quit.text = isQuitAsked ? "Really quit?" : "Quit game";
        quit.EnableInClassList("asked", isQuitAsked);
    }

    private static void ShowChoice(VisualElement row, bool isYes)
    {
        row.Q(className: "yes").EnableInClassList("selected", isYes);
        row.Q(className: "no").EnableInClassList("selected", !isYes);
    }

    private static void ShowStepper(VisualElement row, string text, bool isEnabled, Func<int, bool> canStep)
    {
        row.Q<Label>(className: "value").text = text;
        row.SetEnabled(isEnabled);
        row.Q(className: "less").SetEnabled(canStep(-1));
        row.Q(className: "more").SetEnabled(canStep(1));
    }
}
