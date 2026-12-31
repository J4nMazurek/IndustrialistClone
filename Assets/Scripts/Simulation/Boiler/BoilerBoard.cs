using System;
using UnityEngine;
using static ControlBoard;

// What every wheel, lever, lamp and gauge in the boiler room does. The names are the ones on the model.
public static class BoilerBoard
{
    public static void AddTo(ControlBoard board, BoilerTask task)
    {
        AddControls(board, task.Boiler);
        AddGauges(board, task);
        AddLamps(board, task);
        AddRoom(board, task);
        BoilerManual.AddTexts(board, task.Boiler);
    }

    private static void AddControls(ControlBoard board, Boiler boiler)
    {
        BoilerControls controls = boiler.Controls;
        AddWheel("Coal", "Coal", () => controls.Coal, value => controls.Coal = value, () => $"{boiler.CoalFlow:0.0} t/h");
        AddWheel("Air", "Air", () => controls.Air, value => controls.Air = value, () => $"{boiler.AirFlow:0} t/h");
        AddLever("Fans", "Draught fans", () => controls.HasFans, isOn => controls.HasFans = isOn, () => null);
        AddLever("Oil", "Oil burners", () => controls.HasOil, isOn => controls.HasOil = isOn, () => boiler.OilLock);
        AddLever("Mills", "Coal mills", () => controls.HasMills, isOn => controls.HasMills = isOn, () => boiler.MillLock);
        board.AddButton("Stop", "Emergency stop", () => boiler.Stop("Somebody pressed the emergency stop"), () => boiler.IsStopped ? "Stopped" : "");
        board.Add("Whistle", new Control
        {
            Kind = SignalKind.Switch, Label = "Steam whistle", Get = () => boiler.IsWhistling ? 1f : 0f, Set = value => boiler.IsWhistling = value > 0.5f,
            Hold = _ => boiler.IsWhistling = true, GetText = () => "", GetLock = () => boiler.Pressure > 5f ? null : "There is no steam yet"
        });
        board.AddSwitch("Auto", "Automatic", () => boiler.Hands.HasAutomatic, isOn => boiler.Hands.HasAutomatic = isOn);   // for logic, not on the desk

        void AddWheel(string name, string label, Func<float> get, Action<float> set, Func<string> getText) => board.Add(name, new Control
        {
            Label = label, Get = get, GetText = () => $"{getText()}, {boiler.Hands.Text}", Turns = 3f,
            Set = value =>
            {
                boiler.Hands.Touch();
                set(value);
            }
        });

        void AddLever(string name, string label, Func<bool> get, Action<bool> set, Func<string> getLock) => board.AddSwitch(name, label, get, isOn =>
        {
            boiler.Hands.Touch();
            set(isOn);
        }, getLock: getLock);
    }

    private static void AddGauges(ControlBoard board, BoilerTask task)
    {
        Boiler boiler = task.Boiler;
        float fullSteam = boiler.Settings.Flow.FullSteam;
        Add("Pressure", 0f, 80f, () => boiler.Pressure, 0.5f);
        Add("Drum", -150f, 150f, () => boiler.DrumLevel, 2.5f);
        Add("SteamTemp", 0f, 600f, () => boiler.SteamTemperature, 0f);
        Add("SteamFlow", 0f, 250f, () => boiler.SteamFlow * fullSteam, 2f);
        Add("FeedFlow", 0f, 250f, () => boiler.FeedFlow * fullSteam, 2f);
        Add("CO2", 0f, 20f, () => boiler.CO2, 0.1f);
        Add("FlueTemp", 0f, 250f, () => boiler.FlueTemperature, 0f);
        Add("CoalFlow", 0f, 30f, () => boiler.CoalFlow, 0.12f);
        Add("Draught", -10f, 10f, () => boiler.Draught, 0.1f);
        Add("Smoke", 0f, 100f, () => boiler.Smoke, 0.6f);
        Add("AirFlow", 0f, 300f, () => boiler.AirFlow, 1.5f);
        board.AddReading("DrumWater", () => Mathf.InverseLerp(-150f, 150f, boiler.DrumLevel));

        // A real one is never dead still while the boiler works
        void Add(string name, float min, float max, Func<float> get, float trembles)
        {
            float speed = 2.3f + name.Length * 0.17f;
            board.AddReading(name, () => Mathf.InverseLerp(min, max, get() + (boiler.Noise(speed) - 0.5f) * 2f * trembles * Mathf.Clamp01(boiler.Fire)));
        }
    }

