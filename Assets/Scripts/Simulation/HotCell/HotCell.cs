using System;
using UnityEngine;

// A hot cell: two arms, a tray with glowing pieces and a slot for each colour. Plain C#, it knows nothing of its building.
// Everything has a place from before the last step and one from now, so it can be drawn smoothly in between.
public class HotCell
{
    // What has to be drawn
    public class Pose
    {
        public readonly Vector3[] Hands = new Vector3[2];
        public readonly float[] Turns = new float[2], Jaws = new float[2];
        public readonly Vector3[] Pieces;
        public readonly float[] Tilts;
        public float Tray;   // 0 = on the table, 1 = outside

        public Pose(int pieces)
        {
            Pieces = new Vector3[pieces];
            Tilts = new float[pieces];
        }
    }

    private const float Gravity = 9.8f, TumbleTime = 0.75f, FloorHeight = 0.05f, FrontEdge = 3.5f, SweepWall = -3.9f, SweepSpeed = 1.1f;
    public const float TrayWay = -2.6f;   // metres to the hatch
    private const float Pull = 0.25f;      // the gripper finds the middle of a piece or slot from this high above it

    private readonly HotCellSettings settings;
    private float hatch;          // how much the pressure is up because of it
    private float time;
    private bool isTrayGoing, isTrayComing;

    public HotCellSettings Settings => settings;
    public CellArm[] Arms { get; }                 // left, right
    public CellPiece[] Pieces { get; }
    public int[] Sorted { get; } = new int[3];     // of this tray, for each slot
    public float Tray { get; private set; } = 1f;
    public Pose Before { get; private set; }
    public Pose Now { get; private set; }
    public int Steps { get; private set; }
    public float StepTime { get; private set; } = 0.1f;

    // How often it happened, for the sounds
    public int Grips { get; private set; }
    public int Drops { get; private set; }
    public int Right { get; private set; }
    public int Wrong { get; private set; }
    public int Hatches { get; private set; }

    public event Action<CellPiece> PieceSorted;

    public bool IsTrayMoving => isTrayGoing || isTrayComing;
    public bool HasDropped => Array.Exists(Pieces, piece => piece.State is PieceState.OnFloor or PieceState.Tumbling);
    public bool HasWrong => Array.Exists(Pieces, piece => piece.IsWrong);
    public bool IsEmpty => !Array.Exists(Pieces, piece => piece.IsHere);
    public float CellDose => settings.CellDose.x + settings.CellDose.y * Array.FindAll(Pieces, piece => piece.IsHere).Length;
    public float Pressure => settings.Pressure + hatch + Mathf.Sin(time * 0.7f) * 4f + Mathf.Sin(time * 2.9f) * 2f;

    public float GalleryDose
    {
        get
        {
            float closest = settings.HandRest.z - settings.Reach.x - settings.GlassDistance, dose = settings.GalleryDose.x;
            foreach (CellArm arm in Arms)
                if (arm.Piece != null) dose += settings.GalleryDose.y * Mathf.Pow(closest / Mathf.Max(closest, arm.Hand.z - settings.GlassDistance), 4f);
            return dose;
        }
    }

    public HotCell(HotCellSettings settings)
    {
        this.settings = settings;
        Arms = new[] { new CellArm(settings, false), new CellArm(settings, true) };
        Pieces = Array.ConvertAll(settings.Pieces, info => new CellPiece(info));
        Before = new Pose(Pieces.Length);
        Now = new Pose(Pieces.Length);
        Write(Before);
        Write(Now);
    }

    // ---- The tray ----

    public string TrayLock => IsTrayMoving ? "The tray is on its way"
        : Array.Exists(Pieces, piece => piece.State == PieceState.Held) ? "Put down what the arm holds first" : null;

    public void NextTray()
    {
        if (TrayLock != null) return;
        hatch += settings.HatchPressure;
        Hatches++;
        isTrayGoing = true;
    }

    private void MoveTray(float deltaTime)
    {
        if (!IsTrayMoving) return;
        Tray = Mathf.MoveTowards(Tray, isTrayGoing ? 1f : 0f, deltaTime / settings.TrayTime);
        if (isTrayGoing && Tray >= 1f)
        {
            isTrayGoing = false;
            isTrayComing = true;
            Array.Clear(Sorted, 0, Sorted.Length);
            foreach (CellPiece piece in Pieces)
            {
                if (piece.IsHere && !piece.IsOnTray) continue;   // it still stands on the table
                piece.Become(PieceState.Standing);
                piece.Place = piece.Info.Place;
                piece.Tilt = 0f;
                piece.Slot = -1;
                piece.IsOnTray = true;
                piece.IsByHand = false;
            }
        }
        else if (isTrayComing && Tray <= 0f) isTrayComing = false;
    }

