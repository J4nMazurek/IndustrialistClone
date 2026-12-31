using System;
using System.Collections.Generic;
using UnityEngine;

// All parts of one building that do something in operate mode. It only looks at the Build and its ControlBoard,
// and only moves while the player is close enough to see it.
public class OperatedModel
{
    private struct MovedPart
    {
        public PartMover Mover;
        public Func<float> Get;
    }

    private struct LampPart
    {
        public Renderer Renderer;
        public Func<ControlBoard.Lamp> Get;
        public LampColor Shown;
    }

    private struct GlowPart
    {
        public Material Material;    // its own copy
        public Color Color;          // at full strength
        public Func<float> Get;
    }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private readonly List<ControlPart> controls = new();
    private readonly List<MovedPart> moved = new();
    private readonly List<MovedPart> turning = new();
    private readonly List<PartMover> doors = new();
    private readonly List<LampPart> lamps = new();
    private readonly List<GlowPart> glows = new();

    public Build Build { get; }
    public Transform Model { get; }
    public ModelParts Parts { get; }
    public IReadOnlyList<ControlPart> Controls => controls;

    public OperatedModel(Build build, ModelParts parts)
    {
        Build = build;
        Parts = parts;
        Model = parts.transform;
        foreach (ModelPart part in parts.Parts)
            if (part.Part != null) Add(part);
    }

    private void Add(ModelPart part)
    {
        ControlBoard board = Build.Board;
        switch (part.Kind)
        {
            case PartKind.Lamp:
                if (part.Part.TryGetComponent(out Renderer lamp) && board.TryGetLamp(part.Name, out Func<ControlBoard.Lamp> color))
                    lamps.Add(new LampPart { Renderer = lamp, Get = color, Shown = (LampColor)(-1) });
                break;
            case PartKind.Glow:
                if (!part.Part.TryGetComponent(out Renderer glow) || !TryGetReading(part, out Func<float> strength)) break;
                if (part.IsBar)
                {
                    moved.Add(new MovedPart { Mover = new PartMover(part, Model), Get = strength });
                    break;
                }
                Material material = glow.material;
                glows.Add(new GlowPart { Material = material, Color = material.GetColor(EmissionId), Get = strength });
                break;
            case PartKind.Door:
                doors.Add(new PartMover(part, Model));
                break;
            case PartKind.Spin:
                if (TryGetReading(part, out Func<float> speed)) turning.Add(new MovedPart { Mover = new PartMover(part, Model), Get = speed });
                break;
            case PartKind.Needle:
            case PartKind.Move:
                if (TryGetReading(part, out Func<float> value)) moved.Add(new MovedPart { Mover = new PartMover(part, Model), Get = value });
                break;
            case PartKind.Manual:
                AddManual(part);
                break;
            default:
                if (part.IsControl && TryGetControl(part, out ControlBoard.Control control))
                    controls.Add(new ControlPart(Build, Model, part, control));
                break;
        }
    }

    // ControlHand picks it up instead of setting its value
    private void AddManual(ModelPart part)
    {
        ManualDefinition manual = Array.Find(Build.Definition.Manuals, one => one != null && one.Part == part.Name);
        if (manual == null) return;
        ControlBoard.Control control = new() { Label = manual.Title, Get = () => 0f, GetText = () => manual.Number };
        controls.Add(new ControlPart(Build, Model, part, control, manual));
    }

    private bool TryGetReading(ModelPart part, out Func<float> get)
    {
        get = null;
        ControlBoard board = Build.Board;
        return board.TryGetReading(part.Name, out get);
    }

    // The power switch works on every machine
    private bool TryGetControl(ModelPart part, out ControlBoard.Control control)
    {
        ControlBoard board = Build.Board;
        if (board.TryGetControl(part.FullName, out control)) return true;
        if (part.FullName != "Switch_Power") return board.TryGetControl(part.Name, out control);
        if (!board.TryGetSignal(BuildSignals.On, out Signal signal)) return false;

        control = new ControlBoard.Control
        {
            Label = Build.Definition.Title, Kind = SignalKind.Switch, Most = 1f, Signal = signal,
            Get = () => signal.Value, Set = value => signal.Set(value, SetBy.Hand), GetText = () => signal.Text
        };
        return true;
    }

    public void Update(OperatingSettings settings, Vector3 player, float deltaTime)
    {
        foreach (ControlPart control in controls) control.Update(settings.HandleSpeed, deltaTime);
        foreach (MovedPart part in moved) part.Mover.MoveTo(part.Get(), settings.GaugeSpeed, deltaTime);
        foreach (MovedPart part in turning) part.Mover.Turn(part.Get() * settings.TurnSpeed * 360f * deltaTime);
        MoveDoors(settings, player, deltaTime);
        ShowLamps(settings);
        foreach (GlowPart glow in glows) glow.Material.SetColor(EmissionId, glow.Color * glow.Get());
    }

    private void MoveDoors(OperatingSettings settings, Vector3 player, float deltaTime)
    {
        foreach (PartMover door in doors)
        {
            Vector3 middle = door.Part.position;
            bool isNear = Mathf.Abs(player.y - middle.y) < 2f &&
                Vector2.Distance(new Vector2(player.x, player.z), new Vector2(middle.x, middle.z)) < settings.DoorDistance;
            door.MoveTo(isNear ? 1f : 0f, settings.DoorSpeed, deltaTime);
        }
    }

    private void ShowLamps(OperatingSettings settings)
    {
        bool isBlinkOn = Mathf.Repeat(Time.time * settings.BlinksPerSecond, 1f) < 0.5f;
        for (int i = 0; i < lamps.Count; i++)
        {
            LampPart lamp = lamps[i];
            ControlBoard.Lamp wanted = lamp.Get();
            LampColor color = wanted.IsBlinking && !isBlinkOn ? LampColor.Off : wanted.Color;
            if (color == lamp.Shown) continue;
            lamp.Renderer.sharedMaterial = settings.GetLampMaterial(color);
            lamp.Shown = color;
            lamps[i] = lamp;
        }
    }

    public void Destroy()
    {
        foreach (GlowPart glow in glows) UnityEngine.Object.Destroy(glow.Material);
    }
}
