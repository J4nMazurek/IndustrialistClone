using System.Collections.Generic;
using UnityEngine;

// Which resources are inside a pipe network and how much of each, evened out over time.
// Pipes that are empty between two bursts don't look empty.
public class ResourceMix
{
    public class Share
    {
        public ResourceDefinition Resource;
        public float Amount, Temperature;
    }

    private const float LeastAmount = 0.5f;   // less than this of an item counts as gone

    public List<Share> Shares { get; } = new();
    public float Amount { get; private set; }     // of all shares together
    public float Presence { get; private set; }   // 0 = nothing to show, 1 = something
    public float Fullness => Amount / Mathf.Max(1f, capacity);   // 0 to 1

    private readonly ResourceKind kind;
    private readonly PipeContentsSettings settings;
    private float capacity;

    public ResourceMix(ResourceKind kind, PipeContentsSettings settings)
    {
        this.kind = kind;
        this.settings = settings;
    }

    public ResourceMix Copy()
    {
        ResourceMix copy = new(kind, settings) { Amount = Amount, Presence = Presence, capacity = capacity };
        foreach (Share share in Shares)
            copy.Shares.Add(new Share { Resource = share.Resource, Amount = share.Amount, Temperature = share.Temperature });
        return copy;
    }

    // isInstant = show what is really inside right away
    public void Update(PipeNetwork network, bool isMoving, float deltaTime, bool isInstant)
    {
        capacity = network.Capacity;
        bool isEmpty = network.Contents.Count == 0;
        Presence = Mathf.MoveTowards(Presence, isEmpty && !isMoving ? 0f : 1f, deltaTime / settings.AppearTime);
        if (isEmpty)
        {
            if (Presence > 0f) return;
            Shares.Clear();
            Amount = 0f;
            return;
        }

        float blend = isInstant ? 1f : 1f - Mathf.Exp(-settings.AmountSmoothing * deltaTime);
        foreach (NodeState content in network.Contents)
        {
            if (content.Resource == null || content.Amount <= 0) continue;
            Share share = Find(content.Resource);
            if (share == null)
            {
                share = new Share { Resource = content.Resource, Temperature = content.Temperature };
                Shares.Add(share);
            }
            share.Temperature = Mathf.Lerp(share.Temperature, content.Temperature, blend);
        }

        Amount = 0f;
        for (int i = Shares.Count - 1; i >= 0; i--)
        {
            Share share = Shares[i];
            int realAmount = GetAmount(network, share.Resource);
            share.Amount = Mathf.Lerp(share.Amount, realAmount, blend);

            // Fluids don't mix, so an old one makes way right away
            if (realAmount <= 0 && (share.Amount < LeastAmount || kind == ResourceKind.Fluid)) Shares.RemoveAt(i);
            else Amount += share.Amount;
        }
    }

    public Share Find(ResourceDefinition resource)
    {
        foreach (Share share in Shares)
            if (share.Resource == resource) return share;
        return null;
    }

    private static int GetAmount(PipeNetwork network, ResourceDefinition resource)
    {
        foreach (NodeState content in network.Contents)
            if (content.Resource == resource) return content.Amount;
        return 0;
    }
}
