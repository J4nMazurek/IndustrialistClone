using UnityEngine;

// Burns any item. Nothing is left of it, and it gives nothing back.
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
            foreach (NodeState content in fire.Contents) World?.Air.Dump(content.Resource, content.Amount);
            fire.Clear();
            isBurning = true;
        }

        progress += deltaTime * Build.WorkSpeed / definition.BurnTime;
        if (progress < 1f) return;
        progress = 0f;
        isBurning = false;
    }
}
