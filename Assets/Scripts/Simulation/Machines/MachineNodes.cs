using System;
using System.Collections.Generic;

// The ports of one machine and what is inside them. A recipe only knows slots: its first input goes into the
// machine's first input node, its second into the second, and the same for outputs. This finds the node for a slot.
public class MachineNodes
{
    public NodeState[] All { get; }   // same order as in the definition

    private readonly BuildDefinition definition;
    [NotSaved] private readonly int[] inputs;    // for every input slot, which node it is
    [NotSaved] private readonly int[] outputs;

    public MachineNodes(BuildDefinition definition)
    {
        this.definition = definition;
        inputs = FindNodes(NodeDirection.Input);
        outputs = FindNodes(NodeDirection.Output);

        All = new NodeState[definition.Nodes.Length];
        for (int i = 0; i < All.Length; i++) All[i] = new NodeState();
    }

    private int[] FindNodes(NodeDirection direction)
    {
        List<int> found = new();
        for (int i = 0; i < definition.Nodes.Length; i++)
            if (definition.Nodes[i].Direction == direction) found.Add(i);
        return found.ToArray();
    }

    public NodeState GetInput(int slot) => All[inputs[slot]];
    public NodeState GetOutput(int slot) => All[outputs[slot]];
    public int GetInputCapacity(int slot) => definition.Nodes[inputs[slot]].Capacity;
    public int GetOutputCapacity(int slot) => definition.Nodes[outputs[slot]].Capacity;

    // -1 if the node isn't an input
    public int GetInputSlot(int nodeIndex) => Array.IndexOf(inputs, nodeIndex);

    // Of an input or an output
    public int GetSlot(int nodeIndex) => Math.Max(GetInputSlot(nodeIndex), Array.IndexOf(outputs, nodeIndex));

    // The output of the recipe where this comes out, -1 if there is none
    public int FindOutputSlot(RecipeDefinition recipe, ResourceDefinition resource)
    {
        for (int slot = 0; slot < recipe.Outputs.Length; slot++)
            if (recipe.Outputs[slot].Resource == resource) return slot;
        return -1;
    }

    // After a change of recipe the last product can still be in there
    public bool HasRoom(int slot, ResourceAmount made)
    {
        NodeState node = GetOutput(slot);
        return (node.Resource == null || node.Resource == made.Resource) && node.Amount + made.Amount <= GetOutputCapacity(slot);
    }

    private bool HasEnough(int slot, ResourceAmount need)
    {
        NodeState node = GetInput(slot);
        return node.Resource == need.Resource && node.Amount >= need.Amount;
    }

    // Ready if a job can start with what is inside. Otherwise why not, and slot is the input or output it is about.
    public BuildStatus CheckContents(RecipeDefinition recipe, out int slot)
    {
        // Temperature first, so a fluid that is too cold can move on while something else is missing
        for (slot = 0; slot < recipe.Inputs.Length; slot++)
        {
            BuildStatus status = CheckTemperature(slot, recipe.Inputs[slot]);
            if (status != BuildStatus.Ready) return status;
        }

        for (slot = 0; slot < recipe.Inputs.Length; slot++)
            if (!HasEnough(slot, recipe.Inputs[slot])) return BuildStatus.MissingInput;

        for (slot = 0; slot < recipe.Outputs.Length; slot++)
            if (!HasRoom(slot, recipe.Outputs[slot])) return BuildStatus.OutputFull;

        slot = 0;
        return BuildStatus.Ready;
    }

    private BuildStatus CheckTemperature(int slot, ResourceAmount need)
    {
        if (need.Resource.Kind != ResourceKind.Fluid || !HasEnough(slot, need)) return BuildStatus.Ready;

        float temperature = GetInput(slot).Temperature;
        if (need.NeedsAbove != 0f && temperature < need.NeedsAbove) return BuildStatus.TooCold;
        if (need.NeedsBelow != 0f && temperature >= need.NeedsBelow) return BuildStatus.TooHot;
        return BuildStatus.Ready;
    }

