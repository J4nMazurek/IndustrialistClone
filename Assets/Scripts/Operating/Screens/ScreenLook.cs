using System;
using UnityEngine;

// The colours of all screens on the machines. On "Screens", below "Operating".
[Serializable]
public class ScreenLook
{
    public Color32 Background = new(4, 5, 8, 255);
    [Tooltip("The bar with the name on it.")]
    public Color32 Header = new(196, 92, 18, 255);
    public Color32 HeaderText = new(255, 224, 120, 255);
    [Tooltip("What something is.")]
    public Color32 Text = new(255, 205, 60, 255);
    [Tooltip("How much it is.")]
    public Color32 Value = new(70, 180, 255, 255);
    public Color32 Bright = new(245, 245, 235, 255);
    public Color32 Dim = new(92, 88, 78, 255);
    [Tooltip("The lines of graphs, and between two parts of a screen.")]
    public Color32 Lines = new(122, 62, 16, 255);
    public Color32 Good = new(80, 230, 120, 255);
    public Color32 Warning = new(255, 150, 30, 255);
    public Color32 Danger = new(255, 50, 40, 255);

    [Header("The bunker of the Launch Complex")]
    public Color32 Night = new(5, 13, 44, 255);
    public Color32 NightLines = new(24, 52, 116, 255);
    [Tooltip("The bar with the name on it.")]
    public Color32 SkyDark = new(18, 66, 158, 255);
    public Color32 Sky = new(112, 178, 255, 255);

    [Header("The paper of a recorder")]
    public Color32 Paper = new(150, 142, 118, 255);
    public Color32 PaperLines = new(120, 126, 108, 255);
    public Color32 PaperText = new(40, 40, 38, 255);
    public Color32 Ink = new(150, 14, 10, 255);

    private ScreenLook nightLook;

    // The same with the colours of the bunker
    public ScreenLook ForNight
    {
        get
        {
            if (nightLook != null) return nightLook;
            nightLook = (ScreenLook)MemberwiseClone();
            (nightLook.Background, nightLook.Header, nightLook.HeaderText) = (Night, SkyDark, Bright);
            (nightLook.Text, nightLook.Value, nightLook.Lines) = (Sky, Bright, NightLines);
            return nightLook;
        }
    }

    public Color32 Get(AlertLevel level) => level switch
    {
        AlertLevel.Danger => Danger,
        AlertLevel.Warning => Warning,
        _ => Text
    };
}
