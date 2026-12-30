using System.Collections.Generic;
using UnityEngine;

// Finds the closest generator or battery for every building of a PowerGrid, and moves power along the way there.
// FindAllWays does that for all buildings at once, which is a lot faster than each machine looking for itself.
//
// During a step buildings only get fuller and sources emptier, so a way stays right until something on it is used up.
// Only then the machine needs another one. TryFindOtherWay looks close by first, for that machine alone. If there is
// nothing among the closest buildings, FindAllWays runs again for all of them.
public class PowerSearch
{
    public const int Count = 3;             // a grid has three of them, see PowerGridNode.Ways

    private const int NearbySize = 200;     // buildings to look at before it's better to find all ways again
    private const int MostAttempts = 3;     // ways to try before giving up in this step

    private readonly int index;             // which of the ways in a PowerGridNode are its own
    private readonly List<PowerGridNode> ends;  // the buildings a way can lead to, all with the same role
    private readonly PowerRole endRole;
    private readonly bool isCharging;       // power goes to the end instead of coming from there

    private readonly List<PowerGridNode> reached = new();   // by the last search, closest first
    private bool hasWays;
    private int round;
    private int triedRound;

    public PowerSearch(int index, PowerRole endRole, List<PowerGridNode> ends, bool isCharging)
    {
        this.index = index;
        this.endRole = endRole;
        this.ends = ends;
        this.isCharging = isCharging;
    }

    // Every step starts with new ways, because everything has room again
    public void StartStep() => hasWays = false;

    // Moves power between a building and the closest end it can reach.
    // Returns how many kJ that was, 0 if there is no way left.
    public float Move(PowerGridNode start, float wanted)
    {
        for (int attempt = 0; attempt < MostAttempts; attempt++)
        {
            if (!hasWays) FindAllWays();
            if (start.Ways[index].Round != round) return 0f;   // no way leads here

            float amount = GetPossible(start, wanted);
            if (amount > PowerGridNode.Tiny)
            {
                MoveAlong(start, amount);
                return amount;
            }

            // Something on the way was used up
            if (TryFindOtherWay(start, NearbySize, out bool sawEverything)) continue;
            if (sawEverything) return 0f;
            hasWays = false;
        }
        return 0f;
    }

    // All buildings that power can still get to from this one, itself included. Stays right until the next call.
    public List<PowerGridNode> GetReachable(PowerGridNode start)
    {
        TryFindOtherWay(start, int.MaxValue, out _);   // for what it leaves in reached. There is usually no way left.
        return reached;
    }

    // kJ that an end can still give or take, 0 for a building that isn't an end
    private float GetAmount(PowerGridNode node)
    {
        if (node.Power.Role != endRole) return 0f;
        return isCharging ? node.CanStore : node.CanGive;
    }

    // How much fits through everything on the way
    private float GetPossible(PowerGridNode start, float wanted)
    {
        float possible = wanted;
        PowerLink link = start.Ways[index].Next;
        while (link != null)
        {
            PowerGridNode node = link.To;
            link = node.Ways[index].Next;
            bool isEnd = link == null;
            possible = Mathf.Min(possible, isEnd ? GetAmount(node) : node.PassLeft);
        }
        return possible;
    }

    private void MoveAlong(PowerGridNode start, float amount)
    {
        float direction = isCharging ? 1f : -1f;   // the way always leads to the end, the power may come from there
        PowerLink link = start.Ways[index].Next;
        while (link != null)
        {
            PowerGridNode node = link.To;
            link.Line.Moved += amount * (link.Sign * direction);

            link = node.Ways[index].Next;
            // What a battery or generator gives or takes itself doesn't count as passing through
            if (link == null) node.Store(amount * direction);
            else node.PassLeft -= amount;
        }
    }

    // Goes out from all ends at the same time, so the first way that gets to a building is the shortest
    private void FindAllWays()
    {
        hasWays = true;
        round++;
        reached.Clear();
        foreach (PowerGridNode end in ends)
            if (GetAmount(end) > PowerGridNode.Tiny) Reach(end, null);

        for (int i = 0; i < reached.Count; i++)   // the list grows while it goes through
            foreach (PowerLink link in reached[i].Links)
                if (link.To.Ways[index].Round != round) Reach(link.To, link.Back);
    }

    private void Reach(PowerGridNode node, PowerLink next)
    {
        node.Ways[index].Round = round;
        node.Ways[index].Next = next;
        if (next == null || node.LetsThrough) reached.Add(node);
    }

    // There is often another end close by, and finding that is a lot less work than finding all ways
    // again. False if there is none among the first buildings it gets to, which are in reached afterwards.
    private bool TryFindOtherWay(PowerGridNode start, int mostBuildings, out bool sawEverything)
    {
        sawEverything = false;
        triedRound++;
        reached.Clear();
        reached.Add(start);
        start.Ways[index].TriedRound = triedRound;
        start.Ways[index].TriedNext = null;

        for (int i = 0; i < reached.Count && reached.Count < mostBuildings; i++)
            foreach (PowerLink link in reached[i].Links)
            {
                PowerGridNode node = link.To;
                if (node.Ways[index].TriedRound == triedRound) continue;
                node.Ways[index].TriedRound = triedRound;
                node.Ways[index].TriedNext = link.Back;

                if (GetAmount(node) > PowerGridNode.Tiny)
                {
                    UseWayTo(node, start);
                    return true;
                }
                if (node.LetsThrough) reached.Add(node);
            }
        sawEverything = reached.Count < mostBuildings;
        return false;
    }

    // The search went from the start to the end, so its links lead back to the start. This turns them around.
    private void UseWayTo(PowerGridNode end, PowerGridNode start)
    {
        end.Ways[index].Next = null;
        PowerGridNode node = end;
        while (node != start)
        {
            PowerLink back = node.Ways[index].TriedNext;
            node = back.To;
            node.Ways[index].Next = back.Back;
        }
    }
}
