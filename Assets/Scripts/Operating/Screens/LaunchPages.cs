using System;
using UnityEngine;

// The screens in the bunker of the Launch Complex: white and light blue lines on dark blue
public abstract class LaunchPage : ScreenPage
{
    protected LaunchTask Task { get; }
    protected LaunchCount Count => Task.Count;
    protected LaunchSite Site => Task.Count.Site;
    protected LaunchSettings Settings => Task.Count.Settings;

    protected LaunchPage(LaunchTask task) => Task = task;

    protected Color32 Grid => Look.NightLines;
    protected Color32 Sky => Look.Sky;
    protected Color32 White => Look.Bright;

    protected override void Draw()
    {
        if (Task.HasPower) DrawPage();
        else Canvas.Clear(new Color32(0, 0, 0, 255));
    }

    protected override ScreenLook ChooseLook(ScreenLook look) => look.ForNight;

    protected abstract void DrawPage();

    protected int Title(string title, string right = null, int size = 1)
    {
        int height = PixelFont.Height * size + 4 * size;
        Canvas.Fill(0, 0, Canvas.Width, height, Look.SkyDark);
        Canvas.Text(Margin * size, 2 * size, title, White, size);
        if (right != null) Canvas.Text(Canvas.Width - Margin * size, 2 * size, right, White, size, TextSide.Right);
        return height + 4 * size;
    }

    // The largest it can be. Returns its size.
    protected int BigText(int x, int y, int width, int height, string text, Color32 color, TextSide side = TextSide.Middle)
    {
        int size = Mathf.Max(1, Mathf.Min(width / Canvas.Measure(text), height / PixelFont.Height));
        Canvas.Text(x, y, text, color, size, side);
        return size;
    }

    protected Color32 GetClockColor() => Count.HasTrouble ? Look.Danger
        : Count.Clock <= Settings.Count.Button && Count.Clock > 0f && !Count.IsFlying ? Look.Warning : White;

    // The flight stays on the screens for a while, also when the next rocket is already coming
    protected string ClockText => LaunchTexts.GetClock(Count.IsFlying ? -Count.FlightTime : Count.Clock);

    protected Color32 GetAnswerColor(DeskAnswer answer) => answer switch
    {
        DeskAnswer.Go => Look.Good,
        DeskAnswer.NoGo => Look.Danger,
        _ => Sky
    };

    protected string GetFlightStep()
    {
        LaunchFlightSettings flight = Settings.Flight;
        return Count.FlightTime < flight.StageAway * 0.4f ? "LIFT-OFF" : Count.FlightTime < flight.StageAway ? "ENGINES 100%"
            : Count.FlightTime < flight.Orbit ? "STAGE AWAY" : "ORBIT";
    }
}

// The left half of the wall: the clock, and the rocket that fills up
public class LaunchClockPage : LaunchPage
{
    public LaunchClockPage(LaunchTask task) : base(task) { }

    public override float DotSize => 0.00492f;

    protected override void DrawPage()
    {
        int top = Title($"LAUNCH {Count.Launches + (Count.IsFlying ? 0 : 1)}", GetTime(), 2);
        if (Count.IsFlying) DrawFlight(top);
        else if (Count.IsCommitted && !Count.HasTrouble) DrawLastSeconds(top);
        else DrawCount(top);
    }

    private string GetTime()
    {
        float hour = Task.Weather?.Clock.Hour ?? 12f;
        return $"{(int)hour:00}:{(int)(hour * 60f) % 60:00}";
    }

    private void DrawLastSeconds(int top)
    {
        int height = Canvas.Height - top - 60;
        int seconds = Mathf.CeilToInt(Count.Clock - 0.01f);
        int size = height / PixelFont.Height;
        Canvas.Text(Canvas.Width / 2, top + 10, seconds.ToString(), Look.Warning, size, TextSide.Middle);
        Canvas.Text(Canvas.Width / 2, Canvas.Height - 34, LaunchTexts.GetStep(Count), White, 3, TextSide.Middle);
    }

