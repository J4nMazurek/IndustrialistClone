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
        public Color32 ShownMix;
        public Material Own;   // only for a lamp of any colour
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
    private readonly List<FlamePart> flames = new();
    private readonly List<MovedPart> placed = new();   // turned to a place, like the hands of a clock

    public Build Build { get; }
    public Transform Model { get; }
    public ModelParts Parts { get; }
    public RoomViews Views { get; }   // or null
    public IReadOnlyList<ControlPart> Controls => controls;
    public bool AreDoorsShut => doors.TrueForAll(door => door.Shown == 0f);

    public OperatedModel(Build build, ModelParts parts)
    {
        Build = build;
        Parts = parts;
        Model = parts.transform;
        if (parts.TryGetComponent(out RoomViews views)) Views = views;
        PutButtonsOnSticks();
        foreach (ModelPart part in parts.Parts)
            if (part.Part != null) Add(part);
        AddSeat();
    }

    private void AddSeat()
    {
        SeatPlace seat = Build.Definition.Seat;
        if (!seat.IsSet) return;
        Transform part = Array.Find(Model.GetComponentsInChildren<Transform>(), one => one.name == seat.Part);
        if (part == null)
        {
            Debug.LogWarning($"{Build.Definition.name} has no seat {seat.Part}.");
            return;
        }
        ModelPart info = new() { Name = "Driver", Kind = PartKind.Seat, Part = part, Reach = Vector2.one * 0.4f };
        controls.Add(new ControlPart(Build, Model, info, new ControlBoard.Control { Label = seat.Label, Get = () => 0f, GetText = () => "" }));
    }

    public StickMotion FindStick(string name) => controls.Find(one => one.Stick != null && one.Info.Name == name)?.Stick;

    private void AddStick(ModelPart part)
    {
        if (!StickMotion.TryGetControl(Build.Board, part.Name, out ControlBoard.Control control)) return;
        StickMotion stick = new(part, Model, Build.Board);
        controls.Add(new ControlPart(Build, Model, part, control, null, stick));
    }

    // The buttons on the top of a stick lean along. This goes first, because a part moves in the space of its parent.
    private void PutButtonsOnSticks()
    {
        foreach (ModelPart stick in Parts.Parts)
        {
            if (stick.Kind != PartKind.Stick || stick.Part == null) continue;
            Vector3 top = Model.TransformPoint(stick.Tip);
            foreach (ModelPart button in Parts.Parts)
                if (button.Kind == PartKind.Button && button.Part != null && Vector3.Distance(button.Part.position, top) < 0.04f)
                    button.Part.SetParent(stick.Part, true);
        }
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
            // One with a colour of its own is a lamp
            case PartKind.Glow when part.Part.TryGetComponent(out Renderer strip) && board.TryGetLamp(part.FullName, out Func<ControlBoard.Lamp> stripColor):
                lamps.Add(new LampPart { Renderer = strip, Get = stripColor, Shown = (LampColor)(-1) });
                break;
            case PartKind.Glow:
                if (!part.Part.TryGetComponent(out Renderer glow) || !TryGetReading(part, out Func<float> strength)) break;
                if (FlamePart.Create(glow, part.Name, board) is { } flame)
                {
                    flames.Add(flame);
                    break;
                }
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
                if (board != null && board.TryGetReading("Angle_" + part.Name, out Func<float> place)) placed.Add(new MovedPart { Mover = new PartMover(part, Model), Get = place });
                else if (TryGetReading(part, out Func<float> speed)) turning.Add(new MovedPart { Mover = new PartMover(part, Model), Get = speed });
                break;
            case PartKind.Stick:
                AddStick(part);
                break;
            case PartKind.Gate:
            case PartKind.Needle:
            case PartKind.Move:
                if (TryGetReading(part, out Func<float> value)) moved.Add(new MovedPart { Mover = new PartMover(part, Model), Get = value });
                break;
            case PartKind.Manual:
                AddManual(part);
                break;
            default:
                if ((part.IsControl || part.Kind == PartKind.Hand) && TryGetControl(part, out ControlBoard.Control control))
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
        foreach (MovedPart part in placed) part.Mover.Show(part.Get());
        foreach (FlamePart flame in flames) flame.Update(settings.Flames);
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

    // Lamps that belong to the factory, and not to the panel of one machine, also show from above and far away
    public bool HasLampsForAll => lamps.Count > 0 && Build.Task is GateTask or SwitchTask;

    public void ShowLamps(OperatingSettings settings)
    {
        bool isBlinkOn = Mathf.Repeat(Time.time * settings.BlinksPerSecond, 1f) < 0.5f;
        for (int i = 0; i < lamps.Count; i++)
        {
            LampPart lamp = lamps[i];
            ControlBoard.Lamp wanted = lamp.Get();
            if (wanted.Mixed is { } mix)
            {
                if (lamp.Own != null && (Color)mix == (Color)lamp.ShownMix) continue;
                if (lamp.Own == null) lamp.Renderer.sharedMaterial = lamp.Own = settings.CreateLampMaterial();
                settings.Paint(lamp.Own, mix);
                lamp.ShownMix = mix;
                lamps[i] = lamp;
                continue;
            }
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
        foreach (LampPart lamp in lamps) UnityEngine.Object.Destroy(lamp.Own);
    }
}