    private static void AddLamps(ControlBoard board, BoilerTask task)
    {
        Boiler boiler = task.Boiler;
        AddRunning("Coal", 4, LampColor.Amber, () => task.CoalWay);
        AddRunning("Air", 3, LampColor.White, () => task.AirWay);
        AddRunning("Water", 5, LampColor.Blue, () => task.WaterWay);
        AddRunning("Steam", 5, LampColor.Red, () => task.SteamWay);

        for (int i = 0; i < 4; i++)
        {
            int burner = i;
            board.AddLamp($"Flame_0{i + 1}", () => boiler.HasCoalFire || burner < boiler.OilBurners ? new Lamp(LampColor.Amber)
                : boiler.HasLostFlame ? new Lamp(LampColor.Red, true) : new Lamp(LampColor.Off));
        }
        board.AddLamp("Fans", () => !boiler.HasFans ? new Lamp(LampColor.Off) : boiler.IsPurged ? new Lamp(LampColor.Green) : new Lamp(LampColor.Amber, true));
        board.AddLamp("Oil", () => !boiler.Controls.HasOil ? new Lamp(LampColor.Off)
            : boiler.OilBurners == 4 ? new Lamp(LampColor.Green) : new Lamp(LampColor.Amber, true));
        board.AddLamp("Mills", () => new Lamp(!boiler.Controls.HasMills ? LampColor.Off : boiler.Supply.Coal > 0f ? LampColor.Green : LampColor.Amber, boiler.Supply.Coal <= 0f));
        board.AddLamp("GoodFire", () => new Lamp(boiler.IsGood ? LampColor.Green : LampColor.Off));

        // One light after the other, as fast as it flows
        void AddRunning(string name, int count, LampColor color, Func<float> getWay)
        {
            for (int i = 0; i < count; i++)
            {
                float place = (float)i / count;
                board.AddLamp($"{name}_0{i + 1}", () => new Lamp(getWay() > 0f && Mathf.Repeat(getWay() - place, 1f) < 1.5f / count ? color : LampColor.Off));
            }
        }
    }

    private static void AddRoom(ControlBoard board, BoilerTask task)
    {
        Boiler boiler = task.Boiler;
        float GetHour() => task.Place?.Weather.Clock.Hour ?? 12f;
        board.AddReading("Angle_ClockHour", () => Mathf.Repeat(GetHour() / 12f, 1f));
        board.AddReading("Angle_ClockMinute", () => Mathf.Repeat(GetHour(), 1f));

        // The fire behind the window. Its colour goes from too little air over just right to too much.
        board.AddReading("Fire", () => boiler.HasCoalFire ? Mathf.Clamp01(0.25f + boiler.Fire * 0.75f) : 0f);
        board.AddReading("Burners", () => boiler.OilBurners * 0.25f);
        board.AddReading("Fire_Color", () => GetFireColor(boiler));
        board.AddReading("Light_Fire", () => Mathf.Max(boiler.HasCoalFire ? 0.2f + boiler.Fire : 0f, boiler.OilBurners * 0.07f) * (0.8f + 0.4f * boiler.Noise(5f)));

        // Outside, see the Effects on its definition
        board.AddReading("StackSmoke", () => Mathf.Clamp01((boiler.Smoke - 15f) / 45f) * 3f);
        board.AddReading("SafetyValves", () => boiler.IsValveOpen ? 6f : 0f);
        board.AddReading("WhistleSteam", () => boiler.IsWhistling ? 3f : 0f);

        board.AddReading("Sound_Hum", () => Mathf.Max(boiler.AirFlow / boiler.Settings.Flow.Air.y * 0.7f, boiler.Fire * 0.8f));
        board.AddReading("Sound_Alarm", () => boiler.Alarms.IsLoud ? 1f : 0f);
        board.AddReading("Sound_Whistle", () => boiler.IsWhistling ? 1f : 0f);
        board.AddReading("Sound_Steam", () => boiler.IsValveOpen ? 1f : 0f);
    }

    // 0 = dark and sooty, 0.5 = bright yellow, 1 = thin and blue
    private static float GetFireColor(Boiler boiler)
    {
        if (!boiler.HasCoalFire) return 0.5f;   // the oil burners always look the same
        BoilerFireSettings fire = boiler.Settings.Fire;
        float best = fire.LeastAir * fire.MostCO2 / ((fire.GoodCO2.x + fire.GoodCO2.y) * 0.5f);
        float off = boiler.AirPerCoal - best;
        return 0.5f + (off < 0f ? Mathf.Max(off / 6f, -0.5f) : Mathf.Min(off / 10f, 0.5f));
    }
}
