using UnityEngine;
using static ControlBoard;

// What every switch, lamp and gauge in the blast cabin does. The names are the ones on the model.
public static class PitBoard
{
    private const float MostOhm = 50f;

    public static void AddTo(ControlBoard board, PitTask task)
    {
        AddControls(board, task);
        AddLamps(board, task.Blast);
        AddRoom(board, task);
        AddTexts(board, task.Blast);
    }

    private static void AddControls(ControlBoard board, PitTask task)
    {
        PitBlast blast = task.Blast;
        board.Add("Pattern", new Control
        {
            Label = "Pattern", Unit = "", Most = 2f, Stops = 3, Turns = 1f / 3f, Get = () => (int)blast.Pattern * 0.5f,
            Set = value => blast.SetPattern((BlastPattern)Mathf.RoundToInt(value * 2f)), GetText = () => BlastPatterns.GetName(blast.Pattern),
            GetLock = () => blast.IsArmed ? "Not while it is armed" : null
        });
        board.AddButton("Siren", "Siren", blast.PressSiren, () => blast.SirenText);
        board.Add("Test", new Control
        {
            Kind = SignalKind.Button, Label = "Circuit test", Get = () => 0f, Set = _ => blast.StopTest(), Hold = blast.Test, GetLock = () => blast.TestLock,
            GetText = () => blast.Needle > 0f ? $"{blast.Needle:0} ohm" : ""
        });
        board.AddSwitch("Cover_Arm", "Red cover", () => blast.IsCoverOpen, blast.SetCover, "Shut", "Open");
        board.Add("Key_Arm", new Control
        {
            Kind = SignalKind.Switch, Label = "Arming key", Turns = 0.25f, Get = () => blast.IsArmed ? 1f : 0f, Set = value => blast.SetKey(value > 0.5f),
            GetText = () => blast.IsArmed ? "Armed" : "Safe", GetLock = () => blast.KeyLock, Refused = blast.Refuse, IsHidden = () => !blast.IsCoverOpen
        });
        board.Add("Blast", new Control
        {
            Kind = SignalKind.Button, Label = "Blasting machine", Get = () => 0f, Set = _ => task.Fire(), GetText = () => "", GetLock = () => blast.FireLock, Refused = blast.Refuse
        });
        board.AddSwitch("Radio", "Radio", () => blast.IsRadioOn, isOn => blast.IsRadioOn = isOn,
            getLock: () => "The batteries are empty");   // until it has something to play
    }

    private static void AddLamps(ControlBoard board, PitBlast blast)
    {
        board.AddLamp("Clear", () => blast.IsClear ? new Lamp(LampColor.Green) : new Lamp(blast.IsClaimed ? LampColor.Green : LampColor.Off, true));
        board.AddLamp("Armed", () => new Lamp(blast.IsArmed ? LampColor.Red : LampColor.Off));
    }

    private static void AddRoom(ControlBoard board, PitTask task)
    {
        PitBlast blast = task.Blast;
        board.AddReading("Circuit", () => blast.Needle / MostOhm);
        board.AddReading("Fan", () => 0.9f);
        board.AddReading("Beacon", () => IsBeaconOn(blast) ? 0.4f : 0f);
        board.AddReading("Light_Beacon", () => IsBeaconOn(blast) ? 1f : 0f);
        board.AddReading("Light_Day", () => task.Place != null ? Mathf.Clamp01(task.Place.Weather.Sun * 1.4f) : 1f);
        board.AddReading("Sound_Siren", () => blast.Siren);
        board.AddReading("Sound_Alarm", () => blast.Alarms.IsLoud ? 0.5f : 0f);
        board.AddReading("Sound_Radio", () => blast.IsRadioOn ? blast.Siren > 0f ? 0.15f : 1f : 0f);
    }

    private static bool IsBeaconOn(PitBlast blast) => blast.IsArmed || blast.Siren > 0f;

    // The numbers in the handbook and on the card
    private static void AddTexts(ControlBoard board, PitBlast blast)
    {
        PitSettings settings = blast.Settings;
        void Add(string name, float value) => board.AddText(name, () => HUDTexts.Number(value));
        Add("Holes", BlastPatterns.Holes);
        Add("Bonus", settings.Bonus * 100f);
        Add("ClearTime", settings.ClearTime);
        Add("LowOhm", settings.GoodOhm.x);
        Add("HighOhm", settings.GoodOhm.y);
        Add("OpenOhm", settings.OpenOhm);
        Add("RepairTime", settings.RepairTime);
        Add("MisfireTime", settings.MisfireTime);
        Add("ArmedTime", settings.ArmedTime);
        Add("WaitTime", settings.Hands.WaitTime);
    }
}
