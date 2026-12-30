using System;
using System.Collections.Generic;

// Who gets how much power. Belongs to a World. Each step goes like this:
// 1. Machines get power from the generators.
// 2. Machines that need more get it from the batteries.
// 3. What the generators have left goes into the batteries. They keep a little of what is left then, the rest is lost.
// 4. Batteries send what they hold on to the batteries after them. So the last one of a line fills first, and the
//    first one is empty first.
// Power only goes the way the wires point. PowerSpreader decides how it is split.
public class Electricity
{
    // Parts of what a machine needs
    private const float Enough = 0.999f;   // rounding errors shouldn't slow a machine down
    private const float Least = 0.01f;     // with less than this it stands still

    private readonly World world;
    private readonly PowerSpreader spreader = new();
    private readonly PowerBlockers blockers = new();
    private bool isOutdated;

    private readonly List<PowerNode> all = new();
    private readonly List<PowerNode> machines = new();
    private readonly List<PowerNode> generators = new();
    private readonly List<PowerNode> batteries = new();
    private readonly List<PowerNode> lineBatteries = new();     // the ones that power never comes back to
    private readonly List<PowerNode> circleBatteries = new();   // and the others
    private readonly List<PowerNode> givers = new();   // generators and batteries
    private readonly List<PowerLink> links = new();

    public Electricity(World world) => this.world = world;

    // Call it after a change to wires. The next step looks at all of them again.
    public void MarkOutdated() => isOutdated = true;

    public void Tick(float deltaTime)
    {
        if (isOutdated) Rebuild();
        StartStep(deltaTime);
        FeedMachines(deltaTime);
        ChargeBatteries(deltaTime);
        ReportResults(deltaTime);
    }

    // ---- A step ----

    private void StartStep(float deltaTime)
    {
        foreach (PowerNode node in all)
        {
            node.MostPass = node.PassLeft = node.Power.PassesOn * deltaTime;
            node.Supply = node.Need = node.Taken = node.Given = 0.0;
        }
        foreach (PowerLink link in links) link.Moved = 0.0;
        foreach (PowerNode generator in generators) generator.Supply = generator.Build.Stored;
        foreach (PowerNode machine in machines)
            if (machine.Build.WantsPower) machine.Need = machine.Power.Kilowatts * deltaTime;
    }

    private void FeedMachines(float deltaTime)
    {
        spreader.Spread(generators);
        if (IsMissing(machines)) SpreadCharge(batteries, deltaTime);

        blockers.Search(givers);
        foreach (PowerNode machine in machines) Feed(machine, deltaTime);
    }

    private void Feed(PowerNode machine, float deltaTime)
    {
        Build build = machine.Build;
        build.BlockedBy = null;
        if (!build.WantsPower) return;

        float share = (float)(machine.Taken / (machine.Power.Kilowatts * deltaTime));
        bool hasEnough = share >= Enough;
        build.SetPower(hasEnough ? 1f : share < Least ? 0f : share, deltaTime);
        if (hasEnough) return;

        PowerNode blocker = blockers.Find(machine);
        if (blocker != null) build.BlockedBy = blocker.Build;
    }

    private void ChargeBatteries(float deltaTime)
    {
        foreach (PowerNode machine in machines) machine.Need = 0.0;
        foreach (PowerNode battery in batteries)
        {
            double room = battery.Power.Capacity - battery.Build.Stored + battery.Given;
            battery.Need = Math.Min(room, battery.Power.Kilowatts * deltaTime);
            battery.Supply = 0.0;
        }
        if (IsMissing(batteries)) spreader.Spread(generators);
        PushChargeOn(deltaTime);

        foreach (PowerNode generator in generators) generator.Build.Stored = (float)generator.Supply;
        foreach (PowerNode battery in batteries)
        {
            float charged = (float)(battery.Taken - battery.Given);
            battery.Build.Stored = Math.Max(0f, battery.Build.Stored + charged);
            battery.Build.PowerFlow = charged / deltaTime;
        }
    }

    // Batteries in a circle don't give to each other. None of them is the last one, so it would go round forever.
    private void PushChargeOn(float deltaTime)
    {
        if (IsMissing(batteries)) SpreadCharge(lineBatteries, deltaTime);
        foreach (PowerNode battery in circleBatteries) battery.Need = 0.0;
        if (IsMissing(lineBatteries)) SpreadCharge(circleBatteries, deltaTime);
    }

