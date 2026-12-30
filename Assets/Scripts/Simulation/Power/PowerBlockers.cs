using System.Collections.Generic;

// Finds the full building that keeps power from getting to a machine, so its sign can say which one that is.
// Belongs to a PowerGrid.
public class PowerBlockers
{
    private const int MostSearches = 5;   // per step, so a big factory with too few poles doesn't get slow

    private readonly List<PowerGridNode> givers;   // generators and batteries
    private readonly List<PowerGridNode> reached = new();
    private int searches;   // in this step
    private int round;

    public PowerBlockers(List<PowerGridNode> givers) => this.givers = givers;

    public void StartStep() => searches = 0;

    // Null if it can't be told
    public PowerGridNode Find(PowerGridNode machine)
    {
        if (searches == 0) Search();
        PowerGridNode found = GetFound(machine);
        if (found != null || searches >= MostSearches) return found;

        Search();   // the last bit of room may just have been used
        return GetFound(machine);
    }

    private PowerGridNode GetFound(PowerGridNode machine) => machine.BlockerRound == round ? machine.Blocker : null;

    // Goes out from all generators and batteries that still have power, straight through the full buildings,
    // and remembers for each building which full one was the last on the way
    private void Search()
    {
        searches++;
        round++;
        reached.Clear();
        foreach (PowerGridNode giver in givers)
            if (giver.CanGive > PowerGridNode.Tiny) Reach(giver, null);

        for (int i = 0; i < reached.Count; i++)   // the list grows while it goes through
        {
            PowerGridNode node = reached[i];
            PowerGridNode blocker = node.LetsThrough ? node.Blocker : node;
            foreach (PowerLink link in node.Links)
                if (link.To.BlockerRound != round) Reach(link.To, blocker);
        }
    }

    private void Reach(PowerGridNode node, PowerGridNode blocker)
    {
        node.BlockerRound = round;
        node.Blocker = blocker;
        reached.Add(node);
    }
}
