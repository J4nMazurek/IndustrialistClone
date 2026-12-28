using System;
using System.Collections.Generic;
using UnityEngine;

// What a machine is doing, or why it isn't
public enum BuildStatus { NoRecipe, Working, Ready, MissingInput, TooCold, TooHot, OutputFull }

public class Build
{
    public int InstanceID { get; }
    public BuildDefinition Definition { get; }
    public int DefinitionID => Definition.ID;

    public Vector2Int Position { get; }   // bottom-left cell
    public int Rotation { get; }          // quarter turns, 0 to 3

    // Size on the grid after rotation
    public Vector2Int Size => Rotation % 2 == 0
        ? Definition.Size
        : new Vector2Int(Definition.Size.y, Definition.Size.x);

    public NodeState[] Nodes { get; }     // same order as Definition.Nodes

    public RecipeDefinition ActiveRecipe { get; private set; }
    public bool IsWorking { get; private set; }
    public float ProductionProgress { get; private set; }   // 0 to 1

    // True for pumps, drills and so on
    public bool TakesFromGround => ActiveRecipe != null && ActiveRecipe.Inputs.Length == 0;

    private readonly int[] inputNodes;
    private readonly int[] outputNodes;
    private float[] takenTemperatures = Array.Empty<float>();   // of the inputs that are being worked on
    private bool picksRecipe;       // takes the recipe that fits what arrives
    private float passProgress;     // 0 to 1, see PassOn

    public Build(int instanceID, BuildDefinition definition, Vector2Int position, int rotation = 0)
    {
        InstanceID = instanceID;
        Definition = definition;
        Position = position;
        Rotation = ((rotation % 4) + 4) % 4;

        Nodes = new NodeState[definition.Nodes.Length];
        for (int i = 0; i < Nodes.Length; i++)
            Nodes[i] = new NodeState();

        inputNodes = FindNodes(NodeDirection.Input);
        outputNodes = FindNodes(NodeDirection.Output);

        // Machines with a single recipe don't need the player to choose
        if (definition.Recipes.Length == 1)
            SetRecipe(definition.Recipes[0]);
        else
            picksRecipe = true;
    }

    // The cell a pipe needs to be in to reach this node, with the building's rotation applied
    public Vector2Int GetPipeCell(int nodeIndex) => ToWorldCell(Definition.Nodes[nodeIndex].PipeCell);

    // The building's own cell behind that node
    public Vector2Int GetNodeCell(int nodeIndex) =>
        ToWorldCell(Definition.Nodes[nodeIndex].GetCell(Definition.Size));

    private Vector2Int ToWorldCell(Vector2Int cell)
    {
        Vector2Int size = Definition.Size;
        for (int i = 0; i < Rotation; i++)
        {
            cell = new Vector2Int(cell.y, size.x - 1 - cell.x);
            size = new Vector2Int(size.y, size.x);
        }
        return Position + cell;
    }

    // Changing the recipe empties the machine. Pass null to clear it, then the machine picks one itself.
    public void SetRecipe(RecipeDefinition recipe)
    {
        if (recipe != null) CheckRecipe(recipe);

        ActiveRecipe = recipe;
        picksRecipe = recipe == null;
        IsWorking = false;
        ProductionProgress = passProgress = 0f;

        foreach (NodeState node in Nodes)
            node.Clear();
    }

    public void Tick(float deltaTime)
    {
        if (ActiveRecipe == null)
            return;

        if (!IsWorking)
        {
            BuildStatus status = GetStatus(out int slot);
            if (status != BuildStatus.Ready)
            {
                CoolDown(deltaTime);
                if (status == BuildStatus.TooCold) PassOn(slot, deltaTime);
                return;
            }

            TakeInputs();
            IsWorking = true;
        }

        ProductionProgress += deltaTime / ActiveRecipe.Duration;

        if (ProductionProgress < 0.9999f)   // many small steps don't add up to exactly 1
            return;

        AddOutputs();
        IsWorking = false;
        ProductionProgress = 0f;
    }

