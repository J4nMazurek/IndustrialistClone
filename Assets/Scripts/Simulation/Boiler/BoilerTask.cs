using UnityEngine;

// Links a Boiler to its building: coal and water come in at the ports, steam and flue gas go out. Its recipe says how
// much that is at full load.
public class BoilerTask : BuildTask
{
    // Places in the recipe
    private const int Coal = 0, Water = 1;
    private const int Steam = 0, FlueGas = 1;

    private readonly float[] waiting = new float[4];   // what isn't a whole number yet: two inputs, two outputs

    public Boiler Boiler { get; }
    public World Place => World;                       // for its clock

    // How far the lamps on the diagram have run, in rounds
    public float CoalWay { get; private set; }
    public float AirWay { get; private set; }
    public float WaterWay { get; private set; }
    public float SteamWay { get; private set; }

    // What the recorder wrote down in the last ten minutes
    public const float RecorderTime = 600f;
    public ValueGraph PressureGraph { get; } = new();
    public ValueGraph SteamGraph { get; } = new();
    private float untilNote;

    public override bool RunsRecipe => false;
    public override Alarms Alarms => Boiler.Alarms;

    public BoilerTask(Build build, BoilerSettings settings) : base(build)
    {
        Boiler = new Boiler(settings, build.InstanceID);
    }

    public override void AddTo(ControlBoard board) => BoilerBoard.AddTo(board, this);

    private bool HasPower => Build.IsOn && !LacksPower;

    public override void Tick(float deltaTime)
    {
        BoilerSupply supply = new()
        {
            HasPower = HasPower,
            Coal = GetSeconds(Build.GetInput(Coal).Amount, Build.ActiveRecipe.Inputs[Coal]),
            Water = GetSeconds(Build.GetInput(Water).Amount, Build.ActiveRecipe.Inputs[Water]),
            Room = Mathf.Min(GetRoom(Steam), GetRoom(FlueGas)),
            Speed = Build.NeedsPower ? Build.Speed : 1f
        };
        Boiler.Tick(deltaTime, supply);

        float coal = Boiler.CoalFlow / Boiler.Settings.Flow.FullCoal;
        Take(Coal, coal, deltaTime);
        Take(Water, Boiler.FeedFlow, deltaTime);
        Give(Steam, Boiler.SteamFlow, deltaTime);
        Give(FlueGas, coal, deltaTime);

        CoalWay += coal * deltaTime;
        AirWay += Boiler.AirFlow / Boiler.Settings.Flow.Air.y * deltaTime;
        WaterWay += Boiler.FeedFlow * deltaTime;
        SteamWay += Boiler.SteamFlow * deltaTime;
        Note(deltaTime);
    }

    // How long that lasts at full load
    private float GetSeconds(int amount, ResourceAmount perJob) => amount * Build.ActiveRecipe.Duration / perJob.Amount;

    private float GetRoom(int slot) => GetSeconds(Build.GetOutputCapacity(slot) - Build.GetOutput(slot).Amount, Build.ActiveRecipe.Outputs[slot]);

    private void Take(int slot, float load, float deltaTime)
    {
        NodeState input = Build.GetInput(slot);
        input.Remove(Mathf.Min(input.Amount, Count(slot, Build.ActiveRecipe.Inputs[slot], load, deltaTime)));
    }

    private void Give(int slot, float load, float deltaTime)
    {
        NodeState output = Build.GetOutput(slot);
        ResourceAmount made = Build.ActiveRecipe.Outputs[slot];
        int amount = Mathf.Min(Build.GetOutputCapacity(slot) - output.Amount, Count(2 + slot, made, load, deltaTime));
        if (amount > 0) output.Add(made.Resource, amount, made.Temperature != 0f ? made.Temperature : made.Resource.Temperature);
    }

    private int Count(int place, ResourceAmount amount, float load, float deltaTime)
    {
        waiting[place] += amount.Amount / Build.ActiveRecipe.Duration * load * deltaTime;
        int whole = Mathf.FloorToInt(waiting[place]);
        waiting[place] -= whole;
        return whole;
    }

    private void Note(float deltaTime)
    {
        untilNote -= deltaTime;
        if (untilNote > 0f) return;
        untilNote += RecorderTime / ValueGraph.Length;
        PressureGraph.Add(Boiler.Pressure);
        SteamGraph.Add(Boiler.SteamFlow * Boiler.Settings.Flow.FullSteam);
    }

    // ---- For the signs, the animations and the alarm ----

    public override bool WantsPower => Boiler.Supply.CanWork || Boiler.Controls.HasFans;

    public override BuildStatus GetStatus(out int slot)
    {
        slot = 0;
        if (Build.NeedsPower && !Build.HasPower) return BuildStatus.NoPower;
        if (Boiler.SteamFlow > 0.01f) return BuildStatus.Working;
        if (Boiler.Supply.CanWork) return BuildStatus.Working;
        if (GetRoom(Steam) < 1f || GetRoom(FlueGas) < 1f)
        {
            slot = GetRoom(Steam) < 1f ? Steam : FlueGas;
            return BuildStatus.OutputFull;
        }
        slot = Boiler.Supply.Coal < Boiler.Supply.Water ? Coal : Water;
        return BuildStatus.MissingInput;
    }

    public override bool HasProblem => Alarms.IsLoud || Boiler.IsStopped;

    public override string StateText
    {
        get
        {
            if (GetStatus(out _) != BuildStatus.Working) return null;
            if (Boiler.IsStopped) return $"Stopped: {Boiler.StopReason}. It starts again by itself";
            string load = $"{Boiler.SteamFlow * Boiler.Settings.Flow.FullSteam:0} t/h steam";
            if (Boiler.Bonus > 0.005f) return $"{load}, {Boiler.Bonus * 100f:0} % more from the same coal";
            return Boiler.Hands.IsByHand ? $"{load}, by hand" : Boiler.SteamFlow > 0.5f ? load : Boiler.Automatic.Doing;
        }
    }
}
