using System.Collections.Generic;

// The icons at the ports of buildings. Most ports always have the same one. A machine with several recipes shows the
// one that runs, and takes turns until it has picked one.
public class PortPictures
{
    // A port with a picture that can change. The mesh has its place in this list, not the picture itself.
    private class Port
    {
        public Build Build;
        public int Node;
        public readonly List<int> Numbers = new();   // in ResourcePictures, what it takes turns with
        public RecipeDefinition Recipe;              // that they are for
        public ResourceDefinition Held;
    }

    public int Count { get; private set; }   // ports that can change

    private readonly ResourcePictures pictures;
    private readonly List<Port> ports = new();   // the ones after Count are kept for later
    private readonly Dictionary<BuildDefinition, int[]> fixedNumbers = new();
    private readonly List<PortUse> uses = new();

    public PortPictures(ResourcePictures pictures) => this.pictures = pictures;

    public static bool CanChange(Build build) => build.Task != null || build.Definition.Recipes.Length > 1;

    public void Clear() => Count = 0;

    // Returns its place in the list
    public int Add(Build build, int node)
    {
        if (Count == ports.Count) ports.Add(new Port());
        Port port = ports[Count];
        port.Build = build;
        port.Node = node;
        Fill(port);
        return Count++;
    }

    // Of a building that can't change. -1 = nothing goes through that port.
    public int GetFixed(Build build, int node)
    {
        if (!fixedNumbers.TryGetValue(build.Definition, out int[] numbers))
        {
            numbers = new int[build.Definition.Nodes.Length];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = GetNow(build, i, 0, out _);
            fixedNumbers.Add(build.Definition, numbers);
        }
        return numbers[node];
    }

    // For a port that isn't in the list. turn goes up whenever it is time for the next picture.
    public int GetNow(Build build, int node, int turn, out bool takesTurns)
    {
        PortUses.Find(build, node, uses);
        takesTurns = uses.Count > 1;
        return uses.Count == 0 ? -1 : pictures.GetNumber(uses[turn % uses.Count].Icon);
    }

    // Of a port in the list
    public int GetNow(int place, int turn)
    {
        Port port = ports[place];
        if (port.Recipe != port.Build.ActiveRecipe || port.Held != port.Build.Task?.GetPortResource(port.Node)) Fill(port);
        return port.Numbers.Count == 0 ? -1 : port.Numbers[turn % port.Numbers.Count];
    }

    private void Fill(Port port)
    {
        port.Recipe = port.Build.ActiveRecipe;
        port.Held = port.Build.Task?.GetPortResource(port.Node);
        port.Numbers.Clear();
        PortUses.Find(port.Build, port.Node, uses);
        foreach (PortUse use in uses) port.Numbers.Add(pictures.GetNumber(use.Icon));
    }
}
