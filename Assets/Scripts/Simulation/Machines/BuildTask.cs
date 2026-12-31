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

    // ---- Only for buildings without any recipe ----

    public virtual BuildStatus Status => BuildStatus.NoRecipe;

    // Something arrives at an input. Returns how much went in. What comes out again, the task puts in the output nodes.
    public virtual int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature) => 0;

    // ---- For the animations, the signs and the alarm ----

    public virtual float Level => 0f;      // 0 to 1, how full it is
    public virtual float Progress => 0f;   // 0 to 1, of the job it's doing
    public virtual float JobTime => 0f;    // seconds one job takes
    public virtual bool IsBroken => false;

    protected bool LacksPower => Build.NeedsPower && !Build.HasPower;
}

// The settings of a kind of task. They are the same for every building that uses them.
public abstract class BuildTaskDefinition : ScriptableObject
{
    public abstract BuildTask Create(Build build);

    // Metres around the building in which it does something, shown while placing it. 0 = nothing to show.
    public virtual float ShownReach => 0f;
}
