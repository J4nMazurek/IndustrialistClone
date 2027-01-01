using System.Collections.Generic;
using UnityEngine;

// What a machine is doing, or why it isn't. Add new ones at the end: logic uses the numbers (BuildSignals).
public enum BuildStatus { NoRecipe, Working, Ready, MissingInput, TooCold, TooHot, OutputFull, NoPower, Off, WrongMode }

// One placed building: what is inside it, how far its job is and how much power it gets.
// What is the same for every building of its kind is in its BuildDefinition.
public class Build
{
    private const float Finished = 0.9999f;   // many small steps don't add up to exactly 1

    public int InstanceID { get; }
    public BuildDefinition Definition { get; }

    public Vector2Int Position { get; }   // bottom-left cell
    public int Rotation { get; }          // quarter turns, 0 to 3
    public Vector2Int Size { get; }       // on the grid, after turning

    public NodeState[] Nodes => nodes.All;          // same order as Definition.Nodes
    public RecipeDefinition ActiveRecipe { get; private set; }
    public RecipeDefinition ChosenRecipe { get; private set; }   // by the player or logic. Null = automatic, it takes what arrives
    public RecipeDefinition NextRecipe { get; private set; }     // comes after the job that runs now, mostly null
    public RecipeDefinition PortRecipe => NextRecipe ?? ActiveRecipe;   // what its ports are for
    public bool CanChooseRecipe => Definition.Recipes.Length > 1 && Task is not { RunsRecipe: false };
    public bool IsWorking { get; private set; }
    public float ProductionProgress { get; private set; }   // 0 to 1
    public bool TakesFromGround => ActiveRecipe != null && ActiveRecipe.Inputs.Length == 0;   // pumps, drills and so on

    // Off, it does nothing and uses no power. Set it through the Board, which knows who did it.
    public bool IsOn { get; set; } = true;
    public bool CanSwitch { get; }      // not for storage, poles, batteries and pipe fixtures
    public bool IsMachine => Definition.Recipes.Length > 0 || Task != null || NeedsPower;

    public bool NeedsPower => Definition.Power.Role == PowerRole.Consumer && Definition.Power.Kilowatts > 0f;
    public float PowerDemand => Definition.Power.Kilowatts;   // kW of a machine at this moment. Only this says how much.
    public bool HasPower => timeWithoutPower < GameRules.Power.DryTime;
    public bool HasLostPower => hasHadPower && GetStatus(out _) == BuildStatus.NoPower;   // for the alarm
    public bool CanRun => IsActive && (!NeedsPower || HasPower);   // whatever its work is
    public bool IsActive => IsOn && !IsWrongMode;
    public bool IsWrongMode => Definition.IsSandbox && World is { IsSandbox: false };   // it only works in Sandbox mode

    // How fast it works in this step, 1 = full speed. Everything that slows a machine down comes together here.
    public float WorkSpeed => (NeedsPower && !IsOutOfHands ? powerShare : 1f) * (Task?.JobSpeed ?? 1f);
    public float Speed => IsOutOfHands ? 1f : speed;   // the share of its power it gets, a little later, for what the player sees and hears

    private bool IsOutOfHands => IsWorking && Task is { IsOutOfHands: true };
    private float speed = 1f;

    public PowerNode[] PowerNodes { get; }   // what Electricity moves power between. None for what doesn't use wires.
    public bool IsGenerator => generator != null;
    public float PowerMade => generator?.Made ?? 0f;   // kW
    public float PowerLost => generator?.Lost ?? 0f;   // kW nobody could use or store
    public InnerPipes InnerPipes { get; }   // of a junction or a fixture, null for everything else
    public Junction Junction => InnerPipes as Junction;
    public Fixture Fixture => InnerPipes as Fixture;
    public BuildTask Task { get; }      // null for most buildings
    public Alarms Alarms => Task?.Alarms;   // null for what can't have any
    public Damage Damage => Task?.Damage;   // null for what can't break
    public World World { get; set; }    // null for a building that was never placed
    public ResourceDefinition Choice { get; set; }   // what the player picked for it, like what a filter lets through
    public List<Wire> Wires { get; } = new();   // of all its power nodes