    private void DrawCount(int top)
    {
        const int rocketWidth = 150;
        int width = Canvas.Width - rocketWidth - 16;
        int size = BigText(16, top + 26, width, 84, ClockText, GetClockColor(), TextSide.Left);
        int y = top + 26 + size * PixelFont.Height + 20;

        bool isWaiting = Count.IsFull && Count.Hands.IsByHand;
        string step = !Count.IsFull ? Site.Filled > 0f ? "FILLING" : "STACKING" : LaunchTexts.GetStep(Count);
        Canvas.Paragraph(16, y, width, step, Count.HasTrouble ? Look.Danger : isWaiting && !IsBlinkOn ? Sky : White, 2);
        y += 46;
        Bar(16, y, width, 14, 1f - Count.Clock / Settings.Count.From, Sky);
        y += 34;
        y = Tank(y, "OXYGEN", Site.Oxygen, Settings.Tanks.Oxygen);
        Tank(y, "HYDROGEN", Site.Hydrogen, Settings.Tanks.Hydrogen);
        LaunchDrawings.Rocket(Canvas, Canvas.Width - rocketWidth / 2, top + 8, Canvas.Height - top - 20, Site.Filled, White, White, Sky);

        int Tank(int at, string name, float pressure, Vector2 normal)
        {
            bool isGood = Site.Filled < 1f || (pressure >= normal.x && pressure <= normal.y);
            Canvas.Text(16, at, name, Sky, 2);
            Canvas.Text(16 + width, at, $"{Percent(Site.Filled)}  {Number(pressure, "0.0")} bar", isGood ? White : Look.Danger, 2, TextSide.Right);
            return at + 26;
        }
    }

    private void DrawFlight(int top)
    {
        LaunchFlightSettings flight = Settings.Flight;
        BigText(Canvas.Width / 2, top + 14, Canvas.Width - 40, 98, ClockText, White);
        Canvas.Text(Canvas.Width / 2, top + 132, GetFlightStep(), Look.Good, 3, TextSide.Middle);
        Value(top + 178, "HEIGHT", flight.GetHeight(Count.FlightTime), "km");
        Value(top + 230, "SPEED", flight.GetSpeed(Count.FlightTime), "m/s");

        void Value(int y, string name, float value, string unit)
        {
            Canvas.Text(24, y + 12, name, Sky, 2);
            Canvas.Text(Canvas.Width - 100, y, Number(value), White, 5, TextSide.Right);
            Canvas.Text(Canvas.Width - 86, y + 18, unit, Sky, 2);
        }
    }
}

// The right half: who said GO, and after the launch the way into orbit
public class LaunchGoPage : LaunchPage
{
    public LaunchGoPage(LaunchTask task) : base(task) { }

    public override float DotSize => 0.00492f;

    protected override void DrawPage()
    {
        if (Count.IsFlying)
        {
            LaunchDrawings.Orbit(Canvas, Title("FLIGHT PATH", GetFlightStep(), 2), Settings.Flight, Count.FlightTime, White, Sky, Look.Warning);
            return;
        }
        int y = Title("GO FOR LAUNCH", Count.IsAllGo ? "ALL GO" : null, 2) + 6;
        foreach (LaunchDesk desk in Count.Desks)
        {
            string name = desk.Name == "Arms" ? "SERVICE ARMS" : desk.Name;
            Canvas.Text(16, y, name, White, 3);
            string answer = desk.Answer == DeskAnswer.NoGo ? "NO GO " + desk.Problem : LaunchTexts.GetAnswer(desk);
            int size = desk.Answer == DeskAnswer.NoGo ? 2 : 3;
            Canvas.Text(Canvas.Width - 16, y + (3 - size) * 3, answer, GetAnswerColor(desk.Answer), size, TextSide.Right);
            Canvas.Fill(16, y + 28, Canvas.Width - 32, 1, Grid);
            y += 36;
        }
        DrawWind(y + 4);
    }

    private void DrawWind(int y)
    {
        int radius = (Canvas.Height - y - 8) / 2;
        int x = 24 + radius;
        LaunchDrawings.WindRose(Canvas, x, y + radius, radius, White, Sky, Look.Warning);
        Canvas.Text(x + radius + 24, y + radius - 18, "WIND", Sky, 2);
        Canvas.Text(x + radius + 24, y + radius + 4, $"most {Number(Settings.Wind.Most)} m/s", Sky, 1);
        Canvas.Text(Canvas.Width - 16, y + radius - 18, $"{Number(Site.Wind, "0.0")} m/s", Site.IsTooWindy ? Look.Danger : White, 4, TextSide.Right);
    }
}

