using System.Collections.Generic;
using UnityEngine;

// Different things together in one place, like in a warehouse or a truck
public class Stock
{
    public IReadOnlyList<NodeState> Contents => contents;   // one for every resource, the one that came first in front
    public int Amount { get; private set; }

    private readonly List<NodeState> contents = new();

    public void Add(ResourceDefinition resource, int amount, float temperature)
    {
        if (amount <= 0) return;

        NodeState content = Find(resource);
        if (content == null) contents.Add(content = new NodeState());
        content.Add(resource, amount, temperature);
        Amount += amount;
    }

    public int GetAmount(ResourceDefinition resource) => Find(resource)?.Amount ?? 0;

    // Moves at most this much of one resource. Returns how much it was.
    public int MoveTo(NodeState target, ResourceDefinition resource, int amount)
    {
        NodeState content = Find(resource);
        if (content == null) return 0;

        int moved = Mathf.Min(amount, content.Amount);
        if (moved <= 0) return 0;
        target.Add(resource, moved, content.Temperature);
        Remove(content, moved);
        return moved;
    }

    // Moves at most this much of anything, starting with what came first
    public void MoveTo(Stock target, int amount)
    {
        while (amount > 0 && contents.Count > 0)
        {
            NodeState first = contents[0];
            int moved = Mathf.Min(amount, first.Amount);
            target.Add(first.Resource, moved, first.Temperature);
            Remove(first, moved);
            amount -= moved;
        }
    }

    // Takes away at most this much, starting with what came first
    public void Remove(int amount)
    {
        while (amount > 0 && contents.Count > 0)
        {
            int removed = Mathf.Min(amount, contents[0].Amount);
            Remove(contents[0], removed);
            amount -= removed;
        }
    }

    public void Clear()
    {
        contents.Clear();
        Amount = 0;
    }

    public bool HoldsOtherThan(ResourceDefinition resource)
    {
        foreach (NodeState content in contents)
            if (content.Resource != resource) return true;
        return false;
    }

    private void Remove(NodeState content, int amount)
    {
        content.Remove(amount);
        Amount -= amount;
        if (content.Amount <= 0) contents.Remove(content);
    }

    private NodeState Find(ResourceDefinition resource)
    {
        foreach (NodeState content in contents)
            if (content.Resource == resource) return content;
        return null;
    }
}