    // Everything about it that can be read or set, by the hand of the player and by logic. Only made when somebody asks
    // for it, so it costs nothing for all the other buildings.
    [field: NotSaved] public List<DataWire> DataWires { get; } = new();   // from and to its signals

    public ControlBoard Board => board ??= BuildSignals.CreateBoard(this);
    private ControlBoard board;
    public bool HasBoard => board != null;

    // What a copy of it should have: the way it was before logic changed it. A copy has no logic of its own.
    public float GetWithoutLogic(string key, float now) =>
        WasSetBy(key) == SetBy.Logic && board.TryGetSignal(key, out Signal signal) ? signal.ValueWithoutLogic : now;

    // Who set one of its signals last, without making a board for it
    public SetBy WasSetBy(string key) => board != null && board.TryGetSignal(key, out Signal signal) ? signal.LastSetBy : SetBy.Nobody;

    public Stock Leftovers => leftovers;    // what the recipe before this one left in the inputs
    private readonly Stock leftovers = new();

    private readonly MachineNodes nodes;
    private readonly Generator generator;    // null for everything else

    // Buildings don't move, so these are only worked out once
    [NotSaved] private readonly Vector2Int[] pipeCells;
    [NotSaved] private readonly Vector2Int[] nodeCells;
    [NotSaved] private readonly Vector3[] wirePoints;    // the same order as the Points of its PowerDefinition
    [NotSaved] private readonly Vector3[] wireMarkers;   // where the x-ray view draws them

    private bool picksRecipe;                       // takes the recipe that fits what arrives
    private float passProgress;                     // 0 to 1, see PassOn
    private readonly float[] takenTemperatures;     // of the inputs that are being worked on

    private float powerShare = 1f;                  // part of the power it needs that it gets in this step
    private float timeWithoutPower = float.MaxValue;   // seconds since it last got some
    private bool hasHadPower;                       // ever

    // To find out how a building would fit before it is placed, for example where its wires would go
    public static Build NotInWorld(BuildDefinition definition, Vector2Int position, int rotation) =>
        new(0, definition, position, rotation);

    public Build(int instanceID, BuildDefinition definition, Vector2Int position, int rotation = 0)
    {
        InstanceID = instanceID;
        Definition = definition;
        Position = position;
        Rotation = ((rotation % 4) + 4) % 4;
        Size = definition.GetSize(Rotation);

        pipeCells = System.Array.ConvertAll(definition.Nodes, node => ToWorldCell(node.PipeCell));
        nodeCells = System.Array.ConvertAll(definition.Nodes, node => ToWorldCell(node.GetCell(definition.Size)));
        wirePoints = System.Array.ConvertAll(definition.Power.Points, point => ToWorldPoint(point.Position));
        wireMarkers = System.Array.ConvertAll(definition.Power.GetMarkers(), ToWorldPoint);
        PowerNodes = new PowerNode[definition.Power.NodeCount];
        for (int i = 0; i < PowerNodes.Length; i++) PowerNodes[i] = new PowerNode(this, i);
        nodes = new MachineNodes(definition);
        takenTemperatures = new float[definition.Nodes.Length];
        if (definition.Power.Role == PowerRole.Generator) generator = new Generator(definition.Power);
        if (definition.IsJunction) InnerPipes = new Junction(instanceID, definition, position, Rotation);
        else if (definition.IsFixture) InnerPipes = Fixture.Create(this);
        if (definition.Task != null) Task = definition.Task.Create(this);
        CanSwitch = InnerPipes == null && (Task != null ? Task.CanSwitchOff : NeedsPower || IsGenerator || definition.Recipes.Length > 0);

        // Machines with a single recipe don't need the player to choose. A task that does the work itself only
        // needs one to know what its ports are for.
        bool hasOne = definition.Recipes.Length == 1 || (definition.Recipes.Length > 1 && Task is { RunsRecipe: false });
        SetRecipe(hasOne ? definition.Recipes[0] : null);
    }

    private Vector2Int ToWorldCell(Vector2Int cell) =>
        GridMath.ToWorldCell(cell, Definition.Size, Rotation, Position);

