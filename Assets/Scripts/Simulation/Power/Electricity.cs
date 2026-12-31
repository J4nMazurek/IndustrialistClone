using System;
using System.Collections.Generic;

// Moves power through the wires. Belongs to a World.
// There is one rule: every node sends what it holds down its outgoing wires, split evenly, as far as there is room at the
// other end. That room is split evenly over the wires that come in. What one can't take goes to the others. All of them
// send at once, from what they had before, so power moves one building per hop and the order of the lists doesn't matter.
// PowerNode knows how much a node sends and takes.
public class Electricity
{
    // Every round gives what didn't fit to the wires that still have room. What is left after the last one goes in the next hop.
    private const int MostRounds = 12;
    private const double Tiny = 0.000001;   // kJ, less counts as nothing

    private readonly World world;
    private readonly List<PowerNode> nodes = new();      // the ones with wires
    private readonly List<PowerNode> machines = new();   // the ones of those that use power
    private readonly List<Wire> wires = new();
    private bool isOutdated;
    private int stepsWaited;    // since the last hop

    public Electricity(World world) => this.world = world;

    // Call it after a change to buildings or wires. The next step looks at all of them again.
    public void MarkOutdated() => isOutdated = true;

    public void Tick(float deltaTime)
    {
        if (isOutdated) Rebuild();
        stepsWaited++;
        if (stepsWaited >= GameRules.Power.StepsPerHop)
        {
            Hop(stepsWaited * deltaTime);
            stepsWaited = 0;
        }
        foreach (PowerNode machine in machines)
            machine.Build.SetPower(machine.RunMachine(machine.Build.WantsPower, deltaTime), deltaTime);
    }

    // seconds is the time since the last one
    private void Hop(float seconds)
    {
        foreach (PowerNode node in nodes) node.StartHop(seconds);
        foreach (Wire wire in wires) wire.Moved = 0.0;
        for (int round = 0; round < MostRounds; round++)
            if (!Spread()) break;
        foreach (PowerNode node in nodes) node.EndHop(seconds);
        foreach (Wire wire in wires) wire.Flow = (float)wire.Moved / seconds;
    }

    // False if there was nothing to move
    private bool Spread()
    {
        foreach (PowerNode node in nodes)
        {
            node.WiresOut = 0;
            node.WiresIn = 0;
        }
        bool isDone = true;
        foreach (Wire wire in wires)
        {
            wire.IsOpen = wire.FromNode.Left > Tiny && wire.ToNode.Room > Tiny;
            if (!wire.IsOpen) continue;
            wire.FromNode.WiresOut++;
            wire.ToNode.WiresIn++;
            isDone = false;
        }
        if (isDone) return false;

        // Worked out for all of them before anything moves, or the first wire would get more
        foreach (Wire wire in wires)
            if (wire.IsOpen)
                wire.Share = Math.Min(wire.FromNode.Left / wire.FromNode.WiresOut, wire.ToNode.Room / wire.ToNode.WiresIn);
        foreach (Wire wire in wires)
        {
            if (!wire.IsOpen) continue;
            wire.Moved += wire.Share;
            wire.FromNode.Send(wire.Share);
            wire.ToNode.Take(wire.Share);
        }
        return true;
    }

    // What everything holds is in the nodes, so nothing gets lost here
    private void Rebuild()
    {
        isOutdated = false;
        nodes.Clear();
        machines.Clear();
        wires.Clear();
        wires.AddRange(world.Wires.Values);
        foreach (Build build in world.Builds.Values)
            foreach (PowerNode node in build.PowerNodes)
            {
                if (node.Wires.Count > 0)
                {
                    nodes.Add(node);
                    if (build.NeedsPower) machines.Add(node);
                    continue;
                }
                node.StandStill();
                if (build.NeedsPower) build.LosePower();
            }
    }
}
