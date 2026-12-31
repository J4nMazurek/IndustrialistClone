using UnityEngine;

// Links the blast cabin of an open pit to its recipe. A job starts with a blast, so somebody in the cabin makes the next
// job wait just before that, and firing lets it go on. See PitAutomatic for how the lost time comes back.
public class PitTask : BuildTask
{
    private int blastedJob = -1, job;   // so every job goes off once
    private bool isBonusJob;

    public PitBlast Blast { get; }
    public override Alarms Alarms => Blast.Alarms;
    public World Place => World;

    public PitTask(Build build, PitSettings settings) : base(build) => Blast = new PitBlast(settings, build.InstanceID);

    private float JobSeconds => Build.ProductionProgress * Build.ActiveRecipe.Duration;
    private bool HasBlasted => blastedJob == job;

    public float JobLeft => Build.IsWorking ? Build.ActiveRecipe.Duration - JobSeconds : 0f;

    public override float JobSpeed
    {
        get
        {
            float time = JobSeconds;
            PitSettings settings = Blast.Settings;
            bool isBeforeBlast = !HasBlasted && time >= settings.FirstHole - 0.1f;
            return Blast.Automatic.GetSpeed(isBeforeBlast, time < settings.FirstHole + settings.BlastTime + 2f);
        }
    }

    public override void Tick(float deltaTime)
    {
        bool isAtBlast = Build.IsWorking && !HasBlasted && JobSeconds >= Blast.Settings.FirstHole - 0.1f;
        Blast.IsPitReady = isAtBlast;
        if (Build.GetStatus(out _) == BuildStatus.Working)
        {
            float speed = JobSpeed;
            Blast.Automatic.Tick(deltaTime, speed);
            if (isAtBlast && speed > 0f)
            {
                blastedJob = job;
                Blast.FireByItself();
            }
        }
        Blast.Tick(deltaTime);
    }

    // The handle is down
    public void Fire()
    {
        if (!Blast.Fire()) return;
        blastedJob = job;
        isBonusJob = true;
    }

    public override void FinishJob()
    {
        job++;
        if (!isBonusJob) return;
        isBonusJob = false;
        for (int slot = 0; slot < Build.ActiveRecipe.Outputs.Length; slot++)
        {
            ResourceAmount made = Build.ActiveRecipe.Outputs[slot];
            NodeState output = Build.GetOutput(slot);
            int more = Mathf.Min(Mathf.RoundToInt(made.Amount * Blast.Settings.Bonus), Build.GetOutputCapacity(slot) - output.Amount);
            if (more > 0) output.Add(made.Resource, more, made.Resource.Temperature);
        }
    }

    public override void AddTo(ControlBoard board) => PitBoard.AddTo(board, this);

    public override bool HasProblem => Blast.Alarms.IsLoud;

    public override string StateText => Build.GetStatus(out _) != BuildStatus.Working ? null
        : isBonusJob ? $"{Blast.Settings.Bonus * 100f:0} % more ore, blasted by hand"
        : Blast.IsClaimed ? Blast.IsClear ? "The pit is clear, waits for the blast" : "Clears the pit for a blast" : null;
}