    // From metres from the middle of the unturned building
    private Vector3 ToWorldPoint(Vector3 point) =>
        GridMath.GetCenter(Position, Size) + GridMath.GetTurn(Rotation) * point;

    // The cell a pipe needs to be in to reach this node
    public Vector2Int GetPipeCell(int nodeIndex) => pipeCells[nodeIndex];

    // The building's own cell behind that node
    public Vector2Int GetNodeCell(int nodeIndex) => nodeCells[nodeIndex];

    public Vector3 GetWirePoint(int point) => wirePoints[point];
    public Vector3 GetWireMarker(int point) => wireMarkers[point];

    // The middle of its wire points with this voltage
    public Vector3 GetWireCenter(Voltage voltage)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int i = 0; i < wirePoints.Length; i++)
        {
            if (Definition.Power.Points[i].Voltage != voltage) continue;
            sum += wirePoints[i];
            count++;
        }
        return count == 0 ? sum : sum / count;
    }

    // A slot is a place in the recipe: input 0, input 1 and so on
    public NodeState GetInput(int slot) => nodes.GetInput(slot);
    public NodeState GetOutput(int slot) => nodes.GetOutput(slot);
    public int GetSlot(int nodeIndex) => nodes.GetSlot(nodeIndex);   // -1 for a port of a junction or fixture
    public int GetInputCapacity(int slot) => nodes.GetInputCapacity(slot);
    public int GetOutputCapacity(int slot) => nodes.GetOutputCapacity(slot);

    // Changing the recipe empties the machine. Pass null to clear it, then the machine picks one itself.
    public void SetRecipe(RecipeDefinition recipe)
    {
        if (recipe != null) nodes.CheckRecipe(recipe);

        ActiveRecipe = recipe;
        NextRecipe = null;
        picksRecipe = recipe == null;
        IsWorking = false;
        ProductionProgress = 0f;
        passProgress = 0f;
        nodes.Clear();
        leftovers.Clear();
    }

    // The setting of the player: it only does this one from now on, after the job that runs. Null = automatic, and then it
    // goes on with what it has until something else arrives.
    public void ChooseRecipe(RecipeDefinition recipe)
    {
        if (!CanChooseRecipe || recipe == ChosenRecipe) return;
        ChosenRecipe = recipe;
        picksRecipe = recipe == null;
        if (recipe == null || recipe == PortRecipe) return;

        nodes.CheckRecipe(recipe);
        if (IsWorking) NextRecipe = recipe == ActiveRecipe ? null : recipe;
        else ActiveRecipe = recipe;
        passProgress = 0f;

        // What the new one can't use would block its ports. What is in the outputs leaves by itself.
        for (int i = 0; i < Nodes.Length; i++)
        {
            int slot = nodes.GetInputSlot(i);
            if (slot < 0 || MachineNodes.Needs(recipe, slot, Nodes[i].Resource)) continue;
            leftovers.Add(Nodes[i].Resource, Nodes[i].Amount, Nodes[i].Temperature);
            Nodes[i].Clear();
        }
        UseLeftovers();
    }

    // They go back into the pipe they came from as soon as that has room, or are used when their recipe comes back
    private void UseLeftovers()
    {
        for (int i = leftovers.Contents.Count - 1; i >= 0; i--)
        {
            ResourceDefinition resource = leftovers.Contents[i].Resource;
            for (int node = 0; node < Nodes.Length && leftovers.GetAmount(resource) > 0; node++)
            {
                int slot = nodes.GetInputSlot(node);
                if (slot < 0 || Definition.Nodes[node].Kind != resource.Kind) continue;
                if (!MachineNodes.Needs(PortRecipe, slot, resource)) World?.GiveBack(this, node, leftovers, resource);
                else if (Nodes[node].Resource == null || Nodes[node].Resource == resource)
                    leftovers.MoveTo(Nodes[node], resource, Definition.Nodes[node].Capacity - Nodes[node].Amount);
            }
        }
    }

    // ---- Power ----

    public bool WantsPower => NeedsPower && IsOn && (Task is { RunsRecipe: false } ? Task.WantsPower : IsReadyToRun);

    private bool IsReadyToRun =>
        GetStatus(out _) is BuildStatus.Working or BuildStatus.Ready or BuildStatus.NoPower;

    // Electricity calls this in every step. share is the part of its power it can run at, 0 to 1.
    public void SetPower(float share, float deltaTime)
    {
        bool hadPower = HasPower;
        powerShare = share;
        hasHadPower |= share > 0f;
        timeWithoutPower = share > 0f ? 0f : timeWithoutPower + deltaTime;
        speed = hadPower ? Mathf.Lerp(speed, share, deltaTime * GameRules.Power.SpeedChange) : share;
    }

    // kJ in a building with one power node
    public float Stored
    {
        get => PowerNodes.Length == 0 ? 0f : (float)PowerNodes[0].Stored;
        set => PowerNodes[0].Stored = value;
    }

    public bool SendsPower
    {
        get
        {
            foreach (PowerNode node in PowerNodes)
                if (node.Leaves > 0f) return true;
            return false;
        }
    }

    // For when a building moves: what the other one holds, which has to be of the same kind
    public void TakeCharge(Build other)
    {
        for (int i = 0; i < PowerNodes.Length; i++) PowerNodes[i].Stored = other.PowerNodes[i].Stored;
    }

    // For a machine without wires
    public void LosePower() => timeWithoutPower = float.MaxValue;

    // Keeps a hand crank turning. Call it every frame.
    public void Crank() => generator?.Crank();

    // ---- Work ----

    public void Tick(float deltaTime, Weather weather = null)
    {
        if (leftovers.Amount > 0) UseLeftovers();
        bool hasWorked = Work(deltaTime);
        Task?.Tick(deltaTime);
        Fixture?.Tick(deltaTime);
        if (Definition.Pollution != 0f) World?.Air.Add(Pollution);
        if (generator == null) return;
        if (IsActive) PowerNodes[0].Stored = generator.Run(PowerNodes[0].Stored, hasWorked, weather, deltaTime);
        else generator.Rest();
    }

    // The percent it adds to the air now. Between two jobs it is Ready for one step.
    public float Pollution =>
        GetStatus(out _) is BuildStatus.Working or BuildStatus.Ready ? Definition.Pollution * Mathf.Clamp01(WorkSpeed) : 0f;

    // What burning things or letting them run away adds to that
    public bool ThrowsAway => Task is { ThrowsAway: true } || Fixture is Drain;
    public float Dirt => Fixture is Drain drain ? drain.Dirt : Task?.Dirt ?? 0f;

    // slot is the input or output of the recipe that holds the machine up
    public BuildStatus GetStatus(out int slot)
    {
        slot = 0;
        if (IsOutOfHands) return BuildStatus.Working;
        if (IsWrongMode) return BuildStatus.WrongMode;   // what stops every kind of building comes first
        if (!IsOn) return BuildStatus.Off;
        if (Task is { RunsRecipe: false }) return Task.GetStatus(out slot);
        if (ActiveRecipe == null) return Task?.Status ?? BuildStatus.NoRecipe;

        bool lacksPower = NeedsPower && !HasPower;
        if (IsWorking) return lacksPower ? BuildStatus.NoPower : BuildStatus.Working;

        BuildStatus status = nodes.CheckContents(ActiveRecipe, out slot);
        return status == BuildStatus.Ready && lacksPower ? BuildStatus.NoPower : status;
    }

    // True if the machine ran
    private bool Work(float deltaTime)
    {
        if (ActiveRecipe == null || Task is { RunsRecipe: false }) return false;

        // Without power a job stays where it is, and carries on from there later
        BuildStatus status = GetStatus(out int slot);
        if (status is not (BuildStatus.Working or BuildStatus.Ready))
        {
            nodes.CoolDown(deltaTime);
            if (status == BuildStatus.TooCold) PassOn(slot, deltaTime);
            return false;
        }

        if (status == BuildStatus.Ready) StartJob();
        ProductionProgress += deltaTime * WorkSpeed / ActiveRecipe.Duration;
        if (ProductionProgress >= Finished) FinishJob();
        return true;
    }

    private void StartJob()
    {
        for (int slot = 0; slot < ActiveRecipe.Inputs.Length; slot++)
        {
            NodeState node = nodes.GetInput(slot);
            takenTemperatures[slot] = node.Temperature;
            node.Remove(ActiveRecipe.Inputs[slot].Amount);
        }
        IsWorking = true;
    }

    private void FinishJob()
    {
        for (int slot = 0; slot < ActiveRecipe.Outputs.Length; slot++)
        {
            ResourceAmount output = ActiveRecipe.Outputs[slot];
            nodes.GetOutput(slot).Add(output.Resource, output.Amount, GetTemperature(output));
        }
        IsWorking = false;
        ProductionProgress = 0f;
        Task?.FinishJob();
        if (NextRecipe == null) return;
        ActiveRecipe = NextRecipe;
        NextRecipe = null;
    }

    // How hot something comes out
    private float GetTemperature(ResourceAmount output)
    {
        if (!output.IsHeated)
            return output.Temperature != 0f ? output.Temperature : output.Resource.Temperature;

        float start = output.Resource.Temperature;
        for (int slot = 0; slot < ActiveRecipe.Inputs.Length; slot++)
            if (ActiveRecipe.Inputs[slot].Resource == output.Resource) start = takenTemperatures[slot];
        return Heat.Raise(start, Random.Range(output.HeatsBy.x, output.HeatsBy.y), output.Temperature);
    }

    // A fluid that is too cold would block the machine for good, because it only gets colder. If the same
    // fluid also comes out, it flows straight through at normal speed, so a loop can heat it up again.
    private void PassOn(int inputSlot, float deltaTime)
    {
        ResourceAmount input = ActiveRecipe.Inputs[inputSlot];
        int outputSlot = nodes.FindOutputSlot(ActiveRecipe, input.Resource);
        if (outputSlot < 0) return;

        passProgress = Mathf.Min(passProgress + deltaTime / ActiveRecipe.Duration, 1f);
        if (passProgress < Finished || !nodes.HasRoom(outputSlot, input)) return;

        passProgress = 0f;
        NodeState node = nodes.GetInput(inputSlot);
        nodes.GetOutput(outputSlot).Add(input.Resource, input.Amount, node.Temperature);
        node.Remove(input.Amount);
    }

    // ---- Pipes ----

    // Returns how much actually went in
    public int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (amount <= 0) return 0;
        if (Fixture != null) return Fixture.Insert(nodeIndex, resource, amount, temperature);

        int slot = nodes.GetInputSlot(nodeIndex);
        if (slot < 0) return 0;
        if (Task != null && Definition.Recipes.Length == 0) return Task.Insert(nodeIndex, resource, amount, temperature);

        NodeState node = Nodes[nodeIndex];
        bool isAccepted = Task != null && Task.Accepts(slot, resource);
        if (node.Amount > 0 && node.Resource != resource) return 0;   // one kind at a time
        if (!isAccepted && !MachineNodes.Needs(PortRecipe, slot, resource) && !TryPickRecipe(slot, resource)) return 0;

        int accepted = Mathf.Min(amount, Definition.Nodes[nodeIndex].Capacity - node.Amount);
        if (accepted <= 0) return 0;

        node.Add(resource, accepted, temperature);
        return accepted;
    }

    // Returns how much actually came out
    public int Extract(int nodeIndex, int amount, out ResourceDefinition resource, out float temperature)
    {
        NodeState node = Nodes[nodeIndex];
        resource = node.Resource;
        temperature = node.Temperature;
        if (amount <= 0 || Definition.Nodes[nodeIndex].Direction != NodeDirection.Output) return 0;

        int taken = Mathf.Min(amount, node.Amount);
        node.Remove(taken);
        return taken;
    }

    // A machine with several recipes takes the one that fits what arrives
    private bool TryPickRecipe(int slot, ResourceDefinition resource)
    {
        if (!picksRecipe || IsWorking) return false;

        RecipeDefinition recipe = nodes.FindRecipe(slot, resource);
        if (recipe == null) return false;

        nodes.CheckRecipe(recipe);
        ActiveRecipe = recipe;
        passProgress = 0f;
        return true;
    }
}
