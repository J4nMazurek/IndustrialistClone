// Pays for every job its building finishes. What a launch needs and how long it takes is a normal recipe.
public class LaunchTask : BuildTask
{
    public LaunchTaskDefinition Definition { get; }

    public LaunchTask(Build build, LaunchTaskDefinition definition) : base(build) => Definition = definition;

    public override void Tick(float deltaTime) { }

    public override void FinishJob() => World?.Wallet.Earn(Definition.Pays, Build);
}
