using System;
using System.Collections.Generic;
using UnityEngine;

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

    private readonly int[] inputNodes;
    private readonly int[] outputNodes;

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

    // Changing the recipe empties the machine. Pass null to clear it.
    public void SetRecipe(RecipeDefinition recipe)
    {
        if (recipe != null)
        {
            if (recipe.Duration <= 0f)
                throw new InvalidOperationException($"{recipe.name} needs a duration above 0");

            CheckSlots(recipe, recipe.Inputs, inputNodes);
            CheckSlots(recipe, recipe.Outputs, outputNodes);
        }

        ActiveRecipe = recipe;
        IsWorking = false;
        ProductionProgress = 0f;

        foreach (NodeState node in Nodes)
        {
            node.Resource = null;
            node.Amount = 0;
        }
    }

    public void Tick(float deltaTime)
    {
        if (ActiveRecipe == null)
            return;

        if (!IsWorking)
        {
            if (!CanStart())
                return;

            TakeInputs();
            IsWorking = true;
        }

        ProductionProgress += deltaTime / ActiveRecipe.Duration;

        if (ProductionProgress < 1f)
            return;

        AddOutputs();
        IsWorking = false;
        ProductionProgress = 0f;
    }

    // For pipes: returns how much actually went in
    public int Insert(int nodeIndex, ResourceDefinition resource, int amount)
    {
        int slot = Array.IndexOf(inputNodes, nodeIndex);

        if (ActiveRecipe == null || amount <= 0 || slot < 0 || slot >= ActiveRecipe.Inputs.Length)
            return 0;

        if (ActiveRecipe.Inputs[slot].Resource != resource)
            return 0;

        NodeState node = Nodes[nodeIndex];
        int accepted = Mathf.Min(amount, Definition.Nodes[nodeIndex].Capacity - node.Amount);

        if (accepted <= 0)
            return 0;

        node.Resource = resource;
        node.Amount += accepted;
        return accepted;
    }

    // For pipes: returns how much actually came out
    public int Extract(int nodeIndex, int amount, out ResourceDefinition resource)
    {
        NodeState node = Nodes[nodeIndex];
        resource = node.Resource;

        if (amount <= 0 || Definition.Nodes[nodeIndex].Direction != NodeDirection.Output)
            return 0;

        int taken = Mathf.Min(amount, node.Amount);
        Remove(node, taken);
        return taken;
    }

    private bool CanStart()
    {
        for (int i = 0; i < ActiveRecipe.Inputs.Length; i++)
        {
            ResourceAmount need = ActiveRecipe.Inputs[i];
            NodeState node = Nodes[inputNodes[i]];

            if (node.Resource != need.Resource || node.Amount < need.Amount)
                return false;
        }

        for (int i = 0; i < ActiveRecipe.Outputs.Length; i++)
        {
            int index = outputNodes[i];

            if (Nodes[index].Amount + ActiveRecipe.Outputs[i].Amount > Definition.Nodes[index].Capacity)
                return false;
        }

        return true;
    }

    private void TakeInputs()
    {
        for (int i = 0; i < ActiveRecipe.Inputs.Length; i++)
            Remove(Nodes[inputNodes[i]], ActiveRecipe.Inputs[i].Amount);
    }

    private void AddOutputs()
    {
        for (int i = 0; i < ActiveRecipe.Outputs.Length; i++)
        {
            NodeState node = Nodes[outputNodes[i]];
            node.Resource = ActiveRecipe.Outputs[i].Resource;
            node.Amount += ActiveRecipe.Outputs[i].Amount;
        }
    }

    private static void Remove(NodeState node, int amount)
    {
        node.Amount -= amount;

        if (node.Amount == 0)
            node.Resource = null;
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