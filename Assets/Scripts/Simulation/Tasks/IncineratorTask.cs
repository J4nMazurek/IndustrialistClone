using UnityEngine;

// Burns any item. Nothing is left of it but smoke, and for some of them that is very dirty.
public class IncineratorTask : BuildTask
{
    public Stock Waiting { get; } = new();   // for the next fire
    public int Capacity => Build.GetInputCapacity(0);
    public float PerSecond => definition.ItemsPerFire / definition.BurnTime;

    public override float Progress => progress;
    public override float JobTime => definition.BurnTime;

    private readonly IncineratorTaskDefinition definition;
    private readonly Stock fire = new();   // only for a moment, to see what is in it
    private bool isBurning;
    private float progress;   // 0 to 1
    private float dirt;       // % that this fire adds to the air, evenly while it burns

    public IncineratorTask(Build build, IncineratorTaskDefinition definition) : base(build) => this.definition = definition;

    public override BuildStatus Status
    {
        get
        {
            if (!isBurning && Waiting.Amount == 0) return BuildStatus.MissingInput;
            if (LacksPower) return BuildStatus.NoPower;
            return isBurning ? BuildStatus.Working : BuildStatus.Ready;
        }
    }

    public override bool ThrowsAway => true;
    public override float Dirt => Status == BuildStatus.Working ? Air.ToMachine(dirt * Build.WorkSpeed / definition.BurnTime) : 0f;

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        int accepted = Mathf.Clamp(Capacity - Waiting.Amount, 0, amount);
        Waiting.Add(resource, accepted, temperature);
        return accepted;
    }

    public override void AddTo(ControlBoard board)
    {
        board.AddPercent("Level", () => "Waiting to burn", () => (float)Waiting.Amount / Capacity);
        board.AddPercent("Progress", () => "Progress", () => Progress);
    }

    public override void Tick(float deltaTime)
    {
        if (Status is not (BuildStatus.Working or BuildStatus.Ready)) return;
        if (!isBurning)
        {
            Waiting.MoveTo(fire, definition.ItemsPerFire);
            dirt = 0f;
            foreach (NodeState content in fire.Contents) dirt += Air.GetDirt(content.Resource, content.Amount);
            fire.Clear();
            isBurning = true;
        }

        float burnt = Mathf.Min(deltaTime * Build.WorkSpeed / definition.BurnTime, 1f - progress);
        World?.Air.Dump(dirt * burnt);
        progress += burnt;
        if (progress < 0.9999f) return;   // many small steps don't add up to exactly 1
        progress = 0f;
        isBurning = false;
    }
}
