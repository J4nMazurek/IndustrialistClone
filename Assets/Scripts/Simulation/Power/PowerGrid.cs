using System.Collections.Generic;
using UnityEngine;

// Everything that is joined by wires, and who gets how much power. Each step goes like this:
// 1. Machines are fed, starting with the ones closest to a generator or battery. They take from generators first
//    and then from batteries. A machine that gets less than it needs runs slower.
// 2. What the generators have left goes into the batteries. So a battery only fills up when there is more than
//    all machines use. Generators keep a little of what is left then, the rest is lost.
// Power passes through every building on the way, and each lets only so much through (PowerDefinition.PassesOn).
public class PowerGrid
{
    // Parts of what a machine needs
    private const float Enough = 0.999f;   // rounding errors shouldn't slow a machine down
    private const float Least = 0.01f;     // with less than this it stands still

    private readonly List<PowerGridNode> all = new();
    private readonly List<PowerGridNode> machines = new();     // in the order they are fed
    private readonly List<PowerGridNode> generators = new();
    private readonly List<PowerGridNode> batteries = new();
    private readonly List<PowerGridNode> givers = new();       // generators and batteries
    private readonly List<PowerLine> lines = new();

    private readonly PowerSearch fromGenerators;
    private readonly PowerSearch fromBatteries;
    private readonly PowerSearch intoBatteries;
    private readonly PowerBlockers blockers;

    // kJ all generators and batteries can still give in this step.
    // A double, because many small amounts are taken from it.
    private double supply;

    // builds is everything that is joined by wires
    public PowerGrid(IReadOnlyList<Build> builds)
    {
        AddNodes(builds);
        AddLines();
        SortMachines();

        fromGenerators = new PowerSearch(0, PowerRole.Generator, generators, false);
        fromBatteries = new PowerSearch(1, PowerRole.Battery, batteries, false);
        intoBatteries = new PowerSearch(2, PowerRole.Battery, batteries, true);
        blockers = new PowerBlockers(givers);
    }

    public void Tick(float deltaTime)
    {
        StartStep(deltaTime);
        foreach (PowerGridNode machine in machines) Feed(machine, deltaTime);
        ChargeBatteries();
        ReportResults(deltaTime);
    }

    // ---- A step ----

    private void StartStep(float deltaTime)
    {
        foreach (PowerGridNode node in all)
        {
            node.MostPass = node.Power.PassesOn * deltaTime;
            node.PassLeft = node.MostPass;
            node.IsCutOff = false;
            node.Charged = 0f;
        }
        foreach (PowerGridNode generator in generators) generator.ExchangeLeft = float.MaxValue;
        foreach (PowerGridNode battery in batteries) battery.ExchangeLeft = battery.Power.Kilowatts * deltaTime;

        supply = 0.0;
        foreach (PowerGridNode giver in givers) supply += giver.CanGive;

        fromGenerators.StartStep();
        fromBatteries.StartStep();
        intoBatteries.StartStep();
        blockers.StartStep();
    }

    private void Feed(PowerGridNode machine, float deltaTime)
    {
        Build build = machine.Build;
        if (!build.WantsPower)
        {
            build.BlockedBy = null;
            return;
        }

        float needed = machine.Power.Kilowatts * deltaTime;
        float taken = supply > PowerGridNode.Tiny && !machine.IsCutOff ? Take(machine, needed) : 0f;
        supply -= taken;

        bool hasEnough = taken >= needed * Enough;
        float share = taken < needed * Least ? 0f : taken / needed;
        build.SetPower(hasEnough ? 1f : share, deltaTime);

        if (hasEnough || supply <= PowerGridNode.Tiny)
        {
            build.BlockedBy = null;
            return;
        }

        // There is more, so something in between is full
        PowerGridNode blocker = blockers.Find(machine);
        if (blocker == null) return;   // it didn't look this time, so what the sign says stays
        build.BlockedBy = blocker.Build;
        blocker.FullTime = GameRules.Power.FullTime;
    }

    // Takes as much as the machine can get. Returns how many kJ that was.
    private float Take(PowerGridNode machine, float needed)
    {
        float negligible = needed * (1f - Enough);
        float missing = TakeFrom(fromGenerators, machine, needed, negligible);
        missing = TakeFrom(fromBatteries, machine, missing, negligible);

        // All it can still get to is behind the same full buildings and empty sources, so there is nothing left for
        // those machines either. Without this a lot of machines behind one weak pole would all search for nothing.
        // One that got nothing at all learned nothing new, so it doesn't have to pass that on.
        bool gotOnlyPart = missing > negligible && missing != needed;
        if (gotOnlyPart)
            foreach (PowerGridNode node in fromBatteries.GetReachable(machine)) node.IsCutOff = true;
        return needed - missing;
    }

