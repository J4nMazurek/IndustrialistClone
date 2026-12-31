using UnityEngine;

public enum PieceState
{
    Gone,       // not in the cell
    Standing,   // on the tray or the table
    Held,
    Falling,    // straight down
    InSlot,
    Sinking,    // into the slot, it was right
    Tumbling,   // off the table
    OnFloor
}

// One glowing piece in a hot cell
public class CellPiece
{
    public HotCellSettings.Piece Info { get; }
    public PieceState State { get; private set; } = PieceState.Gone;
    public Vector3 Place { get; set; }       // of its middle
    public float Tilt { get; set; }          // in degrees, away from the window
    public float Since { get; set; }         // seconds in this state
    public int Slot { get; set; } = -1;      // it is in or above
    public bool IsByHand { get; set; }       // a player put it where it is
    public bool IsOnTray { get; set; }

    public bool IsHere => State != PieceState.Gone;
    public bool IsRight => State is PieceState.InSlot or PieceState.Sinking && Slot == Info.Slot;
    public bool IsWrong => State == PieceState.InSlot && Slot != Info.Slot;
    public bool CanBeTaken => State is PieceState.Standing or PieceState.InSlot;

    public CellPiece(HotCellSettings.Piece info)
    {
        Info = info;
        Place = info.Place;
    }

    public void Become(PieceState state)
    {
        State = state;
        Since = 0f;
    }
}