    // slot is the input or output of the recipe that holds the machine up
    public BuildStatus GetStatus(out int slot)
    {
        slot = 0;
        if (ActiveRecipe == null) return BuildStatus.NoRecipe;
        if (IsWorking) return BuildStatus.Working;

        // Temperature first, so a fluid that is too cold can move on while something else is missing
        for (slot = 0; slot < ActiveRecipe.Inputs.Length; slot++)
        {
            ResourceAmount need = ActiveRecipe.Inputs[slot];
            NodeState node = Nodes[inputNodes[slot]];
            if (need.Resource.Kind != ResourceKind.Fluid || !HasEnough(slot)) continue;

            if (need.NeedsAbove != 0f && node.Temperature < need.NeedsAbove) return BuildStatus.TooCold;
            if (need.NeedsBelow != 0f && node.Temperature >= need.NeedsBelow) return BuildStatus.TooHot;
        }

        for (slot = 0; slot < ActiveRecipe.Inputs.Length; slot++)
            if (!HasEnough(slot)) return BuildStatus.MissingInput;

        for (slot = 0; slot < ActiveRecipe.Outputs.Length; slot++)
            if (!HasRoom(slot, ActiveRecipe.Outputs[slot].Amount)) return BuildStatus.OutputFull;

        slot = 0;
        return BuildStatus.Ready;
    }

    public NodeState GetInput(int slot) => Nodes[inputNodes[slot]];
    public NodeState GetOutput(int slot) => Nodes[outputNodes[slot]];
    public int GetInputCapacity(int slot) => Definition.Nodes[inputNodes[slot]].Capacity;
    public int GetOutputCapacity(int slot) => Definition.Nodes[outputNodes[slot]].Capacity;

    // For pipes: returns how much actually went in
    public int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        int slot = Array.IndexOf(inputNodes, nodeIndex);

        if (amount <= 0 || slot < 0)
            return 0;

        if (!Needs(ActiveRecipe, slot, resource) && !TryPickRecipe(slot, resource))
            return 0;

        NodeState node = Nodes[nodeIndex];
        int accepted = Mathf.Min(amount, Definition.Nodes[nodeIndex].Capacity - node.Amount);

        if (accepted <= 0)
            return 0;

