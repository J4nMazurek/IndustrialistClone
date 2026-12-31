using UnityEngine;

// The smaller screens of the reactor building. What is on a screen belongs to the controls right in front of it.

// A row of tiles that light up when something is wrong
public class ReactorAlarmPage : ScreenPage
{
    private readonly Reactor reactor;

    public override float DotSize => 0.01f;

    public ReactorAlarmPage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        const int rows = 2;
        int columns = (reactor.Alarms.Tiles.Count + rows - 1) / rows;
        float width = (float)Canvas.Width / columns;
        int height = Canvas.Height / rows;
        for (int i = 0; i < reactor.Alarms.Tiles.Count; i++)
        {
            ReactorAlarms.Tile tile = reactor.Alarms.Tiles[i];
            int x = Mathf.RoundToInt(i % columns * width), y = i / columns * height;
            int right = Mathf.RoundToInt((i % columns + 1) * width);
            bool isLit = tile.IsOn && (!tile.IsNew || IsBlinkOn);
            Color32 color = tile.Level == ReactorAlertLevel.Danger ? Look.Danger : Look.Warning;
            if (isLit) Canvas.Fill(x + 1, y + 1, right - x - 2, height - 2, color);
            else Canvas.Box(x + 1, y + 1, right - x - 2, height - 2, Look.Lines);

            // Two words stand under each other if they don't fit side by side
            int middle = (x + right) / 2;
            string[] words = tile.Name.Split(' ');
            Color32 textColor = isLit ? Look.Background : Look.Dim;
            if (Canvas.Measure(tile.Name) < right - x - 6) Canvas.Text(middle, y + height / 2 - 3, tile.Name, textColor, 1, TextSide.Middle);
            else
            {
                Canvas.Text(middle, y + height / 2 - 8, words[0], textColor, 1, TextSide.Middle);
                Canvas.Text(middle, y + height / 2 + 1, words[^1], textColor, 1, TextSide.Middle);
            }
        }
    }
}

public class ReactorStartPage : ScreenPage
{
    private readonly ReactorTask task;

    public override float DotSize => 0.005f;

    public ReactorStartPage(ReactorTask task) => this.task = task;

    protected override void Draw()
    {
        int y = Header("Start by hand", 0, 0, 0, 2) + 4;
        int width = Canvas.Width - Margin * 2;
        ReactorSteps.Step[] steps = ReactorSteps.Get(task);
        int next = System.Array.FindIndex(steps, step => !step.IsDone);
        y = Canvas.Paragraph(Margin, y, width, GetIntro(next < 0), Look.Bright) + 8;

        for (int i = 0; i < steps.Length; i++)
        {
            bool isNext = i == next;
            Color32 color = steps[i].IsDone ? Look.Good : isNext ? Look.Text : Look.Dim;
            if (isNext) Canvas.Box(0, y - 5, Canvas.Width, 47, IsBlinkOn ? Look.Header : Look.Lines);
            Canvas.Text(Margin + 3, y, steps[i].IsDone ? "✓" : (i + 1).ToString(), color, 2);
            Canvas.Text(Margin + 22, y, steps[i].Title, color, 2);
            Canvas.Paragraph(Margin + 22, y + 20, width - 26, steps[i].Text, isNext ? Look.Bright : Look.Dim, 1, TextSide.Left, 3);
            y += 50;
        }
    }

    private string GetIntro(bool isDone)
    {
        if (!task.Reactor.Autopilot.IsOn) return isDone ? "All done. Flip AUTO if you want to leave." : "Do these in order.";
        return isDone
            ? "The reactor runs by itself now. Flip AUTO on the middle desk to do it yourself."
            : $"Starts by itself with {ReactorSteps.GetStartPower(task)}. Flip AUTO on the middle desk to do it yourself.";
    }
}

public class ReactorRodPage : ScreenPage
{
    private static readonly string[] names = { "A", "B", "C", "D" };
    private readonly Reactor reactor;

