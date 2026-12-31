using UnityEngine;

// Links the crane in the yard to the recipe of the hall. The hall never needs it. A part the driver puts in its place
// saves some seconds of the job, which the hall makes up by working faster for a while.
public class CraneTask : BuildTask
{
    private readonly CraneSettings settings;
    private readonly CraneAutomatic automatic;
    private float leftAlone;

    public Crane Crane { get; }
    public CraneSettings Settings => settings;
    public bool CanRun => Build.CanRun;
    public GameObject Prefab => Build.Definition.Prefab;
    public override Alarms Alarms { get; }
    public float Saved { get; private set; }   // seconds the hall still has to make up
    [field: NotSaved] public bool IsDriven { get; private set; }         // somebody sits in the cabin
    public bool IsHornOn { get; set; }

    public CraneTask(Build build, CraneSettings settings) : base(build)
    {
        this.settings = settings;
        Crane = new Crane(settings, build.InstanceID);
        Crane.PartPlaced += () => Saved += leftAlone < settings.WaitTime ? settings.Saves : 0f;   // not when the automatic did it
        automatic = new CraneAutomatic(Crane, settings);
        leftAlone = settings.WaitTime;

        Alarms = new Alarms(20f, _ => { });
        Alarms.Add("OVERLOAD", $"More than {settings.SafeLoad:0} tonnes on the hook", () => Crane.IsOverloaded);
        Alarms.Add("END OF TRACK", "The crane stands against the end of its track", () => Crane.IsAtEnd);
        Alarms.Add("HOIST LIMIT", "The hook is at its highest point", () => Crane.IsAtTop && Crane.Lift > 0.05f);
        Alarms.Add("LOAD SWINGS", "The load swings too far", () => Crane.IsSwinging);
    }

    public override float JobSpeed => Saved > 0f ? settings.RushSpeed : 1f;

    public override void SetDriven(bool isDriven)
    {
        IsDriven = isDriven;
        if (!isDriven) leftAlone = settings.WaitTime;   // home right away
    }

    public void Touch() => leftAlone = 0f;   // a stick was moved, by a hand or by logic

    public override void Tick(float deltaTime)
    {
        if (Build.GetStatus(out _) == BuildStatus.Working) Saved = Mathf.Max(0f, Saved - deltaTime * (settings.RushSpeed - 1f));
        leftAlone = IsDriven ? 0f : leftAlone + deltaTime;
        bool isAway = !Crane.IsParked || Crane.Load != null || Mathf.Abs(Crane.Now.Hook - settings.HookParked) > 0.02f;
        if (leftAlone >= settings.WaitTime)
        {
            if (isAway) automatic.Tick();
            else (Crane.Travel, Crane.Lift) = (Vector2.zero, 0f);
        }
        Crane.Tick(deltaTime, Build.CanRun);
        Alarms.Tick(deltaTime);
    }

    public override void AddTo(ControlBoard board) => CraneBoard.AddTo(board, this);

    public override string StateText => Saved > 0f && Build.GetStatus(out _) == BuildStatus.Working
        ? $"Works faster, {Saved:0} s to make up thanks to the crane driver" : null;
}