    // What these batteries hold goes to everything that still needs something
    private void SpreadCharge(List<PowerNode> from, float deltaTime)
    {
        foreach (PowerNode battery in batteries) battery.Supply = 0.0;
        foreach (PowerNode battery in from)
        {
            double most = Math.Min(battery.Build.Stored, battery.Power.Kilowatts * deltaTime);
            battery.Supply = Math.Max(0.0, most - battery.Given);
            battery.Given += battery.Supply;
        }
        spreader.Spread(from);
        foreach (PowerNode battery in from) battery.Given -= battery.Supply;
    }

    private static bool IsMissing(List<PowerNode> nodes)
    {
        foreach (PowerNode node in nodes)
            if (node.Need > PowerNode.Tiny) return true;
        return false;
    }

    // Tells the buildings and wires what happened, for the signs and the x-ray view
    private void ReportResults(float deltaTime)
    {
        foreach (PowerNode node in all)
        {
            bool isFull = node.MostPass > 0.0 && node.PassLeft <= node.MostPass * (1f - Enough);
            node.FullTime = isFull ? GameRules.Power.FullTime : node.FullTime - deltaTime;
            node.Build.IsFull = node.FullTime > 0f;
            // What a battery gets while it gives as much also just goes through it
            double swapped = node.KeepsLeftovers ? Math.Min(node.Taken, node.Given) : 0.0;
            node.Build.PowerPassed = (float)(node.MostPass - node.PassLeft + swapped) / deltaTime;
        }
        foreach (PowerLink link in links) link.Wire.Flow = (float)link.Moved / deltaTime;
    }

    // ---- After a change ----

    // Nothing is lost here, because what a building holds is stored in the building itself
    private void Rebuild()
    {
        isOutdated = false;
        all.Clear();
        machines.Clear();
        generators.Clear();
        batteries.Clear();
        lineBatteries.Clear();
        circleBatteries.Clear();
        givers.Clear();
        links.Clear();

        Dictionary<Build, PowerNode> nodes = new();
        foreach (Build build in world.Builds.Values)
        {
            if (build.Wires.Count == 0) Disconnect(build);
            else nodes.Add(build, AddNode(build));
        }
        givers.AddRange(generators);
        givers.AddRange(batteries);

        foreach (Wire wire in world.Wires.Values)
        {
            PowerLink link = new(wire, nodes[wire.From], nodes[wire.To]);
            links.Add(link);
            link.From.AddOut(link);
            link.To.AddIn(link);
        }
        FindSources();
        FindCircles();
    }

    private PowerNode AddNode(Build build)
    {
        int incoming = 0;
        foreach (Wire wire in build.Wires)
            if (wire.To == build) incoming++;
        PowerNode node = new(build, incoming, build.Wires.Count - incoming);
        all.Add(node);
        switch (node.Power.Role)
        {
            case PowerRole.Consumer: machines.Add(node); break;
            case PowerRole.Generator: generators.Add(node); break;
            case PowerRole.Battery: batteries.Add(node); break;
        }
        return node;
    }

    // Forgets what the wires told a building that has none now
    private static void Disconnect(Build build)
    {
        build.LosePower();
        build.HasSource = false;
        build.IsFull = false;
        build.PowerFlow = 0f;
        build.PowerPassed = 0f;
        build.BlockedBy = null;
    }

    // Takes away everything where power can only start or end, until nothing changes anymore. What stays is in a circle,
    // or between two of them.
    private void FindCircles()
    {
        Dictionary<PowerNode, (int into, int away)> wires = new();
        Stack<PowerNode> open = new(all);
        foreach (PowerNode node in all)
        {
            node.IsInCircle = true;
            wires[node] = (node.In.Length, node.Out.Length);
        }
        while (open.Count > 0)
        {
            PowerNode node = open.Pop();
            (int into, int away) = wires[node];
            if (!node.IsInCircle || (into > 0 && away > 0)) continue;

            node.IsInCircle = false;
            foreach (PowerLink link in node.Out)
            {
                wires[link.To] = (wires[link.To].into - 1, wires[link.To].away);
                open.Push(link.To);
            }
            foreach (PowerLink link in node.In)
            {
                wires[link.From] = (wires[link.From].into, wires[link.From].away - 1);
                open.Push(link.From);
            }
        }
        foreach (PowerNode battery in batteries) (battery.IsInCircle ? circleBatteries : lineBatteries).Add(battery);
    }

    // Marks every building that a generator or battery can send power to
    private void FindSources()
    {
        foreach (PowerNode node in all) node.Build.HasSource = false;
        foreach (PowerNode giver in givers) giver.Build.HasSource = true;

        List<PowerNode> reached = new(givers);
        for (int i = 0; i < reached.Count; i++)   // the list grows while it goes through
            foreach (PowerLink link in reached[i].Out)
            {
                if (link.To.Build.HasSource) continue;
                link.To.Build.HasSource = true;
                reached.Add(link.To);
            }
    }
}
