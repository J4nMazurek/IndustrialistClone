using System;
using UnityEngine;

// The big screen of the control room: what happened, the core with its pumps, and all numbers of the reactor
public class ReactorOverviewPage : ScreenPage
{
    private const int SideWidth = 148;

    private readonly ReactorTask task;
    private readonly Reactor reactor;

    public override float DotSize => 0.01f;

    public ReactorOverviewPage(ReactorTask task)
    {
        this.task = task;
        reactor = task.Reactor;
    }

    protected override void Draw()
    {
        DrawEvents();
        Canvas.Fill(SideWidth, 0, 1, Canvas.Height, Look.Lines);
        DrawCore(SideWidth + 1, Canvas.Width - SideWidth * 2 - 2);
        Canvas.Fill(Canvas.Width - SideWidth - 1, 0, 1, Canvas.Height, Look.Lines);
        DrawNumbers(Canvas.Width - SideWidth);
    }

    private void DrawEvents()
    {
        int y = Header("Events", 0, 0, SideWidth) + 1;
        bool isFirst = true;
        foreach (ReactorEvents.Entry entry in reactor.Events.Entries)
        {
            if (y > Canvas.Height - LineHeight * 2) break;
            Color32 color = isFirst ? Look.Get(entry.Level) : Dimmed(Look.Get(entry.Level));
            Canvas.Text(Margin, y, Clock(entry.Time), Look.Dim);
            y = Canvas.Paragraph(Margin + 32, y, SideWidth - 38, entry.Text, color, 1, TextSide.Left, 3) + 3;
            isFirst = false;
        }
    }

    private static Color32 Dimmed(Color32 color) => new((byte)(color.r * 0.62f), (byte)(color.g * 0.62f), (byte)(color.b * 0.62f), 255);

    // ---- The core from above, with a pump in every corner ----

    private void DrawCore(int left, int width)
    {
        int middle = left + width / 2;
        ReactorCore core = reactor.Core;

        string state = GetState(out Color32 color);
        Canvas.Text(middle, 4, state, color, 1, TextSide.Middle);

        const int cell = 11, count = 9;
        int size = cell * count;
        int x = middle - size / 2, y = 27;
        for (int row = 0; row < count; row++)
            for (int column = 0; column < count; column++) DrawCell(x, y, cell, count, column, row);
        Canvas.Circle(middle, y + size / 2, size * 0.6f, Look.Lines);
        Canvas.Circle(middle, y + size / 2, size * 0.6f + 1f, Look.Lines);

        for (int i = 0; i < reactor.Pumps.Length; i++)
        {
            bool isLeft = i % 2 == 0;
            DrawPump(i, isLeft ? left + 5 : left + width - 5, i < 2 ? 22 : 104, isLeft ? TextSide.Left : TextSide.Right);
        }

        Canvas.Text(middle, 144, Percent(core.Heat), Look.Bright, 4, TextSide.Middle);
        Canvas.Text(middle, 178, $"{Number(reactor.HeatMegawatts, "0.0")} MW heat", Look.Value, 1, TextSide.Middle);
        DrawDoing(middle, 193, width);
    }

    // Round like a real core, and the colour is how hot it is there. A quarter of the cells has rods in it.
    private void DrawCell(int left, int top, int cell, int count, int column, int row)
    {
        int half = count / 2;
        int fromMiddle = (column - half) * (column - half) + (row - half) * (row - half);
        if (fromMiddle > half * half + 3) return;

        int x = left + column * cell, y = top + row * cell;
        float outer = 1f - fromMiddle * 0.035f;
        float heat = Mathf.InverseLerp(250f, 1300f, reactor.Water.Temperature + (reactor.Core.HottestFuel - reactor.Water.Temperature) * outer);
        bool isLoaded = (column * 7 + row * 5) % reactor.Fuel.Capacity < Mathf.CeilToInt(reactor.Fuel.Rods);
        Canvas.Fill(x, y, cell - 1, cell - 1, isLoaded ? GetHeatColor(heat) : new Color32(20, 21, 26, 255));

        if (column % 2 == 0 || row % 2 == 0) return;
        int group = (column / 2 + row / 2 * 2) % ReactorRods.Groups;
        int inside = Mathf.RoundToInt((cell - 3) * (1f - reactor.Rods.GetPosition(group)));
        Canvas.Fill(x + 3, y + 1, cell - 7, cell - 3, Look.Background);
        Canvas.Fill(x + 3, y + 1, cell - 7, inside, Look.Bright);
    }

