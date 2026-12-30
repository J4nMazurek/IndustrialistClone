using System.Collections.Generic;

// Finds the full building that keeps power from getting to a machine, so its sign can say which one that is
public class PowerBlockers
{
    private readonly List<PowerNode> reached = new();
    private int round;

    // Goes out from everything that still has power, straight through the full buildings, and remembers for each
    // building which full one was the last on the way
    public void Search(List<PowerNode> givers)
    {
        round++;
        reached.Clear();
        foreach (PowerNode giver in givers)
            if (giver.HasSupply) Reach(giver, null);

        for (int i = 0; i < reached.Count; i++)   // the list grows while it goes through
        {
            PowerNode node = reached[i];
            // What it gives itself doesn't have to pass through it
            PowerNode blocker = node.LetsThrough || node.HasSupply ? node.Blocker : node;
            foreach (PowerLink link in node.Out)
                if (link.To.BlockerRound != round) Reach(link.To, blocker);
        }
    }

    // Null if there is no power left anywhere before this machine, or nothing is full
    public PowerNode Find(PowerNode machine) => machine.BlockerRound == round ? machine.Blocker : null;

    private void Reach(PowerNode node, PowerNode blocker)
    {
        node.BlockerRound = round;
        node.Blocker = blocker;
        reached.Add(node);
    }
}
