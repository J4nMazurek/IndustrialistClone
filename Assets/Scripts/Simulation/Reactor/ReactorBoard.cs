using System;
using UnityEngine;
using static ControlBoard;

// What every button, lever, lamp and gauge in the reactor building does. The names are the ones on the model.
public static class ReactorBoard
{
    private const string AutoLock = "Automatic is in control";
    private static readonly string[] groupNames = { "A", "B", "C", "D" };

    public static ControlBoard Create(ReactorTask task)
    {
        ControlBoard board = new();
        Reactor reactor = task.Reactor;
        AddRods(board, reactor);
        AddPumps(board, reactor);
        AddWater(board, reactor);
        AddSafety(board, reactor);
        AddReadings(board, task);
        ReactorManual.AddTexts(board, task);
        board.AddSwitch("Lights", "Room lights", () => task.HasRoomLights, isOn => task.HasRoomLights = isOn);
        return board;
    }

    private static Func<string> LockedByAuto(Reactor reactor) => () => reactor.Autopilot.IsOn ? AutoLock : null;

    private static void AddRods(ControlBoard board, Reactor reactor)
    {
        ReactorRods rods = reactor.Rods;
        float step = 2f / reactor.Settings.Rods.Steps;
        string GetLock()
        {
            if (reactor.Autopilot.IsOn) return AutoLock;
            return reactor.IsStopped ? "Press RESET first" : null;
        }

        for (int i = 0; i < ReactorRods.Groups; i++)
        {
            int group = i;
            board.Add("Rods" + groupNames[i], new Control
            {
                Label = $"Rod bank {groupNames[i]}",
                Get = () => 0f,
                Set = _ => rods.Choose(group, !rods.IsChosen(group)),
                GetText = () => rods.IsChosen(group) ? "Follows the slider" : "Stays where it is",
                GetLock = LockedByAuto(reactor)
            });
            board.AddLamp("Rods" + groupNames[i], () => new Lamp(rods.IsChosen(group) ? LampColor.Green : LampColor.Off));
            board.AddReading("Rods" + groupNames[i], () => rods.GetPosition(group));
        }

        board.Add("Rods", new Control
        {
            Label = "Rods out", Get = () => rods.Target, Set = rods.SetTarget, Step = step, GetText = RodText, GetLock = GetLock
        });
        board.AddButton("RodsDown", "Rods 2 steps in", () => rods.SetTarget(rods.Target - step), RodText, GetLock);
        board.AddButton("RodsUp", "Rods 2 steps out", () => rods.SetTarget(rods.Target + step), RodText, GetLock);
        string RodText() => $"{rods.ToSteps(rods.Target)} steps";
    }

    private static void AddPumps(ControlBoard board, Reactor reactor)
    {
        for (int i = 0; i < reactor.Pumps.Length; i++)
        {
            ReactorPump pump = reactor.Pumps[i];
            string name = $"Pump_0{i + 1}";
            string label = $"Pump {i + 1}";
            board.AddSwitch(name, label, () => pump.IsOn, isOn => pump.IsOn = isOn, getLock: LockedByAuto(reactor));
            board.Add("Slider_" + name, new Control
            {
                Label = label + " speed", Get = () => pump.Target, Set = value => pump.Target = value, GetLock = LockedByAuto(reactor)
            });
            board.AddLamp(name, () => pump.IsTripped ? new Lamp(LampColor.Red, true)
                : pump.HasTrouble || pump.Heat > 0.6f ? new Lamp(LampColor.Amber, true)
                : new Lamp(pump.IsOn && pump.Speed > 0.01f ? LampColor.Green : LampColor.Off));
            board.AddReading(name, () => pump.Speed);
        }
    }

    private static void AddWater(ControlBoard board, Reactor reactor)
    {
        ReactorWater water = reactor.Water;
        Func<string> isLocked = LockedByAuto(reactor);

        board.AddSwitch("Heater", "Heaters", () => water.HasHeaters, isOn => water.HasHeaters = isOn, getLock: isLocked);
        board.AddLamp("Heater", () => new Lamp(water.IsHeating ? LampColor.Amber : LampColor.Off));
        board.AddSwitch("Spray", "Pressure spray", () => water.HasSpray, isOn => water.HasSpray = isOn, getLock: isLocked);
        board.AddLamp("Spray", () => new Lamp(water.HasSpray ? LampColor.Blue : LampColor.Off));
        board.Add("Relief", new Control
        {
            Label = "Relief valve", Get = () => water.IsReliefOpen ? 1f : 0f, Set = value => water.WantsRelief = value > 0.5f,
            Hold = _ => water.WantsRelief = true, GetText = () => water.IsReliefOpen ? "Open" : "Hold to open", GetLock = isLocked
        });

        AddValve("Feed", "Feed valve", () => water.Feed, value => water.Feed = value);
        AddValve("Boron", "Boron in", () => water.BoronIn, value => water.BoronIn = value);
        AddValve("Dilute", "Boron out", () => water.BoronOut, value => water.BoronOut = value);
        board.AddLamp("Feed", () => new Lamp(water.Feed > 0.01f ? LampColor.Blue : LampColor.Off));

        void AddValve(string name, string label, Func<float> get, Action<float> set) =>
            board.Add(name, new Control { Label = label, Get = get, Set = set, GetLock = isLocked });
    }

