using System;
using System.Collections.Generic;

// One power node of a placed building: what it holds, and the wires on it. Most buildings have one. A pole can have
// several, and those never mix.
public class PowerNode
{
    private const float AlmostAll = 0.999f;   // of its kW, because sums never come out exactly

    public Build Build { get; }
    public int Index { get; }
    public NodeColor Color { get; }
    public List<Wire> Wires { get; } = new();   // both the ones that bring power and the ones that take it away

    public double Stored { get; set; }         // kJ. As a float, small amounts would get lost in a full battery.
    public float Arrives { get; private set; }   // kW, in the last hop
    public float Leaves { get; private set; }
    public bool IsFull => fullTime > 0f;       // it carries all it can, so what comes after it may get too little

    // Only for Electricity, for the hop that is going on. In kJ.
    public double Left;       // what it can still send
    public double Room;       // what it can still take
    public int WiresOut;      // that can still take something from it
    public int WiresIn;       // that can still bring something

    private readonly PowerDefinition power;
    private double sent, taken;
    private double usualFlow;   // kJ that a hop took away lately
    private float fullTime;   // seconds it still counts as full

    public PowerNode(Build build, int index)
    {
        Build = build;
        Index = index;
        power = build.Definition.Power;
        Color = power.GetColor(index);
    }

    public bool HasWireIn
    {
        get
        {
            foreach (Wire wire in Wires)
                if (wire.ToNode == this) return true;
            return false;
        }
    }

    public bool HasWireOut
    {
        get
        {
            foreach (Wire wire in Wires)
                if (wire.FromNode == this) return true;
            return false;
        }
    }

    // ---- For Electricity ----

    // seconds is how long a hop takes
    public void StartHop(float seconds)
    {
        sent = taken = 0.0;
        Left = power.CanGive ? Math.Min(Stored, power.Kilowatts * seconds) : 0.0;
        Room = Math.Max(0.0, GetRoom(seconds));
    }

    private double GetRoom(float seconds)
    {
        double most = power.Kilowatts * seconds;   // kJ in one hop
        switch (power.Role)
        {
            // Twice what goes through it, or a long line would only carry half, and a bit more so that can grow.
            // Not simply twice what it can carry, because then a big pole would quietly store as much as a battery.
            case PowerRole.Pole:
                return Math.Min(most * 2.0, usualFlow * 3.0 + most * 0.02) - Stored;
            case PowerRole.Consumer:
                return MachineTarget + Build.PowerDemand * seconds - Stored;
            // Less the fuller it is, so batteries that are wired in a loop even out
            case PowerRole.Battery:
                double empty = power.Stores - Stored;
                return Math.Min(empty, most * Math.Max(empty / power.Stores, GameRules.Power.SlowestCharge));
            default:
                return 0.0;
        }
    }

    public void Send(double amount)
    {
        Left -= amount;
        sent += amount;
    }

    public void Take(double amount)
    {
        Room -= amount;
        taken += amount;
    }

    public void EndHop(float seconds)
    {
        Stored += taken - sent;
        usualFlow = Math.Max(sent, usualFlow * 0.9);
        Arrives = (float)taken / seconds;
        Leaves = (float)sent / seconds;
        bool carriesAll = power.CanPassOn && Leaves >= power.Kilowatts * AlmostAll;
        fullTime = carriesAll ? Math.Max(GameRules.Power.FullTime, seconds) : fullTime - seconds;
    }

    // For a node without wires
    public void StandStill() => Arrives = Leaves = fullTime = 0f;

    // ---- For machines ----

    // kJ with which a machine runs at full speed. With less it runs slower, so it slows down gently.
    // At least enough for two hops, or its speed would go up and down with them.
    private double MachineTarget => Build.PowerDemand * Math.Max(GameRules.Power.MachineHolds,
        GameRules.Power.StepsPerHop * GameRules.Steps.Seconds * 2f);

    // What a machine can run at now, 0 to 1. Uses the power for it if the machine wants to run.
    public float RunMachine(bool wantsPower, float deltaTime)
    {
        const float Least = 0.01f;   // with less than this it stands still

        if (Build.PowerDemand <= 0f) return 1f;
        double share = Math.Min(1.0, Stored / MachineTarget);
        if (share < Least) return 0f;
        if (wantsPower) Stored = Math.Max(0.0, Stored - share * Build.PowerDemand * deltaTime);
        return share >= AlmostAll ? 1f : (float)share;
    }
}
