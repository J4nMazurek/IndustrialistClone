using UnityEngine;

// Measures how much passes through a pipe network per second, from the counters of the network.
// Machines hand things over in bursts, so a count runs from one burst to the next. Otherwise machines with
// a slow job would make the picture stop and go.
public class FlowMeter
{
    private const float QuietBeforeBurst = 0.3f;   // seconds of nothing, so what comes next is a new burst

    // How long after the last burst things still count as moving: a bit longer than the next one should take
    private const float WaitFactor = 1.25f;
    private const float WaitExtra = 0.5f;      // seconds
    private const float ShortestWait = 1.5f;   // seconds

    public float Rate { get; private set; }   // per second

    public bool IsMoving => canMove && quietTime <
        Mathf.Clamp(period * WaitFactor + WaitExtra, ShortestWait, settings.LongestWait);

    private readonly PipeContentsSettings settings;
    private PipeNetwork network;
    private bool canMove;

    private long lastPutIn, lastTakenOut;       // the counters of the network
    private float putIn, takenOut, countTime;   // the current count

    private float period;   // seconds the last count took. 0 = there was none yet.
    private float quietTime = float.PositiveInfinity;   // seconds since something passed

    public FlowMeter(PipeContentsSettings settings) => this.settings = settings;

    public FlowMeter Copy() => (FlowMeter)MemberwiseClone();

    // What passes until the next Measure doesn't count
    public void Pause() => network = null;

    public void Measure(PipeNetwork current, float deltaTime)
    {
        if (network != current)   // the counters are new too
        {
            network = current;
            lastPutIn = current.PutIn;
            lastTakenOut = current.TakenOut;
        }
        canMove = current.HasSources || (current.HasTargets && current.Contents.Count > 0);
        float added = current.PutIn - lastPutIn;
        float removed = current.TakenOut - lastTakenOut;
        lastPutIn = current.PutIn;
        lastTakenOut = current.TakenOut;

        countTime += deltaTime;
        if (added <= 0f && removed <= 0f)
        {
            quietTime += deltaTime;
            return;
        }

        // The first burst can only be a guess. The second one tells how long a job of the machine takes.
        // If things pass all the time there is no start of a burst, so then a count just gets twice as long.
        bool isFirstBurst = period <= 0f || countTime > settings.LongestWait;
        if (isFirstBurst) FinishCount(Mathf.Max(added, removed), settings.ShortestCount);
        else if (countTime >= settings.ShortestCount &&
                 (quietTime > QuietBeforeBurst || countTime >= 2f * settings.ShortestCount))
            FinishCount(Mathf.Max(putIn, takenOut), countTime);
        putIn += added;
        takenOut += removed;
        quietTime = 0f;
    }

    private void FinishCount(float passed, float seconds)
    {
        Rate = passed / seconds;
        period = seconds;
        countTime = putIn = takenOut = 0f;
    }
}
