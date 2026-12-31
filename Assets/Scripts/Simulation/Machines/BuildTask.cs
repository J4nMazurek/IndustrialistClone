using UnityEngine;

// What a building does that isn't a recipe, like storing things or controlling a reactor.
// Every placed building has its own, made by the BuildTaskDefinition on its BuildDefinition.
public abstract class BuildTask
{
    protected Build Build { get; }

    protected BuildTask(Build build) => Build = build;

    // Every step of the world, after the recipe if there is one
    public abstract void Tick(float deltaTime);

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
    // Null = nothing.
    public virtual string InteractText => null;
    public virtual void Interact() { }                      // when the key goes down
    public virtual void HoldInteract(float deltaTime) { }   // every frame while it is down

    // The buttons, levers, lamps and gauges on its model. Null = none, except the ones every machine can have.
    public virtual ControlBoard Board => null;
}

// The settings of a kind of task. They are the same for every building that uses them.
public abstract class BuildTaskDefinition : ScriptableObject
{
    public abstract BuildTask Create(Build build);
}
