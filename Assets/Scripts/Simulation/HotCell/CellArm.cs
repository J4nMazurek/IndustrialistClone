using UnityEngine;

// One of the two arms in a hot cell. A hand, logic or the automatic says where it should go, and it follows with some
// weight. See HotCell for what it holds.
public class CellArm
{
    private readonly HotCellSettings settings;
    private readonly float way;      // 1 = the right one, -1 = the left one
    private Vector3 wanted;

    public bool IsRight => way > 0f;
    public Vector3 Rest { get; }
    public Vector3 Hand { get; private set; }     // the gripper
    public Vector3 Lowest { get; }                // how far it goes from its rest
    public Vector3 Highest { get; }
    [field: NotSaved] public bool IsHeld { get; set; }              // somebody has the grip
    public bool IsGripping { get; set; }          // the trigger
    public float WantedTurn { get; set; }         // from -1 to 1
    public float Turn { get; private set; }       // in degrees
    public float Jaws { get; private set; }       // 0 = open, 1 = shut
    public CellPiece Piece { get; set; }          // what it holds, or null
    public bool IsByHand { get; set; }            // a player moved it last

    // From its rest
    public Vector3 Wanted
    {
        get => wanted;
        set => wanted = Vector3.Max(Lowest, Vector3.Min(Highest, value));
    }

    public CellArm(HotCellSettings settings, bool isRight)
    {
        this.settings = settings;
        way = isRight ? 1f : -1f;
        Rest = new Vector3(settings.HandRest.x * way, settings.HandRest.y, settings.HandRest.z);
        Hand = Rest;
        Vector2 side = isRight ? new Vector2(-settings.Side.x, settings.Side.y) : new Vector2(-settings.Side.y, settings.Side.x);
        Lowest = new Vector3(side.x, -settings.Height.x, -settings.Reach.x);
        Highest = new Vector3(side.y, settings.Height.y, settings.Reach.y);
    }

    public void GoAside() => Wanted = new Vector3(settings.Aside.x * way, settings.Aside.y, 0f);

    public Vector3 GetNext(float deltaTime)
    {
        Vector3 target = Rest + Wanted;
        Vector3 next = Vector3.Lerp(Hand, target, 1f - Mathf.Exp(-deltaTime / settings.Lag));
        return Vector3.MoveTowards(Hand, next, settings.HandSpeed * deltaTime);
    }

    public void MoveTo(Vector3 place, float deltaTime)
    {
        Hand = place;
        Turn = Mathf.MoveTowards(Turn, Mathf.Clamp(WantedTurn, -1f, 1f) * settings.Turn, 240f * deltaTime);
        Jaws = Mathf.MoveTowards(Jaws, !IsGripping ? 0f : Piece != null ? settings.JawsOnPiece : 1f, settings.JawSpeed * deltaTime);
    }
}
