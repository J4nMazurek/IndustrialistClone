using System;
using UnityEngine;
using static ControlBoard;

// What every switch, lamp and gauge in the bunker of the Launch Complex does. The names are the ones on the model.
public static class LaunchBoard
{
    private const float MostPressure = 5f, MostWind = 30f;   // the ends of the gauges

    public static void AddTo(ControlBoard board, LaunchTask task)
    {
        LaunchCount count = task.Count;
        AddDesks(board, count);
        AddLaunch(board, count);
        AddGauges(board, count);
        AddSequence(board, count);
        AddRoom(board, task);
        AddComputer(board, task);
        LaunchManual.AddTexts(board, task);
    }

    private static void AddDesks(ControlBoard board, LaunchCount count)
    {
        foreach (LaunchDesk desk in count.Desks)
        {
            string title = desk.Name == "Arms" ? "Service arms" : desk.Name;
            board.Add(desk.Name, new Control
            {
                Kind = SignalKind.Switch, Label = title, Get = () => desk.IsAsked ? 1f : 0f, Set = value => count.SwitchDesk(desk, value > 0.5f),
                GetText = () => desk.Answer switch
                {
                    DeskAnswer.NotAsked => "Not asked",
                    DeskAnswer.Thinks => "Looks",
                    DeskAnswer.Go => "GO",
                    _ => $"NO GO, {desk.Problem.ToLowerInvariant()}"
                },
                GetLock = () => count.DeskLock
            });
            Lamp GetLamp() => desk.Answer switch
            {
                DeskAnswer.Go => new Lamp(LampColor.Green),
                DeskAnswer.NoGo => new Lamp(LampColor.Red),
                DeskAnswer.Thinks => new Lamp(LampColor.White, true),
                _ => new Lamp(LampColor.Off)
            };
            board.AddLamp("Go" + desk.Name, GetLamp);
            board.AddLamp("Desk" + desk.Name, GetLamp);
            board.AddOnOff("Go_" + desk.Name, title + " says GO", () => desk.Answer == DeskAnswer.Go);
        }
    }

    private static void AddLaunch(ControlBoard board, LaunchCount count)
    {
        board.Add("Sequencer", new Control
        {
            Kind = SignalKind.Switch, Label = "Sequencer", Get = () => count.HasKey ? 1f : 0f, Set = value => count.TurnKey(value > 0.5f),
            GetText = () => count.HasKey ? "LAUNCH" : "HOLD", GetLock = () => count.KeyLock, Refused = count.RefuseKey, Turns = 0.25f
        });
        board.AddLamp("Sequencer", () => new Lamp(count.HasKey ? LampColor.Green : LampColor.Off));
        board.Add("Cover_Launch", new Control
        {
            OnlyByHand = true, Label = "Cover", Get = () => count.IsCoverOpen ? 1f : 0f, Set = value => count.LiftCover(value > 0.5f),
            GetText = () => count.IsCoverOpen ? "Open" : "Shut"
        });
        board.Add("Launch", new Control
        {
            Kind = SignalKind.Button, Label = "LAUNCH", Get = () => 0f, Set = _ => count.PressButton(),
            GetText = () => count.IsCommitted ? "The computer is counting" : "Ready", GetLock = () => count.ButtonLock, IsHidden = () => !count.IsCoverOpen
        });
        board.AddSwitch("Hold", "Hold the count", () => count.IsHeld, count.Hold, "The clock runs", "HOLD", () => count.HoldLock);
        board.AddSwitch("Auto", "Automatic", () => count.Hands.HasAutomatic, isOn => count.Hands.HasAutomatic = isOn);   // for logic, not on the desk
    }

    private static void AddGauges(ControlBoard board, LaunchCount count)
    {
        LaunchSite site = count.Site;
        LaunchSettings settings = count.Settings;
        Add("FuelPressure", "Hydrogen pressure", "bar", MostPressure, settings.Tanks.Hydrogen, () => site.Hydrogen);
        Add("OxygenPressure", "Oxygen pressure", "bar", MostPressure, settings.Tanks.Oxygen, () => site.Oxygen);
        Add("Wind", "Wind at the tower", "m/s", MostWind, new Vector2(0f, settings.Wind.Most), () => site.Wind);
        board.AddPercent("Filled", () => "Tanks, how full", () => site.Filled);
        board.AddNumber("Clock", () => "Time to lift-off", "s", 0f, settings.Count.From, () => count.Clock);
        board.AddNumber("Launches", () => "Launches", "", 0f, 100f, () => count.Launches);

        void Add(string name, string title, string unit, float most, Vector2 normal, Func<float> get)
        {
            board.AddReading(name, () => get() / most);
            board.AddNumber(name, () => title, unit, normal.x, normal.y, get);
        }
    }

