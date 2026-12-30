// What is inside a node of a machine, and one of the resources inside a pipe network
public class NodeState
{
    public ResourceDefinition Resource { get; private set; }   // null = empty
    public int Amount { get; private set; }
    public float Temperature { get; set; } = GameRules.Heat.Surroundings;   // only means something for fluids

    public void Add(ResourceDefinition resource, int amount, float temperature)
    {
        Temperature = Heat.Mix(Temperature, Amount, temperature, amount);
        Resource = resource;
        Amount += amount;
    }

    public void Remove(int amount)
    {
        Amount -= amount;
        if (Amount <= 0) Clear();
    }

    public void Clear()
    {
        Resource = null;
        Amount = 0;
        Temperature = GameRules.Heat.Surroundings;
    }
}
