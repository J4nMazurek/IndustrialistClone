using UnityEngine;

// A gate that stands in the factory. Its pins are signals, so data cables fit on them. It needs no electricity.
public class GateTask : BuildTask
{
    public Gate Gate { get; }

    private Signal[] inputs;   // null until somebody asks for the board, and before that nothing is connected

    public GateTask(Build build, GateType type, int pins) : base(build)
    {
        float[] settings = type.GetUsualSettings();
        for (int i = 0; i < settings.Length; i++)
            if (type.Settings[i].SetsPins) settings[i] = pins;
        Gate = new Gate(type, settings);
    }

    public override bool CanSwitchOff => false;
    public override bool TellsStatus => false;
    public override BuildStatus Status => BuildStatus.Working;

    public override void AddTo(ControlBoard board)
    {
        inputs = new Signal[Gate.In.Length];
        for (int i = 0; i < inputs.Length; i++)
        {
            int pin = i;
            inputs[i] = Pins.AddInput(board, Gate.Type.Inputs[i], () => Gate.In[pin], value => Gate.In[pin] = value);
        }
        for (int i = 0; i < Gate.Out.Length; i++)
        {
            int pin = i;
            Pins.AddOutput(board, Gate.Type.Outputs[i], () => Gate.Out[pin]);
        }
        AddParts(board);
    }

    // ---- What is on the model ----

    // Of the light around a lamp
    public Color LightColor => Gate.Type.Key == "ColorLamp" ? GateFaces.GetColor(Gate) : GateFaces.GetLamp(Gate);

    private float Brightness => Gate.Type.Key == "ColorLamp" ? LightColor.maxColorComponent : Gate.In.Length > 0 && Gate.IsInOn(0) ? 1f : 0f;

    private void AddParts(ControlBoard board)
    {
        board.AddLamp("Out", () => new ControlBoard.Lamp(System.Array.Exists(Gate.Out, Gate.IsOn) ? LampColor.Green : LampColor.Off));
        if (GateTypes.IsButton(Gate.Type)) board.Add("Press", CreateControl(() => 0f));
        if (GateTypes.IsSwitch(Gate.Type)) board.Add("On", CreateControl(() => Gate.Memory[0]));
        if (Gate.Type.Key is not ("Lamp" or "ColorLamp")) return;
        board.AddLamp("Main", () => new ControlBoard.Lamp(LightColor));
        board.AddReading("Light", () => Brightness);
    }

    private ControlBoard.Control CreateControl(System.Func<float> get) => new()
    {
        Label = Gate.Text.Length > 0 ? Gate.Text : Gate.Type.Name, OnlyByHand = true, Get = get, Set = _ => Gate.Press(),
        GetText = () => Gate.IsOn(Gate.Out[0]) ? "On" : "Off"
    };

    public override string InteractText =>
        GateTypes.IsButton(Gate.Type) ? "Press" : GateTypes.IsSwitch(Gate.Type) ? Gate.Memory[0] > 0.5f ? "Switch it off" : "Switch it on" : null;

    public override void Interact() => Gate.Press();

    public override void Tick(float deltaTime)
    {
        for (int i = 0; inputs != null && i < inputs.Length; i++) Gate.IsUsed[i] = inputs[i].IsWired;
        Gate.Step(deltaTime);
    }

    public override object CopySettings() => ((float[])Gate.Settings.Clone(), Gate.Text);

    public override void PasteSettings(object settings)
    {
        (float[] values, string text) = ((float[], string))settings;
        values.CopyTo(Gate.Settings, 0);
        Gate.Text = text;
    }
}