    // Returns how much is still missing afterwards
    private static float TakeFrom(PowerSearch search, PowerGridNode machine, float missing, float negligible)
    {
        while (missing > negligible)
        {
            float moved = search.Move(machine, missing);
            if (moved <= 0f) break;
            missing -= moved;
        }
        return missing;
    }

    // Puts what the generators have left into batteries, starting with the closest
    private void ChargeBatteries()
    {
        if (batteries.Count == 0) return;

        foreach (PowerGridNode generator in generators)
            while (generator.Build.Stored > PowerGridNode.Tiny)
            {
                float moved = intoBatteries.Move(generator, generator.Build.Stored);
                if (moved <= 0f) break;
                generator.Build.Stored -= moved;
            }
    }

    // Tells the buildings and wires what happened, for the signs and the x-ray view
    private void ReportResults(float deltaTime)
    {
        foreach (PowerGridNode battery in batteries) battery.Build.PowerFlow = battery.Charged / deltaTime;

        foreach (PowerGridNode node in all)
        {
            bool isFull = node.PassLeft <= node.MostPass * (1f - Enough);
            node.FullTime = isFull ? Mathf.Max(node.FullTime, GameRules.Power.FullTime) : node.FullTime - deltaTime;
            node.Build.IsFull = node.FullTime > 0f;
            node.Build.PowerPassed = Mathf.Max(0f, node.MostPass - node.PassLeft) / deltaTime;
        }

        foreach (PowerLine line in lines)
        {
            line.Wire.Flow = line.Moved / deltaTime;
            line.Moved = 0f;
        }
    }

    // ---- Making the grid ----

    private void AddNodes(IReadOnlyList<Build> builds)
    {
        foreach (Build build in builds)
        {
            PowerGridNode node = new(build);
            all.Add(node);
            switch (node.Power.Role)
            {
                case PowerRole.Consumer: machines.Add(node); break;
                case PowerRole.Generator: generators.Add(node); break;
                case PowerRole.Battery: batteries.Add(node); break;
            }
        }
        givers.AddRange(generators);
        givers.AddRange(batteries);

        foreach (Build build in builds)
        {
            build.HasSource = givers.Count > 0;
            build.BlockedBy = null;
            build.IsFull = false;
        }
    }

    private void AddLines()
    {
        Dictionary<Build, PowerGridNode> nodes = new(all.Count);
        foreach (PowerGridNode node in all) nodes.Add(node.Build, node);

        foreach (PowerGridNode node in all)
            for (int i = 0; i < node.Links.Length; i++)
            {
                Wire wire = node.Build.Wires[i];
                if (wire.A != node.Build) continue;   // both ends are made from A

                PowerGridNode other = nodes[wire.B];
                PowerLine line = new() { Wire = wire };
                PowerLink there = new() { To = other, Line = line, Sign = 1f };
                PowerLink back = new() { To = node, Line = line, Sign = -1f, Back = there };
                there.Back = back;
                lines.Add(line);
                node.Links[i] = there;
                other.Links[wire.B.Wires.IndexOf(wire)] = back;
            }
    }

    // Closest to a generator or battery first, and the oldest first if that's the same
    private void SortMachines()
    {
        MeasureDistances();
        machines.Sort((a, b) =>
        {
            int order = ToCentimetres(a.SourceDistance).CompareTo(ToCentimetres(b.SourceDistance));
            return order != 0 ? order : a.Build.InstanceID.CompareTo(b.Build.InstanceID);
        });
    }

    // Rounded, because the same distance can add up a little differently on another way
    private static float ToCentimetres(float metres) => Mathf.Round(metres * 100f);

    // Goes out from all generators and batteries, and again from every building it finds a shorter way to
    private void MeasureDistances()
    {
        Queue<PowerGridNode> waiting = new();
        foreach (PowerGridNode giver in givers)
        {
            giver.SourceDistance = 0f;
            waiting.Enqueue(giver);
        }

        while (waiting.Count > 0)
        {
            PowerGridNode node = waiting.Dequeue();
            foreach (PowerLink link in node.Links)
            {
                float distance = node.SourceDistance + link.Line.Wire.Length;
                if (distance >= link.To.SourceDistance) continue;
                link.To.SourceDistance = distance;
                waiting.Enqueue(link.To);
            }
        }
    }
}
