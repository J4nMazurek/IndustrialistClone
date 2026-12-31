using System;
using UnityEngine;

// Sorts the pieces when nobody does. It only uses what a player has too: the two arms with their triggers and the button
// for the next tray, so logic can take its place later.
public class HotCellAutomatic
{
    private const float Close = 0.03f;
    private const float MostTime = 12f;   // for one piece, and then it starts anew

    private readonly HotCell cell;
    private readonly HotCellSettings settings;
    private CellArm arm;
    private CellPiece piece;
    private float busy;    // seconds with this piece
    private float rest;    // seconds until it goes on

    public HotCellAutomatic(HotCell cell)
    {
        this.cell = cell;
        settings = cell.Settings;
    }

    // Somebody took over
    public void Stop() => (arm, piece) = (null, null);

    public void GoHome()
    {
        Stop();
        foreach (CellArm one in cell.Arms)
            if (!one.IsHeld) one.Wanted = Vector3.zero;
    }

    public void Tick(float deltaTime)
    {
        rest -= deltaTime;
        if (rest > 0f || cell.IsTrayMoving) return;
        if (piece == null && !TryChoose())
        {
            GoHome();
            if (cell.IsEmpty) cell.NextTray();
            return;
        }
        busy += deltaTime;
        if (busy > MostTime || (arm.Piece == null && !piece.CanBeTaken))
        {
            Stop();
            return;
        }
        if (arm.Piece == piece) Bring(deltaTime);
        else Fetch(deltaTime);
    }

    private bool TryChoose()
    {
        // First what an arm still holds
        arm = Array.Find(cell.Arms, one => one.Piece != null);
        piece = arm?.Piece ?? Array.Find(cell.Pieces, one => (one.State == PieceState.Standing || one.IsWrong) && cell.IsFree(one.Info.Slot))
            ?? Array.Find(cell.Pieces, one => one.IsWrong);
        if (piece == null) return false;
        arm ??= cell.Arms[piece.Info.Slot == 0 ? 0 : 1];
        foreach (CellArm one in cell.Arms)
        {
            one.IsByHand = false;
            one.WantedTurn = 0f;
            if (one != arm) one.GoAside();
        }
        busy = 0f;
        return true;
    }

    private void Fetch(float deltaTime)
    {
        Vector3 place = cell.GetPlace(piece);
        float low = place.y + settings.GripHeight;
        bool isAbove = IsAbove(place), isDown = arm.Hand.y < low + Close;
        if (!isAbove) arm.IsGripping = false;
        Go(new Vector3(place.x, isAbove ? low : settings.CarryHeight, place.z), isAbove, deltaTime);
        if (isAbove && isDown) arm.IsGripping = true;
    }

    private void Bring(float deltaTime)
    {
        arm.IsGripping = true;
        // Is another one in the way? Then it goes back on the tray first
        Vector3 slot = cell.IsFree(piece.Info.Slot) ? settings.Slots[piece.Info.Slot] : cell.GetFreeTrayPlace();
        float low = slot.y + settings.GripHeight;
        bool isAbove = IsAbove(slot);
        Go(new Vector3(slot.x, isAbove ? low : settings.CarryHeight, slot.z), isAbove, deltaTime);
        if (!isAbove || arm.Hand.y > low + Close) return;
        arm.IsGripping = false;
        arm.Wanted = new Vector3(arm.Wanted.x, settings.CarryHeight - arm.Rest.y, arm.Wanted.z);
        rest = 0.5f;
        Stop();
    }

    private bool IsAbove(Vector3 place) => new Vector2(arm.Hand.x - place.x, arm.Hand.z - place.z).magnitude < Close;

    // First up, then to the side, then down
    private void Go(Vector3 to, bool isAbove, float deltaTime)
    {
        if (!isAbove && arm.Hand.y < settings.CarryHeight - Close) to = new Vector3(arm.Rest.x + arm.Wanted.x, to.y, arm.Rest.z + arm.Wanted.z);
        float speed = settings.AutomaticSpeed * (isAbove ? 0.8f : 1f);
        arm.Wanted = Vector3.MoveTowards(arm.Wanted, to - arm.Rest, speed * deltaTime);
    }
}
