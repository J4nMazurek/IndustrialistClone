using System;
using UnityEngine;
using static ControlBoard;

// What the arms, lamps and gauges in the gallery of a hot cell do. The names are the ones on the model.
// An arm is a switch that says somebody holds it, a number for each way it moves, and its trigger.
public static class HotCellBoard
{
    private const float MostCellDose = 500f, MostGalleryDose = 25f, LowestPressure = -500f;   // on the gauges

    public static void AddTo(ControlBoard board, HotCellTask task)
    {
        HotCell cell = task.Cell;
        AddArm(board, task, cell.Arms[0], "Hand_L", "Left arm");
        AddArm(board, task, cell.Arms[1], "Hand_R", "Right arm");
        board.AddButton("Tray", "Next tray", cell.NextTray, getLock: () => task.TrayLock);
        AddGauges(board, task);
        for (int i = 0; i < cell.Sorted.Length; i++)
        {
            int slot = i, pieces = Array.FindAll(cell.Pieces, piece => piece.Info.Slot == slot).Length;
            // It blinks until all of this colour are done
            board.AddLamp($"Sorted_0{i + 1}", () => cell.Sorted[slot] == 0 ? new Lamp(LampColor.Off) : new Lamp(LampColor.Green, cell.Sorted[slot] < pieces));
            board.AddLamp($"Slot_0{i + 1}", () => GetSlotLamp(cell, slot));
        }
        AddRoom(board, task);
        AddTexts(board, task.Settings);
    }

    private static void AddArm(ControlBoard board, HotCellTask task, CellArm arm, string name, string label)
    {
        board.Add(name, new Control
        {
            Kind = SignalKind.Switch, Label = label, OnlyByHand = true, Get = () => arm.IsHeld ? 1f : 0f, Set = value => task.Hold(arm, value > 0.5f),
            GetText = () => arm.Piece != null ? "Holds a piece" : ""
        });
        Vector3 range = arm.Highest - arm.Lowest;
        void AddWay(string way, string text, int axis) => board.Add($"{name}_{way}", new Control
        {
            Label = $"{label}, {text}", Unit = "m", Most = range[axis], Get = () => (arm.Wanted[axis] - arm.Lowest[axis]) / range[axis],
            Set = value =>
            {
                Vector3 wanted = arm.Wanted;
                wanted[axis] = arm.Lowest[axis] + value * range[axis];
                arm.Wanted = wanted;
                task.Touch(arm);
            }
        });
        AddWay("Side", "to the right", 0);
        AddWay("Height", "up", 1);
        AddWay("Reach", "away", 2);
        board.Add($"{name}_Turn", new Control
        {
            Label = $"{label}, wrist", Get = () => arm.WantedTurn * 0.5f + 0.5f,
            Set = value =>
            {
                arm.WantedTurn = value * 2f - 1f;
                task.Touch(arm);
            }
        });
        board.AddSwitch($"{name}_Grip", $"{label}, gripper", () => arm.IsGripping, isShut =>
        {
            arm.IsGripping = isShut;
            task.Touch(arm);
        }, "Open", "Shut");
    }

    private static void AddGauges(ControlBoard board, HotCellTask task)
    {
        HotCell cell = task.Cell;
        board.AddReading("CellDose", () => cell.CellDose / MostCellDose);
        board.AddReading("GalleryDose", () => cell.GalleryDose / MostGalleryDose);
        board.AddReading("CellPressure", () => 1f - cell.Pressure / LowestPressure);
        board.AddNumber("DoseInCell", () => "Dose in the cell", "Sv/h", 0f, MostCellDose, () => cell.CellDose);
        board.AddNumber("DoseInGallery", () => "Dose in the gallery", "µSv/h", 0f, MostGalleryDose, () => cell.GalleryDose);
        board.AddNumber("PressureInCell", () => "Pressure in the cell", "Pa", LowestPressure, 0f, () => cell.Pressure);
        board.AddNumber("SortedByHand", () => "Pieces sorted by hand", "", 0f, 1000f, () => task.SortedByHand);
    }

    private static Lamp GetSlotLamp(HotCell cell, int slot)
    {
        foreach (CellPiece piece in cell.Pieces)
        {
            if (piece.Slot != slot) continue;
            if (piece.IsWrong) return new Lamp(LampColor.Red, true);
            if (piece.IsRight) return new Lamp(LampColor.Green);
        }
        return new Lamp(LampColor.Off);
    }

    private static void AddRoom(ControlBoard board, HotCellTask task)
    {
        float GetHour() => task.Place?.Weather.Clock.Hour ?? 12f;
        board.AddReading("Angle_ClockHour", () => Mathf.Repeat(GetHour() / 12f, 1f));
        board.AddReading("Angle_ClockMinute", () => Mathf.Repeat(GetHour(), 1f));
        board.AddReading("Sound_Hum", () => 0.35f);   // the fans that keep the pressure low
        board.AddReading("Sound_Alarm", () => task.Alarms.IsLoud ? 0.5f : 0f);
    }

    // The numbers in the procedure
    private static void AddTexts(ControlBoard board, HotCellSettings settings)
    {
        void Add(string name, float value) => board.AddText(name, () => HUDTexts.Number(value));
        Add("Bonus", settings.Bonus);
        Add("Pieces", settings.Pieces.Length);
        Add("TrayTime", settings.TrayTime * 2f);
        Add("HighPressure", settings.HighPressure);
        Add("HighDose", settings.HighGalleryDose);
        Add("WaitTime", settings.WaitTime);
        Add("Ratio", settings.Ratio);
    }
}
