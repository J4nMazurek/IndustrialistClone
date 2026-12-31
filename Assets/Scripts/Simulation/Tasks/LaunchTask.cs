using UnityEngine;

// Launches a rocket with every job and pays for it. What a launch needs and how long it takes is a normal recipe, and
// LaunchCount says when the job has to wait for somebody in the bunker.
public class LaunchTask : BuildTask
{
    public const float WindTime = 600f;   // seconds on the screen of the weather desk

    public LaunchCount Count { get; }
    public ValueGraph WindGraph { get; } = new();
    public float Time { get; private set; }   // seconds, for everything that blinks and turns
    public Weather Weather => World?.Weather;
    public bool HasPower => !LacksPower;
    public override Alarms Alarms => Count.Alarms;

    // Both 0 to 1. The sound comes a moment after the fire, and rolls on when the rocket is already high.
    public float Fire { get; private set; }
    public float Roar { get; private set; }

    private float untilNote;

    public LaunchTask(Build build, LaunchSettings settings) : base(build) => Count = new LaunchCount(settings, build.InstanceID);

    public override void AddTo(ControlBoard board) => LaunchBoard.AddTo(board, this);

    public int GetPay(bool isByHand)
    {
        LaunchPaySettings pay = Count.Settings.Pay;
        return Mathf.RoundToInt(pay.Pays * (isByHand ? 1f + pay.ExtraByHand : 1f));
    }

    public override float JobSpeed => Count.Speed;

    // The rocket has batteries of its own. A count can wait for electricity, burning engines can't.
    public override bool IsOutOfHands => Count.AreEnginesOn;
    public override float Shake => Fire;

    public override void Tick(float deltaTime)
    {
        Time += deltaTime;
        Count.Tick(deltaTime, Build.IsWorking ? Build.ProductionProgress * Build.ActiveRecipe.Duration : 0f, Weather?.Wind ?? 0f);

        LaunchFlightSettings flight = Count.Settings.Flight;
        Fire = GetFire(0f, flight.LeavesView);
        Roar = GetFire(flight.SoundDelay, flight.SoundFades);
        untilNote -= deltaTime;
        if (untilNote > 0f) return;
        untilNote += WindTime / ValueGraph.Length;
        WindGraph.Add(Count.Site.Wind);
    }

    // From the moment the engines start until the rocket is gone, both a while later
    private float GetFire(float later, float fades)
    {
        float engines = Count.Settings.Count.Engines;
        if (Count.IsFlying) return 1f - Mathf.SmoothStep(0f, 1f, (Count.FlightTime - later) / fades);
        return Count.IsCommitted && Count.Clock <= engines ? Mathf.Clamp01((engines - Count.Clock - later) / Count.Settings.Flight.EnginesRise) : 0f;
    }

    public override void FinishJob()
    {
        World?.Wallet.Earn(GetPay(Count.IsByHand), Build);
        Count.Finish();
    }

    public override bool HasProblem => Count.HasTrouble;

    public override string StateText
    {
        get
        {
            if (Build.GetStatus(out _) != BuildStatus.Working || !Build.IsWorking) return null;
            if (Count.HasTrouble) return "The computer stopped the launch. The count starts again";
            if (Count.Clock <= 0f) return Count.IsByHand ? "Lift-off, launched by hand" : "Lift-off";
            if (Count.Site.Filled <= 0f) return "Stacks the rocket";
            return Count.IsFull ? $"{LaunchTexts.GetClock(Count.Clock)}. {LaunchTexts.GetStep(Count)}" : $"Fills the tanks, {Count.Site.Filled:0%}";
        }
    }
}
