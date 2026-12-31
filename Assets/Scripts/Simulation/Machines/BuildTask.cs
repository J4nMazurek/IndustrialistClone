using UnityEngine;

// What a building does that isn't a recipe, like storing things or controlling a reactor.
// Every placed building has its own, made by the BuildTaskDefinition on its BuildDefinition.
public abstract class BuildTask
{
    protected Build Build { get; }

    protected BuildTask(Build build) => Build = build;

    // Every step of the world, after the recipe if there is one
    public abstract void Tick(float deltaTime);
}

// The settings of a kind of task. They are the same for every building that uses them.
public abstract class BuildTaskDefinition : ScriptableObject
{
    public abstract BuildTask Create(Build build);
}