    // ---- Every step ----

    public void Tick(float deltaTime)
    {
        (Before, Now) = (Now, Before);
        StepTime = deltaTime;
        time += deltaTime;
        hatch *= Mathf.Exp(-deltaTime / settings.PressureTime);
        MoveTray(deltaTime);
        foreach (CellArm arm in Arms) Move(arm, deltaTime);
        foreach (CellPiece piece in Pieces) Move(piece, deltaTime);
        Write(Now);
        Steps++;
    }

    private void Move(CellArm arm, float deltaTime)
    {
        Vector3 place = arm.GetNext(deltaTime);
        FindMiddle(arm, ref place);
        place.y = Mathf.Max(place.y, GetLowest(arm, place));
        bool wasOpen = arm.Jaws < settings.JawsOnPiece;
        arm.MoveTo(place, deltaTime);
        if (arm.IsGripping && wasOpen && arm.Piece == null) TryTake(arm);
        if (arm.Piece == null) return;
        if (!arm.IsGripping)
        {
            LetGo(arm);
            return;
        }
        Vector3 held = arm.Hand + Vector3.down * settings.GripHeight;
        arm.Piece.Place = Vector3.MoveTowards(arm.Piece.Place, held, settings.HandSpeed * 1.5f * deltaTime);
    }

    // The last centimetres go by themselves, or nobody would get it in
    private void FindMiddle(CellArm arm, ref Vector3 place)
    {
        Vector3? middle = null;
        float grip = settings.PieceHeight + settings.GripHeight;
        if (arm.Piece != null)
        {
            if (TryGetFreeSlot(place, out int slot)) middle = settings.Slots[slot];
        }
        else if (!arm.IsGripping && TryGetPiece(place, settings.PieceCatch, out CellPiece piece)) middle = GetPlace(piece);
        if (middle is not { } to) return;
        float pull = 0.6f * Mathf.Clamp01(1f - (place.y - grip) / Pull);
        place.x = Mathf.Lerp(place.x, to.x, pull);
        place.z = Mathf.Lerp(place.z, to.z, pull);
    }

    // The gripper doesn't go through the table or a piece
    private float GetLowest(CellArm arm, Vector3 place)
    {
        float lowest = settings.PieceHeight;
        if (arm.Piece == null)
        {
            // Around a piece it can, but shut jaws stand on top of it
            if (settings.SlotBlock.Contains(new Vector2(place.x, place.z))) lowest += 0.01f;
            if (arm.Jaws > 0.5f && TryGetPiece(place, settings.PieceWidth * 0.8f, out _)) lowest += settings.PieceSize * 0.6f;
            return lowest + settings.GripHeight;
        }
        if (settings.SlotBlock.Contains(new Vector2(place.x, place.z)) && !TryGetFreeSlot(place, out _)) lowest = settings.RingHeight;
        if (TryGetPiece(place, settings.PieceWidth, out _)) lowest = settings.PieceHeight + settings.PieceSize;
        return lowest + settings.GripHeight;
    }

    private void TryTake(CellArm arm)
    {
        if (!TryGetPiece(arm.Hand, settings.PieceCatch, out CellPiece piece)) return;
        if (Mathf.Abs(arm.Hand.y - settings.GripHeight - piece.Place.y) > 0.075f) return;
        piece.Become(PieceState.Held);
        piece.Slot = -1;
        piece.IsOnTray = false;
        arm.Piece = piece;
        Grips++;
    }

    private void LetGo(CellArm arm)
    {
        CellPiece piece = arm.Piece;
        arm.Piece = null;
        piece.IsByHand = arm.IsByHand;
        Vector3 place = piece.Place;
        if (TryGetFreeSlot(place, out int slot) && place.y - settings.PieceHeight < Pull + 0.1f)
        {
            piece.Slot = slot;
            piece.Place = new Vector3(settings.Slots[slot].x, place.y, settings.Slots[slot].z);
            piece.Become(PieceState.Falling);
            return;
        }
        bool isOnSomething = TryGetPiece(place, settings.PieceWidth, out _) || settings.SlotBlock.Contains(new Vector2(place.x, place.z));
        if (isOnSomething || place.y - settings.PieceHeight > settings.SafeDrop)
        {
            piece.Become(PieceState.Tumbling);
            Drops++;
            return;
        }
        piece.Become(PieceState.Falling);
    }