    public ReactorRodPage(Reactor reactor) => this.reactor = reactor;

    public static string GetPeriod(ReactorCore core) => core.IsSteady ? "steady" : $"{Number(core.Period)} s";

    protected override void Draw()
    {
        ReactorRods rods = reactor.Rods;
        int y = Header("Control rods") + 1;
        for (int i = 0; i < ReactorRods.Groups; i++)
        {
            bool isChosen = rods.IsChosen(i);
            Canvas.Text(Margin, y + 1, names[i], isChosen ? Look.Good : Look.Dim);
            Bar(Margin + 12, y, 168, 11, rods.GetPosition(i), isChosen ? Look.Value : Look.Dim, rods.GetTarget(i));
            Canvas.Text(Margin + 222, y + 2, $"{Number(rods.GetPosition(i) * 100f, "0.0")}%", Look.Value, 1, TextSide.Right);
            y += 17;
        }
        int x = Margin + 238;
        Canvas.Text(x, 20, "Slider", Look.Text);
        Canvas.Text(x, 32, Percent(rods.Target), Look.Bright, 2);
        Canvas.Text(x, 60, rods.IsDropping ? "Dropped" : rods.AreHeld ? "Wait" : rods.AreMoving ? "Moving" : "Still", rods.IsDropping ? Look.Danger : rods.AreHeld ? Look.Warning : Look.Text);
        if (rods.HotSpot > 1f) Canvas.Text(x, 74, "Uneven", Look.Warning);
    }
}

public class ReactorAutoPage : ScreenPage
{
    private readonly Reactor reactor;

    public ReactorAutoPage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        ReactorCore core = reactor.Core;
        ReactorAutopilot autopilot = reactor.Autopilot;
        int y = Header(autopilot.IsOn ? "Automatic" : "By hand") + 2;

        Canvas.Text(Margin, y, Percent(core.Power), Look.Bright, 4);
        Canvas.Text(Margin, y + 36, "Power", Look.Text);
        Bar(Margin, y + 50, 130, 11, core.Power / 1.25f, core.Power > reactor.Settings.Safety.HighPower ? Look.Danger : Look.Value,
            autopilot.IsOn ? autopilot.SetPower / 1.25f : 1f / 1.25f);

        const int x = 148;
        int width = Canvas.Width - x - Margin;
        bool isFast = core.Period > 0f && core.Period < 20f;
        y = Row(x, y, width, "Period", ReactorRodPage.GetPeriod(core), isFast ? Look.Danger : Look.Value);
        y = Row(x, y, width, "Reactivity", $"{(core.Reactivity >= 0f ? "+" : "")}{Number(core.Reactivity, "0.00")} $");
        y = Row(x, y, width, "Auto holds", Percent(autopilot.SetPower));
        y = Row(x, y, width, "Stops", reactor.HasProtection ? "automatic" : "off", reactor.HasProtection ? Look.Good : Look.Danger);
        if (reactor.IsStopped) Canvas.Paragraph(x, y + 2, width, $"Stopped: {reactor.StopReason}", Look.Danger, 1, TextSide.Left, 3);
    }
}

public class ReactorFuelPage : ScreenPage
{
    private readonly ReactorTask task;

    public ReactorFuelPage(ReactorTask task) => this.task = task;

