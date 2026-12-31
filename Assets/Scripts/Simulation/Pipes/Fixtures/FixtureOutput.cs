using UnityEngine;

// One way out of a fixture. Puts things in the line behind it, no faster than that line goes.
public class FixtureOutput
{
    // One more than a network saves up for its ports. So a line can always hand over everything it wants to an
    // equally fast one, and an overflow doesn't send that one unit to the side.
    private const float MostSaved = 2f;

    public float Flow => counter.PerSecond;

    private readonly Pipe pipe;
    private readonly FlowCounter counter = new();
    private float allowance = MostSaved;   // how much may pass right now, see PipeNetwork.GetAllowance

    public FixtureOutput(Pipe pipe) => this.pipe = pipe;

    // Something is joined to it. Without that it would only fill up its own end.
    private bool IsUsed => pipe.Network != null && (pipe.Network.Pipes.Count > 1 || pipe.Network.HasTargets);

    public void NextStep(float deltaTime)
    {
        counter.NextStep();
        if (pipe.Network != null) allowance = Mathf.Min(allowance, MostSaved) + pipe.Network.Speed * deltaTime;
    }

    public int GetRoom(ResourceDefinition resource) =>
        IsUsed ? Mathf.Min(Mathf.FloorToInt(allowance), pipe.Network.GetRoom(resource)) : 0;

    // Returns how much went in
    public int Put(ResourceDefinition resource, int amount, float temperature)
    {
        amount = Mathf.Min(amount, GetRoom(resource));
        if (amount <= 0) return 0;
        pipe.Network.Receive(resource, amount, temperature);
        allowance -= amount;
        counter.Add(amount);
        return amount;
    }
}
