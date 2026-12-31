using System;
using UnityEngine;
using static ControlBoard;

// What the sticks, buttons, lamps and the gauge in the cabin of the crane do. The names are the ones on the model.
// A stick is two controls, one for each way it leans, with 50 % as its middle.
public static class CraneBoard
{
    private const float MostTonnes = 60f;   // on the gauge

    public static void AddTo(ControlBoard board, CraneTask task)
    {
        Crane crane = task.Crane;
        AddStick(board, task, "Travel_Ahead", "Bridge", () => crane.Travel.y, value => crane.Travel = new Vector2(crane.Travel.x, value));
        AddStick(board, task, "Travel_Side", "Trolley", () => crane.Travel.x, value => crane.Travel = new Vector2(value, crane.Travel.y));
        AddStick(board, task, "Hoist_Ahead", "Hoist, away is down", () => -crane.Lift, value => crane.Lift = -value);
        board.Add("Horn", new Control
        {
            Kind = SignalKind.Button, Label = "Horn", Get = () => 0f, Set = value => task.IsHornOn = value > 0.5f, Hold = _ => task.IsHornOn = true, GetText = () => ""
        });
        board.AddSwitch("Magnet", "Magnet", () => crane.IsMagnetOn, crane.SwitchMagnet, getLock: () => crane.MagnetLock);
        board.AddButton("Stop", "Emergency stop", crane.Stop, () => crane.IsStopped ? "The brakes are on" : "");

        board.AddReading("Load", () => crane.Tonnes / MostTonnes);
        board.AddNumber("Tonnes", () => "Load on the hook", "t", 0f, MostTonnes, () => crane.Tonnes);
        board.AddNumber("Placed", () => "Parts placed", "", 0f, 100f, () => crane.Yard.Placed);
        board.AddOnOff("Parked", "Crane is parked", () => crane.IsParked);
        board.AddLamp("Magnet", () => new Lamp(crane.IsMagnetOn ? LampColor.Amber : LampColor.Off));
        board.AddLamp("Target", () => crane.IsAboveTarget ? new Lamp(LampColor.Green, crane.Now.Swing.magnitude > 0.12f) : new Lamp(LampColor.Off));

        board.AddReading("Gate", () => crane.IsParked && !task.IsDriven ? 1f : 0f);
        board.AddReading("Light_Work", () => task.CanRun ? crane.IsParked && !task.IsDriven ? 0.3f : 1f : 0f);
        board.AddReading("Sound_Drive", () => crane.DriveSpeed);
        board.AddReading("Sound_Hoist", () => crane.HoistSpeed);
        board.AddReading("Sound_Horn", () => task.IsHornOn ? 1f : 0f);
        board.AddReading("Sound_Alarm", () => crane.IsOverloaded ? 0.6f : 0f);
        AddTexts(board, task.Settings);
    }

    private static void AddStick(ControlBoard board, CraneTask task, string name, string label, Func<float> get, Action<float> set) => board.Add(name, new Control
    {
        Label = label, Get = () => get() * 0.5f + 0.5f, GetText = () => "",
        Set = value =>
        {
            set(value * 2f - 1f);
            task.Touch();
        }
    });

    private static void AddTexts(ControlBoard board, CraneSettings settings)
    {
        board.AddText("Saves", () => HUDTexts.Number(settings.Saves));
        board.AddText("SafeLoad", () => HUDTexts.Number(settings.SafeLoad));
        board.AddText("StopTime", () => HUDTexts.Number(settings.StopTime));
        board.AddText("WaitTime", () => HUDTexts.Number(settings.WaitTime));
    }
}