    protected override void Draw()
    {
        ReactorFuel fuel = task.Reactor.Fuel;
        int y = Header("Fuel rods") + 4;
        int fresh = Mathf.CeilToInt(fuel.Rods - 0.001f);
        const int width = 11;
        for (int i = 0; i < fuel.Capacity; i++)
        {
            // The one that is used up now gets shorter
            float left = i < fresh ? Mathf.Clamp01(fuel.Rods - i) : 0f;
            bool isSpent = i >= fresh && i < fresh + fuel.SpentRods;
            Column(Margin + i * (width + 2), y, width, 62, isSpent ? 1f : left, isSpent ? Look.Dim : Look.Good);
        }
        int x = Margin + fuel.Capacity * (width + 2) + 10;
        int right = Canvas.Width - x - Margin;
        y = Row(x, y, right, "In the core", Number(fuel.Rods, "0.0"), fuel.CanStart ? Look.Value : Look.Warning);
        y = Row(x, y, right, "Waiting", task.RodsWaiting.ToString(), task.RodsWaiting == 0 ? Look.Warning : Look.Value);
        y = Row(x, y, right, "Spent", (task.SpentWaiting + fuel.SpentRods).ToString(), fuel.SpentRods > 1 ? Look.Warning : Look.Value);
        float lasts = fuel.Rods * fuel.LastsNow / Mathf.Max(task.Reactor.Core.Power, 0.01f);
        Row(x, y + 4, right, "Lasts", lasts > 5999f ? "long" : Clock(lasts), Look.Bright);
    }
}

public class ReactorPumpPage : ScreenPage
{
    private readonly Reactor reactor;

    public ReactorPumpPage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        int y = Header("Main pumps") + 1;
        for (int i = 0; i < reactor.Pumps.Length; i++)
        {
            ReactorPump pump = reactor.Pumps[i];
            Canvas.Text(Margin, y + 2, (i + 1).ToString(), Look.Text);
            Bar(Margin + 12, y, 110, 11, pump.Speed, pump.IsHealthy ? Look.Value : Look.Warning, pump.Target);
            Canvas.Text(Margin + 156, y + 2, Percent(pump.Speed), Look.Value, 1, TextSide.Right);

            // How hot it is
            Color32 heat = pump.Heat > 0.6f ? Look.Danger : pump.Heat > 0.05f ? Look.Warning : Look.Dim;
            Bar(Margin + 166, y, 60, 11, pump.Heat, heat);
            string state = pump.IsTripped ? "too hot" : pump.HasTrouble ? "switch off" : !pump.IsOn ? "off" : pump.Heat > 0.05f ? "gets hot" : "ok";
            Canvas.Text(Margin + 234, y + 2, state, pump.IsTripped ? Look.Danger : pump.IsHealthy ? Look.Good : Look.Warning);
            y += 17;
        }
    }
}

public class ReactorWaterPage : ScreenPage
{
    private readonly ReactorTask task;

    public ReactorWaterPage(ReactorTask task) => this.task = task;

    protected override void Draw()
    {
        ReactorWater water = task.Reactor.Water;
        ReactorSafetySettings limits = task.Reactor.Settings.Safety;
        int y = Header("Water") + 4;
        bool isWrong = water.Level < limits.LowLevel || water.Level > limits.HighLevel;
        Column(Margin + 4, y, 34, 62, water.Level / 1.25f, isWrong ? Look.Danger : Look.Value, 1f / 1.25f);
        Canvas.Text(Margin + 50, y, $"{Number(water.LevelInMetres, "0.0")} m", isWrong ? Look.Danger : Look.Bright, 2);
        Canvas.Text(Margin + 50, y + 20, "Level", Look.Text);
        Canvas.Text(Margin + 50, y + 36, isWrong ? water.Level < 1f ? "Too low" : "Too high" : "Good", isWrong ? Look.Danger : Look.Good);

        const int x = 160;
        int width = Canvas.Width - x - Margin;
        y = Row(x, y, width, "Reactor", $"{Number(water.Temperature)}°C", water.Temperature > limits.HotWater ? Look.Danger : Look.Value);
        y = Row(x, y, width, "Coolant out", $"{Number(task.CoolantFlow)}/s");
        y = Row(x, y, width, "Flow", Percent(task.Reactor.Flow));
        y = Row(x, y, width, "Heat out", Percent(water.HeatOut));
        Row(x, y, width, "Feed valve", Percent(water.Feed));
    }
}

public class ReactorPressurePage : ScreenPage
{
    private readonly Reactor reactor;

