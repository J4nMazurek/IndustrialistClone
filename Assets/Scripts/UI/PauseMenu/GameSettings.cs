using System;
using UnityEngine;

// What the player sets in the pause menu: sound and speed of the picture. Remembered between games.
// The size of the picture is in ScreenSettings.
[Serializable]
public class GameSettings
{
    private const string VolumeKey = "Volume";
    private const string VSyncKey = "VSync";
    private const string FrameRateKey = "FrameRate";
    private const string ShowsFPSKey = "ShowsFPS";

    [Tooltip("What a new player starts with.")]
    [SerializeField, Range(0f, 1f)] private float startVolume = 1f;
    [Tooltip("What a new player starts with.")]
    [SerializeField] private bool startsWithVSync;
    [Tooltip("The FPS limits to choose from, in the order of the menu. 0 = no limit.")]
    [SerializeField] private int[] frameRates = { 30, 60, 90, 120, 144, 165, 240, 0 };
    [Tooltip("What a new player starts with. One of the above.")]
    [SerializeField] private int startFrameRate;

    public float Volume { get; private set; }    // 0 to 1
    public bool HasVSync { get; private set; }   // decides the speed, so the limit doesn't count
    public int FrameRate { get; private set; }   // 0 = no limit
    public bool ShowsFPS { get; private set; }

    public void Load()
    {
        Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, startVolume));
        HasVSync = PlayerPrefs.GetInt(VSyncKey, startsWithVSync ? 1 : 0) != 0;
        FrameRate = PlayerPrefs.GetInt(FrameRateKey, startFrameRate);
        ShowsFPS = PlayerPrefs.GetInt(ShowsFPSKey, 0) != 0;
        Apply();
    }

    public void Save()
    {
        PlayerPrefs.SetFloat(VolumeKey, Volume);
        PlayerPrefs.SetInt(VSyncKey, HasVSync ? 1 : 0);
        PlayerPrefs.SetInt(FrameRateKey, FrameRate);
        PlayerPrefs.SetInt(ShowsFPSKey, ShowsFPS ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void SetVolume(float volume)
    {
        Volume = Mathf.Clamp01(volume);
        Apply();
    }

    public void SetVSync(bool isOn)
    {
        HasVSync = isOn;
        Apply();
    }

    public void SetShowsFPS(bool isOn) => ShowsFPS = isOn;

    public bool CanStepFrameRate(int direction) => TryGetFrameRate(direction, out _);

    public void StepFrameRate(int direction)
    {
        if (!TryGetFrameRate(direction, out int frameRate)) return;
        FrameRate = frameRate;
        Apply();
    }

    private bool TryGetFrameRate(int direction, out int frameRate)
    {
        // A limit that was taken off the list counts as one before the first
        int index = Array.IndexOf(frameRates, FrameRate) + direction;
        bool exists = index >= 0 && index < frameRates.Length;
        frameRate = exists ? frameRates[index] : 0;
        return exists;
    }

    private void Apply()
    {
        AudioListener.volume = Volume * Volume;   // halfway sounds about half as loud this way
        QualitySettings.vSyncCount = HasVSync ? 1 : 0;
        Application.targetFrameRate = FrameRate > 0 ? FrameRate : -1;
    }
}