    private static void AddSafety(ControlBoard board, Reactor reactor)
    {
        ReactorAutopilot autopilot = reactor.Autopilot;
        board.AddSwitch("Auto", "Control", () => autopilot.IsOn, autopilot.Switch, "By hand", "Automatic");
        board.AddLamp("Auto", () => new Lamp(autopilot.IsOn ? LampColor.Green : LampColor.Off));
        board.Add("Power", new Control
        {
            Label = "Automatic holds", Get = () => autopilot.Knob, Set = value => autopilot.Knob = value,
            GetText = () => $"{autopilot.SetPower * 100f:0} % power"
        });
        board.AddSwitch("Protection", "Automatic scram", () => reactor.HasProtection, reactor.SwitchProtection, "OFF. Dangerous",
            getLock: LockedByAuto(reactor));

        board.AddButton("Scram", "SCRAM, the emergency stop", reactor.StopByHand, () => reactor.IsStopped ? "Stopped" : "Always works");
        board.AddLamp("Scram", () => new Lamp(reactor.IsStopped ? LampColor.Red : LampColor.Off, true));
        board.AddButton("Reset", "Reset after a scram", () => reactor.TryReset(),
            () => reactor.IsStopped ? "Ready" : "Nothing to reset",
            () => !reactor.IsStopped || reactor.CanReset ? null : GetResetProblem(reactor));
        board.AddButton("Silence", "Silence alarms", reactor.Alarms.Silence);

        board.Add("Repair", new Control
        {
            Label = "Repair the core", Get = () => reactor.Repaired, Set = _ => { }, Hold = reactor.Repair,
            GetText = () => $"{reactor.Repaired:0%} done", GetLock = () => GetRepairProblem(reactor)
        });
    }

    private static string GetResetProblem(Reactor reactor)
    {
        if (reactor.IsBroken) return "The core has to be repaired first";
        if (!reactor.HasPower) return "There is no electricity";
        return reactor.Rods.AreIn ? reactor.Alarms.FindStopReason() : "Wait until the rods are in";
    }

    private static string GetRepairProblem(Reactor reactor)
    {
        if (reactor.Damage <= 0f) return "The core is fine";
        if (!reactor.IsStopped) return "Stop the reactor first";
        return reactor.CanRepair ? null : $"Too hot, {reactor.Core.FuelTemperature:0} °C. Wait";
    }

    private static void AddReadings(ControlBoard board, ReactorTask task)
    {
        Reactor reactor = task.Reactor;
        ReactorWater water = reactor.Water;
        board.AddReading("Pressure", () => water.Pressure / 20f);
        board.AddReading("Level", () => water.Level / 1.25f);
        // Its lamps, see RoomLights
        board.AddReading("Light_Room", () => reactor.HasPower && task.HasRoomLights ? 1f : 0.08f);
        board.AddReading("Light_Desk", () => reactor.HasPower ? 1f : 0.3f);
        foreach (string place in new[] { "Hall", "Pumps", "Stairs", "Outside" })
            board.AddReading("Light_" + place, () => reactor.HasPower ? 1f : 0.08f);
        board.AddReading("Light_Pool", () => Mathf.Clamp01(0.05f + Mathf.Sqrt(reactor.Core.Heat)));
        board.AddReading("Light_Alarm", () => reactor.Alarms.IsLoud || reactor.IsStopped ? 1f : 0f);

        // And its sounds, see RoomSounds
        board.AddReading("Sound_Hum", () => reactor.Flow);
        board.AddReading("Sound_Alarm", () => reactor.Alarms.IsLoud ? 1f : 0f);

        // How strong the blue glows
        board.AddReading("Core", () => Mathf.Clamp(0.04f + Mathf.Sqrt(reactor.Core.Heat), 0f, 1.4f));
        board.AddReading("Water", () => Mathf.Clamp(0.04f + Mathf.Sqrt(reactor.Core.Heat), 0f, 1.4f));
    }
}