    public ReactorPressurePage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        ReactorWater water = reactor.Water;
        ReactorSafetySettings limits = reactor.Settings.Safety;
        bool isWrong = water.Pressure > limits.HighPressure || (reactor.Core.Power > 0.05f && water.Pressure < limits.LowPressure);
        int y = Header("Pressure") + 2;
        Canvas.Text(Margin, y, Number(water.Pressure, "0.0"), isWrong ? Look.Danger : Look.Bright, 4);
        Canvas.Text(Margin, y + 36, "MPa", Look.Text);
        Bar(Margin, y + 50, 130, 11, water.Pressure / 20f, isWrong ? Look.Danger : Look.Value, reactor.Settings.Water.NormalPressure / 20f);

        const int x = 148;
        int width = Canvas.Width - x - Margin;
        y = Row(x, y, width, "Heaters", water.IsHeating ? "on" : "off", water.IsHeating ? Look.Warning : Look.Dim);
        y = Row(x, y, width, "Spray", water.HasSpray ? "on" : "off", water.HasSpray ? Look.Value : Look.Dim);
        y = Row(x, y, width, "Relief", water.IsReliefOpen ? "open" : "closed", water.IsReliefOpen ? Look.Danger : Look.Dim);
        bool isClose = water.BoilingPoint - water.Temperature < 8f && water.Temperature > 100f;
        y = Row(x, y, width, "Boils at", $"{Number(water.BoilingPoint)}°C", isClose ? Look.Danger : Look.Value);
        if (water.Boiling > 0.1f) Canvas.Text(x, y + 2, "Water boils", IsBlinkOn ? Look.Danger : Look.Warning);
    }
}

public class ReactorChemistryPage : ScreenPage
{
    private readonly Reactor reactor;

    public ReactorChemistryPage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        ReactorWater water = reactor.Water;
        ReactorCore core = reactor.Core;
        int y = Header("Boric acid and xenon") + 3;
        int width = Canvas.Width - Margin * 2;
        y = Row(Margin, y, width, "Boric acid", $"{Number(water.Boron)} ppm");
        Bar(Margin, y, width, 9, water.Boron / reactor.Settings.Water.MostBoron, Look.Value);
        y += 17;
        bool isHigh = core.Xenon > reactor.Settings.Safety.HighXenon;
        y = Row(Margin, y, width, "Xenon", Percent(core.Xenon), isHigh ? Look.Warning : Look.Value);
        Bar(Margin, y, width, 9, core.Xenon / 2.5f, isHigh ? Look.Warning : Look.Value);
        Canvas.Text(Margin, y + 14, isHigh ? "Goes away in some minutes" : "Both slow the reactor down", Look.Dim);
    }
}

// Beside the pool, where the core is repaired
public class ReactorHallPage : ScreenPage
{
    private readonly Reactor reactor;

    public ReactorHallPage(Reactor reactor) => this.reactor = reactor;

    protected override void Draw()
    {
        int y = Header("Reactor core", 0, 0, 0, 2) + 2;
        int width = Canvas.Width - Margin * 2;
        bool isDamaged = reactor.Damage > 0f;
        y = Row(Margin, y, width, "Damage", Percent(reactor.Damage), isDamaged ? Look.Danger : Look.Good);
        y = Row(Margin, y, width, "Fuel", $"{Number(reactor.Core.FuelTemperature)}°C");
        y = Row(Margin, y, width, "Pressure", $"{Number(reactor.Water.Pressure, "0.0")} MPa");
        if (!isDamaged)
        {
            Canvas.Text(Margin, y + 6, reactor.IsStopped ? "Stopped" : "Nothing to repair", Look.Dim);
            return;
        }
        Bar(Margin, y + 4, width, 13, reactor.Repaired, Look.Good);
        string text = reactor.CanRepair ? "Hold the button to repair" : !reactor.IsStopped ? "Stop the reactor first"
            : $"Too hot to repair. Wait for {Number(reactor.Settings.Safety.RepairBelow)}°C";
        Canvas.Paragraph(Margin, y + 24, width, text, reactor.CanRepair && IsBlinkOn ? Look.Bright : Look.Text);
    }
}