    private static Color32 GetHeatColor(float heat)
    {
        Color cold = new(0.05f, 0.16f, 0.34f), warm = new(0.1f, 0.75f, 0.95f), hot = new(1f, 0.55f, 0.1f), worst = new(1f, 0.12f, 0.08f);
        if (heat < 0.45f) return Color.Lerp(cold, warm, heat / 0.45f);
        return heat < 0.8f ? Color.Lerp(warm, hot, (heat - 0.45f) / 0.35f) : Color.Lerp(hot, worst, (heat - 0.8f) / 0.2f);
    }

    private void DrawPump(int index, int x, int y, TextSide side)
    {
        ReactorPump pump = reactor.Pumps[index];
        Canvas.Text(x, y, $"Pump {index + 1}", Look.Bright, 1, side);
        Color32 color = pump.IsTripped ? Look.Danger : !pump.IsHealthy ? Look.Warning : pump.Speed > 0.01f ? Look.Value : Look.Dim;
        Canvas.Text(x, y + LineHeight, pump.IsTripped ? "Stopped" : Percent(pump.Speed), color, 1, side);
    }

    private string GetState(out Color32 color)
    {
        color = Look.Danger;
        if (reactor.IsBroken) return "Core damaged";
        if (!task.HasPower) return "No electricity";
        if (reactor.IsStopped) return IsBlinkOn ? "Scram" : "";
        color = Look.Good;
        if (reactor.Autopilot.IsOn) return "Automatic";
        color = Look.Bright;
        return "By hand";
    }

    // What the automatic mode does. By hand it only says when the rods don't listen, the rest is in the manual.
    private void DrawDoing(int middle, int y, int width)
    {
        string text = reactor.Autopilot.IsOn ? reactor.Autopilot.Doing : reactor.Rods.AreHeld ? "Rods held, period too short" : "";
        Canvas.Paragraph(middle, y, width - 10, text, Look.Text, 1, TextSide.Middle, 3);
    }

    // ---- The numbers ----

    private void DrawNumbers(int left)
    {
        ReactorCore core = reactor.Core;
        ReactorWater water = reactor.Water;
        ReactorSafetySettings limits = reactor.Settings.Safety;
        int y = Header("Reactor", left + 1) + 1;
        int x = left + Margin + 1, width = SideWidth - Margin * 2 - 1;

        y = Row(x, y, width, "Power", Percent(core.Power), Pick(core.Power > limits.HighPower));
        y = Row(x, y, width, "Period", ReactorRodPage.GetPeriod(core), Pick(core.Period > 0f && core.Period < limits.ShortPeriod));
        y = Row(x, y, width, "Rods out", $"{reactor.Rods.ToSteps(reactor.Rods.Average)} steps");
        y = Row(x, y, width, "Fuel", $"{Number(core.HottestFuel)}°C", Pick(core.HottestFuel > limits.HotFuel));
        y = Row(x, y, width, "Water", $"{Number(water.Temperature)}°C", Pick(water.Temperature > limits.HotWater));
        y = Row(x, y, width, "Pressure", $"{Number(water.Pressure, "0.0")} MPa", Pick(water.Pressure > limits.HighPressure));
        y = Row(x, y, width, "Level", $"{Number(water.LevelInMetres, "0.0")} m", Pick(water.Level < limits.LowLevel || water.Level > limits.HighLevel));
        y = Row(x, y, width, "Xenon", Percent(core.Xenon), Pick(core.Xenon > limits.HighXenon));
        y = Row(x, y, width, "Fuel left", $"{Number(reactor.Fuel.Rods, "0.0")}/{reactor.Fuel.Capacity}", Pick(reactor.Fuel.Filled < limits.LowFuel));
        y = Row(x, y, width, "Hot coolant", $"{Number(task.CoolantFlow)}/s");

        Canvas.Fill(left, y + 1, SideWidth, 1, Look.Lines);
        y += 7;
        if (!reactor.HasProtection)
        {
            Canvas.Text(x, y, "Automatic scram off", IsBlinkOn ? Look.Danger : Look.Dim);
            y += LineHeight;
        }
        if (!reactor.Alarms.HasAny)
        {
            Canvas.Text(x, y, "No problems", Look.Good);
            return;
        }
        foreach (ReactorAlarms.Tile tile in reactor.Alarms.Tiles)
        {
            if (!tile.IsOn || y > Canvas.Height - LineHeight) continue;
            y = Canvas.Paragraph(x, y, width, tile.Text, Look.Get(tile.Level), 1, TextSide.Left, 3) + 1;
        }
    }

    private Color32 Pick(bool isWrong) => !isWrong ? Look.Value : IsBlinkOn ? Look.Danger : Look.Warning;
}
