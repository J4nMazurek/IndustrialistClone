using UnityEngine;

// For trying things out: gives what the player picked, out of nothing. All its ports are full again in every step,
// so only the pipes say how fast it goes. Items come out of the item ports and fluids out of the fluid ports.
public class DispenserTask : BuildTask
{
    public const string HotKey = "Hot";

    // Fluids that have a name of their own when they are hot, like Hot Coolant, can also come out hot
    public bool IsHot { get; private set; }
    public float Temperature => IsHot && Build.Choice.HasHotVersion ? Build.Choice.HotTemperature : Build.Choice.Temperature;

    public override BuildStatus Status => Build.Choice != null ? BuildStatus.Working : BuildStatus.NoRecipe;

    public DispenserTask(Build build) : base(build) { }

    public override void Tick(float deltaTime)
    {
        ResourceDefinition choice = LacksPower ? null : Build.Choice;
        for (int i = 0; i < Build.Nodes.Length; i++)
        {
            // Starts over, so nothing of an earlier choice is left and a fluid never cools down in here
            Build.Nodes[i].Clear();
            NodeDefinition port = Build.Definition.Nodes[i];
            if (choice != null && port.Kind == choice.Kind) Build.Nodes[i].Add(choice, port.Capacity, Temperature);
        }
    }

    public override ResourceDefinition GetPortResource(int nodeIndex) =>
        Build.Choice != null && Build.Definition.Nodes[nodeIndex].Kind == Build.Choice.Kind ? Build.Choice : null;
    public override float GetPortTemperature(ResourceDefinition resource) => Temperature;

    public override object CopySettings() => Build.GetWithoutLogic(HotKey, IsHot ? 1f : 0f) > 0.5f;
    public override void PasteSettings(object settings) => IsHot = (bool)settings;

    public override void AddTo(ControlBoard board) => board.AddOnOff(HotKey, "Fluids come out hot", () => IsHot, isHot => IsHot = isHot);
}