    public static bool Needs(RecipeDefinition recipe, int slot, ResourceDefinition resource) =>
        recipe != null && slot < recipe.Inputs.Length && recipe.Inputs[slot].Resource == resource;

    // The only recipe that fits what arrives and what is still inside.
    // Null if there is none, or if there are several and another input has to decide.
    public RecipeDefinition FindRecipe(int slot, ResourceDefinition arriving)
    {
        RecipeDefinition found = null;
        foreach (RecipeDefinition recipe in definition.Recipes)
        {
            if (!Needs(recipe, slot, arriving) || !IsContentFrom(recipe)) continue;
            if (found != null) return null;
            found = recipe;
        }
        return found;
    }

    private bool IsContentFrom(RecipeDefinition recipe) =>
        IsContentFrom(recipe.Inputs, inputs) && IsContentFrom(recipe.Outputs, outputs);

    // True if everything that is in these nodes also belongs to the recipe
    private bool IsContentFrom(ResourceAmount[] amounts, int[] nodes)
    {
        for (int slot = 0; slot < nodes.Length; slot++)
        {
            ResourceDefinition held = All[nodes[slot]].Resource;
            if (held == null) continue;
            if (slot >= amounts.Length || amounts[slot].Resource != held) return false;
        }
        return true;
    }

    // Fluids that stand still
    public void CoolDown(float deltaTime)
    {
        for (int i = 0; i < All.Length; i++)
            if (definition.Nodes[i].Kind == ResourceKind.Fluid && All[i].Amount > 0)
                All[i].Temperature = Heat.CoolInMachine(All[i].Temperature, deltaTime);
    }

    public void Clear()
    {
        foreach (NodeState node in All) node.Clear();
    }

    // For every recipe of a building when the game starts, so a mistake doesn't wait for the first item to arrive
    public static void CheckRecipes(BuildDefinition definition)
    {
        MachineNodes nodes = new(definition);
        for (int i = 0; i < definition.Recipes.Length; i++)
        {
            RecipeDefinition recipe = definition.Recipes[i];
            if (recipe == null) throw new InvalidOperationException($"Empty recipe on {definition.name}");
            nodes.CheckRecipe(recipe);

            for (int j = 0; j < i; j++)
                if (HaveSameInputs(recipe, definition.Recipes[j]))
                    throw new InvalidOperationException($"{definition.name} can't choose between {recipe.name} and " +
                        $"{definition.Recipes[j].name}, because they need the same things");
        }
    }

    private static bool HaveSameInputs(RecipeDefinition a, RecipeDefinition b)
    {
        if (a.Inputs.Length != b.Inputs.Length) return false;
        for (int slot = 0; slot < a.Inputs.Length; slot++)
            if (a.Inputs[slot].Resource != b.Inputs[slot].Resource) return false;
        return true;
    }

    // Catches setup mistakes right away instead of a machine that silently never runs
    public void CheckRecipe(RecipeDefinition recipe)
    {
        if (recipe.Duration <= 0f)
            throw new InvalidOperationException($"{recipe.name} needs a duration above 0");

        CheckSlots(recipe, recipe.Inputs, inputs);
        CheckSlots(recipe, recipe.Outputs, outputs);
    }

    private void CheckSlots(RecipeDefinition recipe, ResourceAmount[] amounts, int[] nodes)
    {
        if (amounts.Length > nodes.Length)
            throw new InvalidOperationException($"{recipe.name} needs more nodes than {definition.name} has");

        for (int slot = 0; slot < amounts.Length; slot++)
        {
            ResourceAmount amount = amounts[slot];
            NodeDefinition node = definition.Nodes[nodes[slot]];
            string place = $"node {nodes[slot]} of {definition.name}";

            if (amount.Resource == null)
                throw new InvalidOperationException($"{recipe.name} has an empty resource slot");
            if (amount.Resource.Kind != node.Kind)
                throw new InvalidOperationException($"{recipe.name}: {amount.Resource.name} doesn't fit {place}");
            if (amount.Amount > node.Capacity)
                throw new InvalidOperationException($"{recipe.name}: {place} is too small");
        }
    }
}
