using System;
using System.Collections.Generic;

// Moves power from every Supply to every Need, along the direction of the wires. A building splits what it gets
// evenly over the wires that leave it. What one of them doesn't need goes to the others, and what none of them
// needs is what a battery keeps.
//
// It goes round in rounds, all within one step of the game, so power is everywhere at once:
// 1. FindOrder follows the wires from everything that can give power.
// 2. Offer goes from the sources to the ends and adds up how much could get where.
// 3. Ask goes back and adds up how much is needed there.
// 4. Give goes from the sources to the ends again and moves it.
// One round is enough for most factories. Another one is for what is still missing, when one of several ways turned
// out to be full or empty.
//
// In a circle there is always a wire that goes back to where the round came from, and that one is left out. The next
// round starts from what can still give power by then, so it can be another one. That way power never runs in circles.
public class PowerSpreader
{
    private const int MostRounds = 8;            // what is still missing then has to wait for the next step
    private const double Enough = 0.9995;        // part of a need, with more nothing is missing
    private const double LeastProgress = 0.01;   // part of what is missing

    private readonly List<PowerNode> order = new();   // every building comes after the ones it gets power from
    private readonly Stack<PowerNode> path = new();
    private int round;

    public void Spread(List<PowerNode> givers)
    {
        for (int i = 0; i < MostRounds; i++)
        {
            FindOrder(givers);
            Offer();
            if (!Ask()) return;
            if (!Give()) return;
        }
    }

    // Goes as deep as it can first. A building is done when everything behind it is, so done last = comes first.
    private void FindOrder(List<PowerNode> givers)
    {
        round++;
        order.Clear();
        foreach (PowerNode giver in givers)
        {
            if (giver.HasSupply && giver.Round != round) Enter(giver);
            while (path.Count > 0)
            {
                PowerNode node = path.Peek();
                bool isDone = node.NextOut == node.Out.Length || !(node.HasSupply || node.LetsThrough);
                if (isDone) order.Add(path.Pop());
                else
                {
                    PowerNode next = node.Out[node.NextOut++].To;
                    if (next.Round != round) Enter(next);
                }
            }
        }
        order.Reverse();
        for (int i = 0; i < order.Count; i++) order[i].Place = i;
    }

    private void Enter(PowerNode node)
    {
        node.Round = round;
        node.NextOut = 0;
        path.Push(node);
    }

    // A wire that goes back in the order closes a circle
    private bool IsUsed(PowerLink link) => link.From.Round == round && link.From.Place < link.To.Place;

    private void Offer()
    {
        foreach (PowerNode node in order)
        {
            node.Arrived = 0.0;
            node.OfferedDirect = 0.0;
            node.OfferedPassing = 0.0;
            foreach (PowerLink link in node.In)
            {
                PowerNode from = link.From;
                bool isUsed = IsUsed(link);
                link.Direct = isUsed ? from.Supply : 0.0;
                link.Passing = isUsed ? Math.Min(from.PassLeft, from.OfferedDirect + from.OfferedPassing) : 0.0;
                node.OfferedDirect += link.Direct;
                node.OfferedPassing += link.Passing;
            }
            foreach (PowerLink link in node.Out) link.Ask = 0.0;
        }
    }

    // False if nobody needs what is offered
    private bool Ask()
    {
        bool isNeeded = false;
        for (int i = order.Count - 1; i >= 0; i--)
        {
            PowerNode node = order[i];
            node.Asked = 0.0;
            foreach (PowerLink link in node.Out) node.Asked += link.Ask;
            isNeeded |= node.HasSupply && node.Asked > PowerNode.Tiny;

            // First what is right in front of it. What comes from further away may be used up on the way here.
            // Every wire is asked for the same part of what it can bring.
            double wanted = node.Need + Math.Min(node.PassLeft, Math.Max(0.0, node.Asked - node.Supply));
            double direct = GetPart(wanted, node.OfferedDirect);
            double passing = GetPart(wanted - node.OfferedDirect, node.OfferedPassing);
            foreach (PowerLink link in node.In) link.Ask = link.Direct * direct + link.Passing * passing;
        }
        return isNeeded;
    }

    private static double GetPart(double wanted, double offered) =>
        wanted <= 0.0 || offered <= 0.0 ? 0.0 : Math.Min(1.0, wanted / offered);

    // False if everyone it can get to has enough, or if another round would hardly add anything
    private bool Give()
    {
        double missing = 0.0, used = 0.0;
        foreach (PowerNode node in order)
        {
            double kept = node.KeepsLeftovers ? Math.Min(node.Arrived, Math.Min(node.Asked, node.PassLeft)) : 0.0;
            double taken = Math.Min(node.Need, node.Arrived - kept);
            node.Taken += taken;
            node.Need = taken >= node.Need * Enough ? 0.0 : node.Need - taken;
            missing += node.Need;
            used += taken;

            double passing = node.Arrived - taken;
            double given = Math.Min(node.Asked, node.Supply + passing);
            passing = Math.Min(passing, given);
            node.PassLeft -= passing;
            node.Supply -= given - passing;
            Split(node, given);
        }
        return used > missing * LeastProgress;
    }

    private static void Split(PowerNode node, double amount)
    {
        if (amount <= 0.0) return;
        if (amount >= node.Asked)
        {
            foreach (PowerLink link in node.Out) Send(link, link.Ask);
            return;
        }

        // Too little. Wires that ask for less than an even share get that, and leave more for the others.
        int waiting = node.Out.Length;
        foreach (PowerLink link in node.Out) link.IsServed = false;
        bool hasServed = true;
        while (hasServed)
        {
            hasServed = false;
            double share = amount / waiting;
            foreach (PowerLink link in node.Out)
            {
                if (link.IsServed || link.Ask > share) continue;
                Send(link, link.Ask);
                amount -= link.Ask;
                waiting--;
                link.IsServed = hasServed = true;
            }
        }
        foreach (PowerLink link in node.Out)
            if (!link.IsServed) Send(link, amount / waiting);
    }

    private static void Send(PowerLink link, double amount)
    {
        link.Moved += amount;
        link.To.Arrived += amount;
    }
}