    // What the computer does after the button
    private static void AddSequence(ControlBoard board, LaunchCount count)
    {
        LaunchCountSettings times = count.Settings.Count;
        AddStep("Water", times.Water);
        AddStep("Arms", times.Arms);
        AddStep("Ignition", times.Engines);
        AddStep("Thrust", times.Thrust);
        AddStep("Release", 0f);
        AddStep("Liftoff", -1f);

        void AddStep(string name, float at) =>
            board.AddLamp("Seq" + name, () => new Lamp(count.IsCommitted && count.Clock <= at ? LampColor.Green : LampColor.Off));
    }

    // At T-10 the blue light goes out and the red one comes on, until the rocket is gone
    private static void AddRoom(ControlBoard board, LaunchTask task)
    {
        LaunchCount count = task.Count;
        LaunchSettings settings = count.Settings;
        bool IsRed() => count.HasTrouble || (count.IsFlying ? count.FlightTime < settings.Flight.LeavesView : count.IsFull && count.Clock <= settings.Count.Button + 0.5f);
        float GetBlue() => !task.HasPower ? 0.05f : IsRed() ? 0f : 1f;
        float GetDesk() => !task.HasPower ? 0.1f : IsRed() ? 0.3f : 1f;
        float GetRed() => task.HasPower && IsRed() ? 1f : 0f;

        board.AddReading("Room", GetBlue);
        board.AddReading("Light_Room", GetBlue);
        board.AddReading("Light_Row", GetBlue);
        board.AddReading("Light_Desk", GetDesk);
        board.AddLamp("Glow_Alarm", () => new Lamp(GetRed() > 0f ? LampColor.Red : LampColor.Off));
        board.AddReading("Light_Alarm", GetRed);
        board.AddReading("Light_Fire", () => task.Fire * (0.85f + 0.15f * Mathf.Sin(task.Time * 17f)));
        board.AddReading("Vents", () => task.HasPower && !count.IsFlying && count.Site.Filled > 0f ? 0.6f + 0.4f * Mathf.Sin(task.Time * 0.9f) : 0f);   // the tanks boil all the time
        board.AddReading("Shutter", () => count.HasTrouble ? 1f : 0f);

        float GetHour() => task.Weather?.Clock.Hour ?? 12f;
        board.AddReading("Angle_ClockHour", () => Mathf.Repeat(GetHour() / 12f, 1f));
        board.AddReading("Angle_ClockMinute", () => Mathf.Repeat(GetHour(), 1f));

        board.AddReading("Sound_Rocket", () => task.Roar);
        board.AddReading("Sound_Alarm", () => count.HasTrouble && count.Alarms.IsLoud ? 1f : 0f);
        board.AddReading("Sound_Beep", () => count.IsCommitted && count.Clock > 0f && count.Clock <= settings.Count.Button ? 1f : 0f);   // one a second, from the clip
    }

    // The reels turn in jerks, now this one and then that one, and the lamps blink at random
    private static void AddComputer(ControlBoard board, LaunchTask task)
    {
        const int reels = 8, lamps = 16;
        for (int i = 1; i <= reels; i++)
        {
            int seed = i;
            board.AddReading($"Tape_{i:00}", () => task.HasPower && GetNoise(task.Time * 1.4f, seed) > 0.6f ? 0.35f : 0f);
        }
        for (int i = 1; i <= lamps; i++)
        {
            int seed = i * 31;
            board.AddLamp($"Computer_{i:00}", () => new Lamp(task.HasPower && GetNoise(task.Time * 3f, seed) > 0.5f ? LampColor.Amber : LampColor.Off));
        }
    }

    // Another number from 0 to 1 every time that time has passed a whole one
    private static float GetNoise(float time, int seed) => Mathf.Repeat(Mathf.Sin(Mathf.Floor(time) * 12.99f + seed * 78.23f) * 43758.55f, 1f);
}