// The small clock under the window. The one that matters, because you read it while you watch the rocket.
public class LaunchCountPage : LaunchPage
{
    public LaunchCountPage(LaunchTask task) : base(task) { }

    public override float DotSize => 0.003125f;

    protected override void DrawPage()
    {
        int y = (Canvas.Height - PixelFont.Height * 3) / 2;
        Canvas.Text(12, y, ClockText, GetClockColor(), 3);
        string step = Count.IsFlying ? GetFlightStep() : Count.IsFull || Count.HasTrouble ? LaunchTexts.GetStep(Count) : Site.Filled > 0f ? "FILLING" : "STACKING";
        bool isWaiting = Count.Hands.IsByHand && !Count.IsCommitted && !Count.IsHeld && Count.IsFull;
        Color32 color = Count.HasTrouble ? Look.Danger : isWaiting && IsBlinkOn ? Look.Good : White;
        Canvas.Text(Canvas.Width - 12, y + 4, step, color, 2, TextSide.Right);
    }
}

// ---- The six desks ----

public abstract class LaunchDeskPage : LaunchPage
{
    private readonly LaunchDesk desk;

    protected LaunchDeskPage(LaunchTask task, string desk) : base(task) => this.desk = Array.Find(task.Count.Desks, one => one.Name == desk);

    public override float DotSize => 0.0025f;

    protected override void DrawPage()
    {
        DrawDesk(Title(ScreenTitle));
        string answer = desk.Answer == DeskAnswer.NoGo ? "NO GO: " + desk.Problem : LaunchTexts.GetAnswer(desk);
        if (desk.IsAsked) Canvas.Text(Canvas.Width - Margin, 2, answer, desk.Answer == DeskAnswer.Go ? Look.Good : desk.Answer == DeskAnswer.NoGo ? Look.Danger : White, 1, TextSide.Right);
    }

    protected virtual string ScreenTitle => desk.Name;
    protected abstract void DrawDesk(int top);
}

public class LaunchTankPage : LaunchDeskPage
{
    private readonly bool isOxygen;

    public LaunchTankPage(LaunchTask task, bool isOxygen) : base(task, isOxygen ? "Oxygen" : "Fuel") => this.isOxygen = isOxygen;

    protected override string ScreenTitle => isOxygen ? "OXYGEN" : "HYDROGEN";

    protected override void DrawDesk(int top)
    {
        Vector2 normal = isOxygen ? Settings.Tanks.Oxygen : Settings.Tanks.Hydrogen;
        float pressure = isOxygen ? Site.Oxygen : Site.Hydrogen;
        Color32 fluid = isOxygen ? White : Sky;
        int height = Canvas.Height - top - 16;
        // Stage 2 is smaller and always a bit ahead
        Tank(8, "1", Site.Filled);
        Tank(38, "2", Mathf.Clamp01(Site.Filled * 1.15f));

        int x = 72, width = Canvas.Width - x - Margin;
        bool isGood = Site.Filled < 1f || (pressure >= normal.x && pressure <= normal.y);
        int y = Row(top + 2, "Pressure", $"{Number(pressure, "0.00")} bar", isGood ? White : Look.Danger);
        y = Row(y, "Normal", $"{Number(normal.x, "0.0")}-{Number(normal.y, "0.0")}", White);
        y = Row(y, "Cold", isOxygen ? "-183 C" : "-253 C", White);
        y = Row(y, "Flow", Site.Filled is > 0f and < 1f ? isOxygen ? "740 kg/s" : "120 kg/s" : "top up", White);
        Canvas.Text(x, y + 6, Site.Filled >= 1f ? "FULL" : Site.Filled > 0f ? "FILLING" : "EMPTY", Site.Filled >= 1f ? Look.Good : White, 1);

        void Tank(int at, string stage, float level)
        {
            Column(at, top, 22, height, level, fluid);
            Canvas.Text(at + 11, Canvas.Height - 12, stage, Sky, 1, TextSide.Middle);
        }

        int Row(int at, string name, string value, Color32 color)
        {
            Canvas.Text(x, at, name, Sky);
            Canvas.Text(x + width, at, value, color, 1, TextSide.Right);
            return at + LineHeight + 1;
        }
    }
}

public class LaunchGuidancePage : LaunchDeskPage
{
    public LaunchGuidancePage(LaunchTask task) : base(task, "Guidance") { }