        node.Add(resource, accepted, temperature);
        return accepted;
    }

    // For pipes: returns how much actually came out
    public int Extract(int nodeIndex, int amount, out ResourceDefinition resource, out float temperature)
    {
        NodeState node = Nodes[nodeIndex];
        resource = node.Resource;
        temperature = node.Temperature;

        if (amount <= 0 || Definition.Nodes[nodeIndex].Direction != NodeDirection.Output)
            return 0;

        int taken = Mathf.Min(amount, node.Amount);
        node.Remove(taken);
        return taken;
    }

    private static bool Needs(RecipeDefinition recipe, int slot, ResourceDefinition resource) =>
        recipe != null && slot < recipe.Inputs.Length && recipe.Inputs[slot].Resource == resource;

    // A machine with several recipes takes the only one that fits what arrives and what it still holds
    private bool TryPickRecipe(int slot, ResourceDefinition resource)
    {
        if (!picksRecipe || IsWorking) return false;

        RecipeDefinition found = null;
        foreach (RecipeDefinition recipe in Definition.Recipes)
        {
            if (!Needs(recipe, slot, resource) || !FitsContents(recipe)) continue;
            if (found != null) return false;   // can't tell yet, another input has to decide
            found = recipe;
        }
        if (found == null) return false;

        CheckRecipe(found);
        ActiveRecipe = found;
        passProgress = 0f;
        return true;
    }

    private bool FitsContents(RecipeDefinition recipe)
    {
        return Fits(recipe.Inputs, inputNodes) && Fits(recipe.Outputs, outputNodes);

        bool Fits(ResourceAmount[] amounts, int[] nodes)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                ResourceDefinition held = Nodes[nodes[i]].Resource;
                if (held != null && (i >= amounts.Length || amounts[i].Resource != held)) return false;
            }
            return true;
        }
    }

    private bool HasEnough(int slot)
    {
        ResourceAmount need = ActiveRecipe.Inputs[slot];
        NodeState node = Nodes[inputNodes[slot]];
        return node.Resource == need.Resource && node.Amount >= need.Amount;
    }

    private bool HasRoom(int slot, int amount) =>
        Nodes[outputNodes[slot]].Amount + amount <= GetOutputCapacity(slot);

    private void TakeInputs()
    {
        takenTemperatures = new float[ActiveRecipe.Inputs.Length];
        for (int i = 0; i < ActiveRecipe.Inputs.Length; i++)
        {
            NodeState node = Nodes[inputNodes[i]];
            takenTemperatures[i] = node.Temperature;
            node.Remove(ActiveRecipe.Inputs[i].Amount);
        }
    }

    private void AddOutputs()
    {
        for (int i = 0; i < ActiveRecipe.Outputs.Length; i++)
        {
            ResourceAmount output = ActiveRecipe.Outputs[i];
            Nodes[outputNodes[i]].Add(output.Resource, output.Amount, GetTemperature(output));
        }
    }

    // How hot something comes out
    private float GetTemperature(ResourceAmount output)
    {
        if (!output.IsHeated)
            return output.Temperature != 0f ? output.Temperature : output.Resource.Temperature;

        float start = output.Resource.Temperature;
        for (int i = 0; i < ActiveRecipe.Inputs.Length; i++)
            if (ActiveRecipe.Inputs[i].Resource == output.Resource) start = takenTemperatures[i];
        return Heat.Raise(start, UnityEngine.Random.Range(output.HeatsBy.x, output.HeatsBy.y), output.Temperature);
    }

    // Fluids that stand still in a machine that isn't working
    private void CoolDown(float deltaTime)
    {
        for (int i = 0; i < Nodes.Length; i++)
            if (Definition.Nodes[i].Kind == ResourceKind.Fluid && Nodes[i].Amount > 0)
                Nodes[i].Temperature = Heat.CoolInMachine(Nodes[i].Temperature, deltaTime);
    }

    // A fluid that is too cold would block the machine for good, because it only gets colder. If the same
    // fluid also comes out, it flows straight through at normal speed, so a loop can heat it up again.
    private void PassOn(int inputSlot, float deltaTime)
    {
        ResourceAmount input = ActiveRecipe.Inputs[inputSlot];
        int outputSlot = Array.FindIndex(ActiveRecipe.Outputs, output => output.Resource == input.Resource);
        if (outputSlot < 0) return;

        passProgress = Mathf.Min(passProgress + deltaTime / ActiveRecipe.Duration, 1f);
        if (passProgress < 0.9999f || !HasRoom(outputSlot, input.Amount)) return;

        passProgress = 0f;
        NodeState node = Nodes[inputNodes[inputSlot]];
        Nodes[outputNodes[outputSlot]].Add(input.Resource, input.Amount, node.Temperature);
        node.Remove(input.Amount);
    }

    private int[] FindNodes(NodeDirection direction)
    {
        List<int> found = new();

        for (int i = 0; i < Definition.Nodes.Length; i++)
            if (Definition.Nodes[i].Direction == direction)
                found.Add(i);

        return found.ToArray();
    }

    // Catches setup mistakes right away instead of a machine that silently never runs
    private void CheckRecipe(RecipeDefinition recipe)
    {
        if (recipe.Duration <= 0f)
            throw new InvalidOperationException($"{recipe.name} needs a duration above 0");

        CheckSlots(recipe, recipe.Inputs, inputNodes);
        CheckSlots(recipe, recipe.Outputs, outputNodes);
    }

    private void CheckSlots(RecipeDefinition recipe, ResourceAmount[] amounts, int[] nodes)
    {
        if (amounts.Length > nodes.Length)
            throw new InvalidOperationException($"{recipe.name} needs more nodes than {Definition.name} has");

        for (int i = 0; i < amounts.Length; i++)
        {
            NodeDefinition node = Definition.Nodes[nodes[i]];

            if (amounts[i].Resource == null)
                throw new InvalidOperationException($"{recipe.name} has an empty resource slot");

            if (amounts[i].Resource.Kind != node.Kind)
                throw new InvalidOperationException($"{recipe.name}: {amounts[i].Resource.name} doesn't fit node {nodes[i]} of {Definition.name}");

            if (amounts[i].Amount > node.Capacity)
                throw new InvalidOperationException($"{recipe.name}: node {nodes[i]} of {Definition.name} is too small");
        }
    }
}