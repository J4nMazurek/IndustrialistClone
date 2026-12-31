using System;
using UnityEngine;

// The colours and sizes of everything in the x-ray view. On "X-ray view" in the Hierarchy.
[Serializable]
public class XRayLook
{
    [Header("Colours. The legend has its own copy in GameHUD.uss")]
    public Color32 InputColor = new(60, 145, 255, 255);
    public Color32 OutputColor = new(255, 140, 30, 255);
    [Tooltip("For wires and nodes that fit every colour.")]
    public Color32 PowerColor = new(255, 215, 50, 255);

    [Header("Colours of the nodes of poles, and of their wires")]
    public Color32 RedColor = new(255, 80, 70, 255);
    public Color32 BlueColor = new(70, 160, 255, 255);
    public Color32 WhiteColor = new(240, 240, 240, 255);
    [Tooltip("The ring around a node that carries all it can.")]
    public Color32 FullColor = new(255, 40, 20, 255);
    [Tooltip("For a power node that a wire can't go to, and for a port with something in front of it.")]
    public Color32 RefusedColor = new(255, 55, 50, 255);

    [Header("Colours of the pipes")]
    [Tooltip("Neighbouring networks get different ones. Only the first four are used.")]
    public Color32[] ItemPipeColors =
    {
        new(190, 125, 255, 255),
        new(255, 120, 215, 255),
        new(150, 140, 255, 255),
        new(225, 185, 255, 255)
    };
    public Color32[] FluidPipeColors =
    {
        new(40, 225, 200, 255),
        new(120, 245, 150, 255),
        new(120, 225, 250, 255),
        new(20, 180, 130, 255)
    };

    [Header("The symbols of valves, filters and other pipe fixtures")]
    public Color32 FixtureColor = new(235, 245, 255, 255);
    [Tooltip("Metres")]
    [Min(0.01f)] public float FixtureSize = 1.1f;

    [Header("Data cables")]
    public Color32 DataColor = new(180, 255, 60, 255);
    [Tooltip("Metres")]
    [Min(0.01f)] public float DataCable = 0.1f;

    [Header("Sizes in metres")]
    [Tooltip("Above the ground, for pipes and ports.")]
    [Min(0f)] public float PipeHeight = 0.5f;
    [Min(0.01f)] public float ArrowSize = 0.48f;
    [Min(0.01f)] public float WireArrowSize = 0.8f;
    [Tooltip("On the wire you are drawing or pointing at.")]
    [Min(0.01f)] public float GuideWireArrowSize = 1.1f;
    [Tooltip("Metres between two arrows on a wire.")]
    [Min(1f)] public float WireArrowSpacing = 6f;
    [Min(0.01f)] public float PortSize = 0.9f;
    [Tooltip("Guides are for buildings that aren't placed yet.")]
    [Min(0.01f)] public float GuidePortSize = 1.24f;
    [Min(0.01f)] public float PowerNodeSize = 0.84f;
    [Min(0.01f)] public float GuidePowerNodeSize = 1.1f;
    [Min(0.01f)] public float LitPowerNodeSize = 1.2f;

    [Header("The icons at the ports of machines")]
    [Tooltip("Metres")]
    [Min(0.01f)] public float PortPictureSize = 0.94f;
    [Tooltip("Seconds for each one, while a machine with several recipes hasn't picked one yet.")]
    [Min(0.1f)] public float PortPictureTime = 1.2f;

    [Header("Thickness in metres")]
    [Min(0.01f)] public float NormalWire = 0.16f;
    [Min(0.01f)] public float HighVoltageWire = 0.24f;

    [Header("Glow, 0 to 1")]
    [Range(0f, 1f)] public float JoinedPortGlow = 0.15f;
    [Range(0f, 1f)] public float LoosePortGlow = 0.5f;
    [Range(0f, 1f)] public float GuidePortGlow = 0.9f;

    public Color32 GetPipeColor(ResourceKind kind, int tint)
    {
        Color32[] colors = kind == ResourceKind.Item ? ItemPipeColors : FluidPipeColors;
        return colors[tint % colors.Length];
    }

    public Color32 GetPowerColor(NodeColor color) => color switch
    {
        NodeColor.Red => RedColor,
        NodeColor.Blue => BlueColor,
        NodeColor.White => WhiteColor,
        _ => PowerColor
    };

    // Goes up whenever it is time for the next picture
    public int PictureTurn => (int)(Time.unscaledTime / PortPictureTime);

    public float GetWireThickness(Voltage voltage) => voltage == Voltage.High ? HighVoltageWire : NormalWire;
}