    protected override void DrawDesk(int top)
    {
        // Straight up on the ground, and slowly over to the side after the launch
        float time = Task.Time;
        float roll = Mathf.Sin(time * 0.7f) * 0.6f + Task.Fire * Mathf.Sin(time * 9f) * 2f;
        float pitch = Count.IsFlying ? Mathf.Lerp(90f, 0f, Count.FlightTime / Settings.Flight.Orbit) : 90f + Mathf.Sin(time * 0.5f) * 0.4f;
        int size = Canvas.Height - top - 6, x = Margin + size / 2, y = top + size / 2;
        LaunchDrawings.Horizon(Canvas, x, y, size / 2, roll, (90f - pitch) / 90f, White, Sky, Look.SkyDark);

        int left = x + size / 2 + 10;
        Value(top + 2, "Pitch", pitch);
        Value(top + 16, "Roll", roll);
        Value(top + 30, "Yaw", Mathf.Sin(time * 0.43f) * 0.3f);
        Canvas.Text(left, Canvas.Height - 14, "GYROS OK", Look.Good);

        void Value(int at, string name, float value)
        {
            Canvas.Text(left, at, name, Sky);
            Canvas.Text(Canvas.Width - Margin, at, Number(value, "0.0"), White, 1, TextSide.Right);
        }
    }
}

public class LaunchWeatherPage : LaunchDeskPage
{
    private readonly ControlScreen.Graph graph;

    public LaunchWeatherPage(LaunchTask task) : base(task, "Weather") => graph = new ControlScreen.Graph
    {
        Values = task.WindGraph, Step = LaunchTask.WindTime / ValueGraph.Length, Highest = 20f, Limit = task.Count.Settings.Wind.Most
    };

    protected override void DrawDesk(int top)
    {
        Canvas.Text(Margin, top, Task.Weather?.Title ?? "", Sky);
        Canvas.Text(Canvas.Width - Margin, top, $"{Number(Site.Wind, "0.0")} m/s", Site.IsTooWindy ? Look.Danger : White, 1, TextSide.Right);
        DrawGraph(graph, 0, top + 11, Canvas.Width, Canvas.Height - top - 11);
    }
}

public class LaunchRangePage : LaunchDeskPage
{
    public LaunchRangePage(LaunchTask task) : base(task, "Range") { }

    protected override void DrawDesk(int top)
    {
        int radius = (Canvas.Height - top - 6) / 2, x = Margin + radius, y = top + radius;
        LaunchDrawings.Radar(Canvas, x, y, radius, Task.Time, White, Sky, Look.NightLines, Look.Danger, Site.ShipLeavesIn / Settings.Desks.ShipLeavesIn);

        int left = x + radius + 10;
        Canvas.Text(left, top + 4, "Corridor", Sky);
        bool isFree = Site.ShipLeavesIn <= 0f;
        Canvas.Text(left, top + 16, isFree ? "FREE" : "1 SHIP", isFree ? Look.Good : Look.Danger);
        if (!isFree) Canvas.Paragraph(left, top + 34, Canvas.Width - left - Margin, $"Leaves in {Number(Mathf.Ceil(Site.ShipLeavesIn))} s", White);
    }
}

public class LaunchArmsPage : LaunchDeskPage
{
    public LaunchArmsPage(LaunchTask task) : base(task, "Arms") { }

    protected override string ScreenTitle => "SERVICE ARMS";

    protected override void DrawDesk(int top)
    {
        const int arms = 4;
        bool isAsked = Array.Exists(Count.Desks, desk => desk.Name == "Arms" && desk.Answer == DeskAnswer.Go);
        float away = Count.IsFlying ? 1f : Count.IsCommitted ? Mathf.Clamp01((Settings.Count.Arms - Count.Clock) / 3f) : 0f;
        int height = Canvas.Height - top - 6;
        LaunchDrawings.Tower(Canvas, 14, top, height, arms, away, Site.Filled > 0f && !Count.IsFlying, White, Sky);
        for (int i = 0; i < arms; i++)
        {
            int y = top + 4 + i * height / arms;
            Canvas.Text(92, y, $"Arm {arms - i}", Sky);
            string state = away >= 1f ? "AWAY" : away > 0f ? "MOVES" : isAsked ? "FREE" : "LOCKED";
            Canvas.Text(Canvas.Width - Margin, y, state, away > 0f || isAsked ? Look.Good : White, 1, TextSide.Right);
        }
    }
}
