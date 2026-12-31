using UnityEngine;

// The weight of a hand wheel. The hand pulls it round, it takes a moment to get going, and it turns on a little when the
// player lets go. ControlHand pulls, ControlPart turns it.
public class WheelMotion
{
    private const float TopSpeed = 1.5f;      // turns per second
    private const float Pull = 24f;           // how hard it follows the hand
    private const float SpeedUp = 14f;        // turns per second, per second
    private const float RunOut = 0.06f;       // seconds it goes on by itself
    private const float MostAhead = 0.08f;    // turns the hand can be ahead of it
    private const int ClicksPerTurn = 10;

    private readonly float turns;             // from closed to open
    private float ahead;                      // turns the hand still wants
    private float speed;                      // turns per second
    private Vector2 hand;                     // where the hand holds the rim, 1 = the edge
    private int lastClick;

    public bool HasClicked { get; private set; }   // since the last time somebody asked

    public WheelMotion(float turns)
    {
        this.turns = Mathf.Max(turns, 0.1f);
        Grab();
    }

    // At the top, so to the right is always open
    public void Grab() => hand = Vector2.up;

    // mouse is in rims of the wheel, isFromBehind if the player stands on the other side of it.
    // Only the part along the rim turns it, so circles work best.
    public void Drag(Vector2 mouse, bool isFromBehind)
    {
        float angle = Mathf.Atan2(hand.y * mouse.x - hand.x * mouse.y, 1f + Vector2.Dot(hand, mouse));   // clockwise
        hand = (hand + mouse).sqrMagnitude > 0.001f ? (hand + mouse).normalized : hand;
        Turn((isFromBehind ? -angle : angle) / (2f * Mathf.PI));
    }

    public void Turn(float more) => ahead = Mathf.Clamp(ahead + more, -MostAhead, MostAhead);

    // Only what it already has keeps it going
    public void LetGo() => ahead = 0f;

    // Returns the new value of the control, 0 to 1
    public float Move(float value, float deltaTime)
    {
        if (ahead != 0f) speed = Mathf.MoveTowards(speed, Mathf.Clamp(ahead * Pull, -TopSpeed, TopSpeed), SpeedUp * deltaTime);
        else speed *= Mathf.Exp(-deltaTime / RunOut);
        if (Mathf.Abs(speed) < 0.01f && Mathf.Abs(ahead) < 0.002f)
        {
            speed = ahead = 0f;
            return value;
        }

        float moved = speed * deltaTime;
        ahead = Mathf.Abs(moved) >= Mathf.Abs(ahead) ? 0f : ahead - moved;
        float next = Mathf.Clamp01(value + moved / turns);
        bool isAtEnd = next is 0f or 1f && next != value;
        if (next is 0f or 1f) speed = ahead = 0f;   // it doesn't go further

        int click = Mathf.FloorToInt(next * turns * ClicksPerTurn);
        HasClicked |= click != lastClick || isAtEnd;
        lastClick = click;
        return next;
    }

    public bool TakeClick()
    {
        bool hasClicked = HasClicked;
        HasClicked = false;
        return hasClicked;
    }
}