    private void Move(CellPiece piece, float deltaTime)
    {
        piece.Since += deltaTime;
        switch (piece.State)
        {
            case PieceState.Falling:
                Vector3 place = piece.Place;
                place.y = Mathf.Max(settings.PieceHeight, place.y - Gravity * piece.Since * deltaTime);
                piece.Place = place;
                if (place.y <= settings.PieceHeight) Land(piece);
                break;
            case PieceState.InSlot when piece.IsRight && piece.Since >= settings.ShowTime:
                piece.Become(PieceState.Sinking);
                break;
            case PieceState.Sinking:
                piece.Place += Vector3.down * (settings.PieceSize * 1.15f * deltaTime / settings.SinkTime);
                if (piece.Since >= settings.SinkTime) piece.Become(PieceState.Gone);
                break;
            case PieceState.Tumbling:
                Tumble(piece, deltaTime);
                break;
            case PieceState.OnFloor when piece.Since >= settings.SweepTime:
                piece.Place += Vector3.left * (SweepSpeed * deltaTime);
                if (piece.Place.x < SweepWall) piece.Become(PieceState.Gone);
                break;
        }
    }

    private void Land(CellPiece piece)
    {
        if (piece.Slot < 0)
        {
            piece.Become(PieceState.Standing);
            piece.IsOnTray = Tray <= 0f && settings.Tray.Contains(new Vector2(piece.Place.x, piece.Place.z));
            return;
        }
        piece.Become(PieceState.InSlot);
        if (!piece.IsRight)
        {
            Wrong++;
            return;
        }
        Right++;
        Sorted[piece.Slot]++;
        PieceSorted?.Invoke(piece);
    }

    // Over the edge of the table, to the side of the window so you see it go
    private static void Tumble(CellPiece piece, float deltaTime)
    {
        float part = Mathf.Clamp01(piece.Since / TumbleTime);
        Vector3 place = piece.Place;
        place.z = Mathf.MoveTowards(place.z, FrontEdge, 1.5f * deltaTime);
        if (place.z < FrontEdge + 0.2f || piece.Since < 0.25f) place.y -= Gravity * piece.Since * 0.8f * deltaTime;
        place.y = Mathf.Max(place.y, place.z > FrontEdge + 0.2f ? 1.05f : FloorHeight);
        piece.Place = place;
        piece.Tilt = -90f * Mathf.SmoothStep(0f, 1f, part * 1.5f);
        if (place.y <= FloorHeight) piece.Become(PieceState.OnFloor);
    }

    // ---- What is where ----

    public Vector3 GetPlace(CellPiece piece) => piece.IsOnTray ? piece.Place + new Vector3(TrayWay * Tray, 0f, 0f) : piece.Place;

    public bool TryGetFreeSlot(Vector3 place, out int slot)
    {
        for (slot = 0; slot < settings.Slots.Length; slot++)
            if (GetDistance(place, settings.Slots[slot]) <= settings.SlotCatch) return IsFree(slot);
        slot = -1;
        return false;
    }

    public bool IsFree(int slot) =>
        !Array.Exists(Pieces, piece => piece.Slot == slot && piece.State is PieceState.InSlot or PieceState.Sinking);

    public Vector3 GetFreeTrayPlace()
    {
        HotCellSettings.Piece free = Array.Find(settings.Pieces, one => !TryGetPiece(one.Place, settings.PieceWidth, out _));
        return (free ?? settings.Pieces[0]).Place;
    }

    private bool TryGetPiece(Vector3 place, float distance, out CellPiece closest)
    {
        closest = null;
        foreach (CellPiece piece in Pieces)
        {
            float away = GetDistance(place, GetPlace(piece));
            if (!piece.CanBeTaken || away > distance) continue;
            closest = piece;
            distance = away;
        }
        return closest != null;
    }

    private static float GetDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private void Write(Pose pose)
    {
        for (int i = 0; i < Arms.Length; i++) (pose.Hands[i], pose.Turns[i], pose.Jaws[i]) = (Arms[i].Hand, Arms[i].Turn, Arms[i].Jaws);
        for (int i = 0; i < Pieces.Length; i++) (pose.Pieces[i], pose.Tilts[i]) = (GetPlace(Pieces[i]), Pieces[i].Tilt);
        pose.Tray = Tray;
    }
}
