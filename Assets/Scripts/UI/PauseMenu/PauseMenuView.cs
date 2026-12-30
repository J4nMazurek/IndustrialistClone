using System;
using UnityEngine;
using UnityEngine.UIElements;

// The pause menu: sound, picture, and leaving the game. Every change counts right away.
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
    private readonly VisualElement window, resolution, vSync, frameRate, showsFPS;
    private readonly Button quit;

    private bool hasNewVolume;   // since the last sample
    private bool isQuitAsked;

    public PauseMenuView(VisualElement root, GameSettings settings)
    {
        this.settings = settings;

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
        isQuitAsked = false;
        hasNewVolume = false;
        screen.Read();
        Refresh();
    }

    public void Close() => settings.Save();

    private void Change(Action change)
    {
        change();
        isQuitAsked = false;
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

    // Nothing is saved yet, so one wrong click may not cost a factory
    private void Quit()
    {
        if (!isQuitAsked)
        {
            isQuitAsked = true;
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

        quit.text = isQuitAsked ? "Quit without saving?" : "Quit game";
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
