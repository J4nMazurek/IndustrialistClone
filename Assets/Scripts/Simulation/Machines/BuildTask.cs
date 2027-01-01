using UnityEngine;

// What a building does that isn't a recipe, like storing things or controlling a reactor.
// Every placed building has its own, made by the BuildTaskDefinition on its BuildDefinition.
public abstract class BuildTask
{
    protected Build Build { get; }
    protected World World { get; private set; }   // null for a building that isn't placed

    protected BuildTask(Build build) => Build = build;

    // When its building is placed, and again when undo puts it back
    public void Enter(World world) => World = world;

    // Every step of the world, after the recipe if there is one
    public abstract void Tick(float deltaTime);

    // How fast its recipe runs: 1 = normal, 0 = it waits, below 0 = it goes back
    public virtual float JobSpeed => 1f;

    // The job no longer needs its building: nothing stops it until it is done, not a power cut and not the switch
    public virtual bool IsOutOfHands => false;

    // How hard it shakes the ground while it works, times what is set for its building on MachineShake
    public virtual float Shake => 1f;

    // When the recipe of its building is done once more
    public virtual void FinishJob() { }

    // ---- Only for buildings without any recipe ----

    public virtual BuildStatus Status => BuildStatus.NoRecipe;
    public virtual bool TellsStatus => true;   // false = it always works, so there is nothing to tell logic

    // Something arrives at an input. Returns how much went in. What comes out again, the task puts in the output nodes.
    public virtual int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature) => 0;

    // What goes through a port when that isn't up to a recipe, like what a tank holds. Null = anything, or nothing yet.
    public virtual ResourceDefinition GetPortResource(int nodeIndex) => null;
    public virtual float GetPortTemperature(ResourceDefinition resource) => resource.Temperature;

    // ---- For the animations, the signs and the alarm ----

    public virtual float Level => 0f;      // 0 to 1, how full it is
    public virtual float Progress => 0f;   // 0 to 1, of the job it's doing
    public virtual float JobTime => 0f;    // seconds one job takes
    public virtual Alarms Alarms => null;   // what can be wrong with it, null = nothing
    public virtual Damage Damage => null;   // null = it can't break

    // Burns things or lets them run away. Dirt is how much that pollutes now, as % like the Pollution of a machine.
    public virtual bool ThrowsAway => false;
    public virtual float Dirt => 0f;

    // Or somebody switched it off
    protected bool LacksPower => !Build.CanRun;
    public virtual bool CanSwitchOff => true;   // false for what has nothing to switch, or a switch of its own

    // Somebody sat down in its seat, or got up again
    public virtual void SetDriven(bool isDriven) { }

    // ---- For a task that does the work of the recipe itself, like the reactor ----
    // Its recipe then only says what goes in and out, for the pipes and the recipe book.

    public virtual bool RunsRecipe => true;    // false = what is below counts instead
    public virtual bool WantsPower => true;
    public virtual BuildStatus GetStatus(out int slot)
    {
        slot = 0;
        return BuildStatus.Working;
    }

    public virtual bool HasProblem => false;   // makes the signs red

    // Lets in something the recipe doesn't name, like a second kind of fuel
    public virtual bool Accepts(int inputSlot, ResourceDefinition resource) => false;

    public virtual string StateText => null;   // for the signs, instead of the usual sentence

    // ---- Operate mode ----

    // What the interact key does when the player looks at the building from close by, like "Take 10 Coal".
    // Null = nothing. ControlHand is the only one that looks at that key.
    public virtual string InteractText => null;
    public virtual bool WorksFromAbove => true;             // a click does the same as the key
    public virtual void Interact() { }                      // when the key goes down, or with a click from above
    public virtual void HoldInteract(float deltaTime) { }   // every frame while it is down

    // What the player set, for a copy of the building. Not what happened to it since then. Null = nothing.
    public virtual object CopySettings() => null;
    public virtual void PasteSettings(object settings) { }   // what CopySettings of the same kind of task gave

    // Before it is saved, for what isn't in fields that can be
    public virtual void PrepareSaving() { }

    // After it was filled with what was saved, for what isn't saved itself
    public virtual void FinishLoading() { }

    // Its own signals, and what the buttons, levers, lamps and gauges on its model do. What every building has is there
    // already, see BuildSignals. Only called when somebody asks for the board.
    public virtual void AddTo(ControlBoard board) { }
}

// The settings of a kind of task. They are the same for every building that uses them.
public abstract class BuildTaskDefinition : ScriptableObject
{
    public abstract BuildTask Create(Build build);

    // Metres around the building in which it does something, shown while placing it. 0 = nothing to show.
    public virtual float ShownReach => 0f;
}
