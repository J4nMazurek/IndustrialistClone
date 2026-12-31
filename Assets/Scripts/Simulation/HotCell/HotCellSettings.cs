using System;
using UnityEngine;

// The numbers of a hot cell with two manipulator arms. Metres and seconds. Places are measured in the gallery: x to the
// right, y up and z away from you, through the window.
[Serializable]
public class HotCellSettings
{
    [Serializable]
    public class Piece
    {
        public string Name;          // on the model
        public Vector3 Place;        // of its middle, on the tray
        [Min(0)] public int Slot;    // from 0
    }

    [Header("The arms")]
    [Tooltip("The right gripper at rest. The left one is its mirror image.")]
    public Vector3 HandRest = new(0.5f, 1.62f, 4.25f);
    [Tooltip("How far a gripper goes from there: to the other arm, and away from it.")]
    public Vector2 Side = new(1.64f, 0.6f);
    [Tooltip("Down and up.")]
    public Vector2 Height = new(0.46f, 0.6f);
    [Tooltip("To the window and away from it.")]
    public Vector2 Reach = new(0.44f, 0.44f);
    [Tooltip("How far a wrist turns to each side, in degrees.")]
    [Min(0f)] public float Turn = 90f;
    [Tooltip("The gripper goes this many times as far as the grip outside.")]
    [Min(0.1f)] public float Ratio = 2f;
    [Tooltip("Metres per second.")]
    [Min(0.1f)] public float HandSpeed = 2.4f;
    [Tooltip("Seconds it lags behind the grip. More = heavier.")]
    [Min(0.01f)] public float Lag = 0.09f;
    [Min(0.1f)] public float JawSpeed = 6f;
    [Tooltip("How far shut the jaws are around a piece.")]
    [Range(0f, 1f)] public float JawsOnPiece = 0.3f;
    [Tooltip("From the middle of a held piece up to the origin of the gripper.")]
    [Min(0f)] public float GripHeight = 0.145f;
    [Tooltip("Where an arm waits while the other one works: out, up.")]
    public Vector2 Aside = new(0.35f, 0.3f);

    [Header("The table")]
    [Tooltip("The middle of a piece that stands on it.")]
    public float PieceHeight = 1.1f;
    [Tooltip("The same, on the rings around the slots.")]
    public float RingHeight = 1.2f;
    [Tooltip("The part of the table with the slots, from the left front to the right back.")]
    public Rect SlotBlock = new(0.12f, 4.02f, 1.2f, 0.42f);
    [Tooltip("The tray.")]
    public Rect Tray = new(-0.98f, 3.95f, 0.72f, 0.54f);
    [Min(0f)] public float PieceSize = 0.17f;       // its height
    [Min(0f)] public float PieceWidth = 0.08f;
    [Tooltip("How far beside a piece the jaws still get it, and beside a slot a piece still slides in.")]
    [Min(0f)] public float PieceCatch = 0.06f;
    [Min(0f)] public float SlotCatch = 0.075f;
    [Tooltip("From higher than this a piece falls over and off the table.")]
    [Min(0f)] public float SafeDrop = 0.12f;
    public Vector3[] Slots = { new(0.34f, 1.1f, 4.23f), new(0.72f, 1.1f, 4.23f), new(1.1f, 1.1f, 4.23f) };
    public Piece[] Pieces =
    {
        new() { Name = "Piece_01", Place = new(-0.84f, 1.1f, 4.1f), Slot = 0 }, new() { Name = "Piece_02", Place = new(-0.62f, 1.1f, 4.1f), Slot = 2 },
        new() { Name = "Piece_03", Place = new(-0.4f, 1.1f, 4.1f), Slot = 1 }, new() { Name = "Piece_04", Place = new(-0.84f, 1.1f, 4.34f), Slot = 1 },
        new() { Name = "Piece_05", Place = new(-0.62f, 1.1f, 4.34f), Slot = 0 }, new() { Name = "Piece_06", Place = new(-0.4f, 1.1f, 4.34f), Slot = 2 }
    };

    [Header("Times")]
    [Tooltip("A good piece stays this long before the slot swallows it.")]
    [Min(0f)] public float ShowTime = 1.2f;
    [Min(0.1f)] public float SinkTime = 0.7f;
    [Tooltip("For the tray to go out, or to come in.")]
    [Min(0.1f)] public float TrayTime = 1.8f;
    [Tooltip("A piece on the floor stays this long before the sweeper takes it away.")]
    [Min(0f)] public float SweepTime = 5f;
    [Tooltip("After nobody touched an arm for this long, the machine sorts by itself again.")]
    [Min(0f)] public float WaitTime = 8f;

    [Header("By itself")]
    [Tooltip("Metres per second.")]
    [Min(0.1f)] public float AutomaticSpeed = 0.75f;
    [Tooltip("Height of the gripper while it carries something.")]
    public float CarryHeight = 1.56f;

    [Header("Extra")]
    [Tooltip("How much more of the first product every piece gives that a player sorts.")]
    [Min(0)] public int Bonus = 1;

    [Header("Radiation and pressure")]
    [Tooltip("Sv/h in the cell without pieces, and more for each one.")]
    public Vector2 CellDose = new(120f, 38f);
    [Tooltip("µSv/h in the gallery normally, and more with a piece as close to the glass as it goes.")]
    public Vector2 GalleryDose = new(0.8f, 18f);
    [Tooltip("The glass, seen from the gallery.")]
    public float GlassDistance = 3f;
    [Min(0f)] public float HighGalleryDose = 15f;
    [Tooltip("Pa, compared to the gallery.")]
    public float Pressure = -230f;
    [Tooltip("How much it goes up when the hatch opens for the tray.")]
    [Min(0f)] public float HatchPressure = 110f;
    [Min(0.1f)] public float PressureTime = 8f;
    public float HighPressure = -100f;
}
