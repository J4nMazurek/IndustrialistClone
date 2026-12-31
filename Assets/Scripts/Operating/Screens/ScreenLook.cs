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

    public Color32 Get(ReactorAlertLevel level) => level switch
    {
        ReactorAlertLevel.Danger => Danger,
        ReactorAlertLevel.Warning => Warning,
        _ => Text
    };
}
