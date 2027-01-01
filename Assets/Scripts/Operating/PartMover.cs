using UnityEngine;

// Moves one part of a model to a value from 0 to 1: a cap that slides, a handle that turns over, a needle, a wheel,
// or a glowing bar that gets longer.
public class PartMover
{
    private const float UsualRound = 270f;   // degrees of a knob or a needle from 0 to 1

    private readonly PartKind kind;
    private readonly Transform part;
    private readonly Vector3 restPosition;        // as in the model, which shows value 0
    private readonly Quaternion restRotation;
    private readonly Vector3 slide;               // from 0 to 1
    private readonly Quaternion turn;             // the same
    private readonly Vector3 axis;
    private readonly Vector3 hanging;             // from its origin to where a chain is fixed
    private readonly float turns;                 // of a hand wheel
    private readonly float round;                 // degrees of a knob or a needle
    private readonly Vector3 restScale;
    private readonly int length;                  // the side of a bar that grows: 0 = x, 1 = y, 2 = z

    public Transform Part => part;
    public float Shown { get; private set; }

    public PartMover(ModelPart info, Transform model, float turns = 1f)
    {
        kind = info.Kind;
        this.turns = kind == PartKind.Selector && info.Round > 0f ? info.Round / 360f : turns;
        round = info.Round > 0f ? info.Round : UsualRound;
        part = info.Part;
        restPosition = part.localPosition;
        restRotation = part.localRotation;
        restScale = part.localScale;

        // Everything is worked out in the space of its parent, so it goes along when that moves
        Vector3 origin = part.position;
        Vector3 tip = ToParent(model.TransformPoint(info.Tip) - origin);
        Vector3 end = ToParent(model.TransformPoint(info.End) - origin);
        slide = end;
        axis = tip.normalized;
        if (kind == PartKind.Chain)
        {
            axis = ToParent(model.forward).normalized;
            Bounds bounds = part.GetComponentInChildren<Renderer>().bounds;
            hanging = ToParent(Vector3.up * (bounds.max.y - origin.y));
        }
        turn = kind is PartKind.Switch or PartKind.Lever or PartKind.Cover or PartKind.Gate ? Quaternion.FromToRotation(tip, end) : Quaternion.identity;
        if (kind != PartKind.Glow) return;

        Shown = 1f;   // a bar is full in the model
        length = GetLongestSide(part.InverseTransformVector(model.TransformPoint(info.End) - origin));
    }

    private static int GetLongestSide(Vector3 direction)
    {
        int longest = 0;
        for (int i = 1; i < 3; i++)
            if (Mathf.Abs(direction[i]) > Mathf.Abs(direction[longest])) longest = i;
        return longest;
    }

    private Vector3 ToParent(Vector3 direction) =>
        part.parent != null ? part.parent.InverseTransformVector(direction) : direction;

    public void Show(float value)
    {
        if (value == Shown) return;
        Shown = value;
        switch (kind)
        {
            case PartKind.Switch:
            case PartKind.Lever:
            case PartKind.Cover:
            case PartKind.Gate:
                part.localRotation = Quaternion.SlerpUnclamped(Quaternion.identity, turn, value) * restRotation;
                break;
            case PartKind.Knob:
            case PartKind.Needle:
                part.localRotation = Quaternion.AngleAxis(value * round, axis) * restRotation;
                break;
            case PartKind.Wheel:
            case PartKind.Key:
            case PartKind.Selector:
            case PartKind.Spin:   // one that has a place instead of a speed, like the hands of a clock
                part.localRotation = Quaternion.AngleAxis(value * turns * 360f, axis) * restRotation;
                break;
            case PartKind.Glow:
                Vector3 scale = restScale;
                scale[length] *= value;
                part.localScale = scale;
                break;
            default:
                part.localPosition = restPosition + slide * value;
                break;
        }
    }

    // For something that hangs: it turns around its highest point
    public void Swing(float degrees)
    {
        Quaternion swing = Quaternion.AngleAxis(degrees, axis);
        Vector3 hangs = restPosition + hanging;
        part.localPosition = hangs + swing * (slide * Shown - hanging);
        part.localRotation = swing * restRotation;
    }

    // For something that keeps turning
    public void Turn(float degrees) => part.localRotation = Quaternion.AngleAxis(degrees, axis) * part.localRotation;

    // Goes there in a moment instead of at once. speed is how much per second.
    public void MoveTo(float value, float speed, float deltaTime) =>
        Show(Mathf.MoveTowards(Shown, value, speed * deltaTime));
}
