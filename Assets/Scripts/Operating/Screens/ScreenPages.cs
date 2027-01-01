// Which page belongs on a screen. The name is the one on the model without Screen_.
public static class ScreenPages
{
    // Null if there is nothing for it
    public static ScreenPage Create(Build build, string name)
    {
        if (build.Board.TryGetScreen(name, out ControlScreen screen)) return new BoardPage(screen);
        if (build.Task is GateTask gate) return CreateGatePage(gate.Gate, name);
        if (build.Task is BoardTask board && name == "Board") return new CircuitPage(board);
        if (build.Task is PanelTask panel) return CreatePanelPage(panel, name);
        if (name == "Main") return new MachinePage(build);
        if (build.Task is BoilerTask boiler && name == "Recorder") return CreateRecorder(boiler);
        if (build.Task is CraneTask crane && name == "Radar") return new CraneRadarPage(crane);
        if (build.Task is PitTask pit && name == "Plan") return new PitPlanPage(pit.Blast);
        if (build.Task is HotCellTask cell && name == "Camera") return new CellCameraPage(cell);
        if (build.Task is MeterTask meter && name == "Paper") return new PaperPage(meter);
        if (name == "Alarms" && build.Alarms != null) return new AlarmPage(build.Alarms);
        if (build.Task is LaunchTask launch) return CreateLaunchPage(launch, name);
        return build.Task is ReactorTask reactor ? CreateReactorPage(reactor, name) : null;
    }

    private static ScreenPage CreateGatePage(Gate gate, string name) => name switch
    {
        "Gate" => new GatePage(gate),
        "Label" => new GateLabelPage(gate),
        "Display" => new GateNumberPage(gate),
        "Text" => new GateTextPage(gate),
        _ => null
    };

    // "P5" is part 5 of the panel, and "P5_Scale" what is printed around it
    private static ScreenPage CreatePanelPage(PanelTask task, string name)
    {
        bool isScale = name.EndsWith(PanelModel.ScaleEnding);
        string number = isScale ? name.Substring(1, name.Length - 1 - PanelModel.ScaleEnding.Length) : name.Substring(1);
        if (!int.TryParse(number, out int part) || task.FindGate(null, part) is not Gate gate) return null;
        if (isScale) return gate.Type.Key == "PanelGauge" ? new PanelDialPage(gate) : new PanelScalePage(gate);
        return gate.Type.Key switch
        {
            "PanelDigits" => new GateNumberPage(gate, true),
            "PanelText" => new GateTextPage(gate, true),
            PanelTypes.Graph => new PanelGraphPage(task, part, gate.Text),
            PanelTypes.Number => new PanelNumberPage(gate, task.GetEntry(part)),
            PanelTypes.Label => new PanelLabelPage(gate.Text),
            _ => null
        };
    }

    private static ScreenPage CreateRecorder(BoilerTask task) => new RecorderPage(BoilerTask.RecorderTime,
        new RecorderPage.Pen { Name = "PRESSURE bar", Values = task.PressureGraph, Highest = 80f, Color = new(176, 34, 28, 255) },
        new RecorderPage.Pen { Name = "STEAM t/h", Values = task.SteamGraph, Highest = 250f, Color = new(34, 62, 150, 255) });

    private static ScreenPage CreateLaunchPage(LaunchTask task, string name) => name switch
    {
        "Wall" => new LaunchClockPage(task),
        "Wall_02" => new LaunchGoPage(task),
        "Count" => new LaunchCountPage(task),
        "Fuel" => new LaunchTankPage(task, false),
        "Oxygen" => new LaunchTankPage(task, true),
        "Guidance" => new LaunchGuidancePage(task),
        "Weather" => new LaunchWeatherPage(task),
        "Range" => new LaunchRangePage(task),
        "Arms" => new LaunchArmsPage(task),
        _ => null
    };

    private static ScreenPage CreateReactorPage(ReactorTask task, string name)
    {
        Reactor reactor = task.Reactor;
        ReactorSafetySettings limits = reactor.Settings.Safety;
        return name switch
        {
            "Overview" => new ReactorOverviewPage(task),
            "Rods" => new ReactorRodPage(reactor),
            "Auto" => new ReactorAutoPage(reactor),
            "Fuel" => new ReactorFuelPage(task),
            "Pumps" => new ReactorPumpPage(reactor),
            "Water" => new ReactorWaterPage(task),
            "Pressure" => new ReactorPressurePage(reactor),
            "Chemistry" => new ReactorChemistryPage(reactor),
            "Hall" => new ReactorHallPage(reactor),
            "TrendPower" => CreateGraph("Power %", reactor.PowerGraph, 1.25f, 100f, limits.HighPower),
            "TrendWater" => CreateGraph("Water °C", reactor.WaterGraph, 400f, 1f, limits.HotWater),
            "TrendPressure" => CreateGraph("Pressure MPa", reactor.PressureGraph, 20f, 1f, limits.HighPressure),
            "TrendXenon" => CreateGraph("Xenon %", reactor.XenonGraph, 2.5f, 100f, limits.HighXenon),
            _ => null
        };

        GraphPage CreateGraph(string title, ValueGraph values, float highest, float scale, float limit) => new(title,
            new ControlScreen.Graph { Values = values, Step = reactor.Settings.GraphStep, Highest = highest, Scale = scale, Limit = limit });
    }
}
