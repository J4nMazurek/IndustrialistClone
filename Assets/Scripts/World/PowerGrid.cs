using System.Collections.Generic;
using UnityEngine;

// Everything that is joined by wires. Each step it hands out power: first to the machines, starting with the ones
// closest to a generator or battery, and then into the batteries. Generators keep a little of what is left, the rest
// is lost. Power passes through every building on the way, and each lets only so much through (PowerDefinition.PassesOn).
public class PowerGrid
{
    // A machine that lost its power only starts again if it could keep going this long, so it doesn't flicker
    private const float RunTime = 5f;      // seconds
    private const float Surplus = 0.99f;   // part of what it needs that has to be there for that
    private const float RetryTime = 1f;    // seconds until it tries again if a full building is in the way

    private const float FullTime = 1f;     // seconds a building still counts as full, so the sign doesn't flicker
    private const int MaxBlockSearches = 5;   // per step
    private const float Tiny = 0.0001f;    // kJ
    private const float Enough = 0.999f;   // rounding errors shouldn't stop a machine

    // Where a search leads to. The last two don't lead anywhere, they only need a place in Node.Way and Node.Seen.
    private enum Goal { Generators, Batteries, Lasting, Charging, Blockers, Mending }
    private const int GoalCount = 6;

    private class Node
    {
        public Build Build;
        public PowerDefinition Power;
        public Link[] Links;
        public float Pass;       // kJ that may still pass through in this step
        public float Own;        // kJ that may still go in or out of a battery in this step. No limit for a generator.
        public float Lasting;    // kJ a generator or battery can give in every step for the next RunTime
        public float Uses;       // kJ a machine needs in this step to keep running, 0 if it isn't running
        public float Into;       // kJ that went into a battery in this step, negative = out of it
        public float Distance = float.MaxValue;   // of wire to the closest generator or battery
        public float Wait;       // see RetryTime
        public float Full;       // seconds it still counts as full
        public Node Blocker;     // see FindBlocker

        // For every Goal: the way to the closest end, and which round of the search found it
        public readonly Link[] Way = new Link[GoalCount];
        public readonly int[] Seen = new int[GoalCount];
        public readonly float[] Reach = new float[GoalCount];   // kJ it gets at most in this step, see TryTake

        public float Supply => Mathf.Min(Build.Stored, Own);                 // kJ it can give right now
        public float Room => Mathf.Min(Power.Capacity - Build.Stored, Own);  // kJ a battery can take right now
    }

    // One end of a wire
    private class Link
    {
        public Node To;
        public Link Back;    // the same wire from the other end
        public Line Line;
        public float Sign;   // 1 if To is the wire's B
    }

    private class Line
    {
        public Wire Wire;
        public float Moved;   // kJ from A to B in this step
    }

    // The ways from every building to the closest one that can give or take power. Everybody shares them, which
    // is a lot faster than each machine looking for itself. During a step buildings only get fuller and sources
    // emptier, so a way stays right until something on it is used up. Only then it needs a new one (Mend, Look).
    private class Search
    {
        public Goal Goal;
        public List<Node> Ends;   // everybody that can be one
        public bool IsValid;
        public bool IsPartial;    // looked while a machine had taken a part already, so not right after Undo
        public int Round;

        // kJ, 0 for everybody that isn't an end
        public float GetAmount(Node node) => Goal switch
        {
            Goal.Generators => node.Power.Role == PowerRole.Generator ? node.Supply : 0f,
            Goal.Batteries => node.Power.Role == PowerRole.Battery ? node.Supply : 0f,
            Goal.Lasting => node.Lasting,
            _ => node.Power.Role == PowerRole.Battery ? node.Room : 0f
        };
    }

    private const int MendSize = 200;   // buildings to look at before it's better to look for everybody again

    private readonly List<Node> all = new(), users = new(), generators = new(), batteries = new();
    private readonly List<Node> givers = new();   // generators and batteries
    private readonly List<Line> lines = new();
    private readonly Search[] sources;   // where a machine gets its power, in this order
    private readonly Search[] test;      // only to find out if it could keep going
    private readonly Search charging;
    private int blockRound, blockSearches, mendRound;

    // All in kJ for one step. Doubles, because many small amounts are taken from big sums.
    private double supply;    // what all generators and batteries can still give right now
    private double made;      // what the generators make, without what closer machines use. Below 0 if they use more.
    private double lasting;   // what the batteries can give in every step for the next RunTime
    private double charge, output;   // the same, but only limited by what they hold, and by what they can give
    private double running;   // what the machines further away use that are running

    private readonly List<Node> open = new();
    private readonly List<(Node node, float passed, float given, Line line, float moved)> undo = new();

    // builds is everything that is joined by wires
    public PowerGrid(IReadOnlyList<Build> builds)
    {
        Dictionary<Build, Node> nodes = new(builds.Count);
        foreach (Build build in builds)
        {
            Node node = new() { Build = build, Power = build.Definition.Power, Links = new Link[build.Wires.Count] };
            nodes.Add(build, node);
            all.Add(node);
            switch (node.Power.Role)
            {
                case PowerRole.User: users.Add(node); break;
                case PowerRole.Generator: generators.Add(node); break;
                case PowerRole.Battery: batteries.Add(node); break;
            }
        }
        givers.AddRange(generators);
        givers.AddRange(batteries);

        foreach (Node node in all)
        {
            node.Build.HasSource = givers.Count > 0;
            node.Build.BlockedBy = null;
            node.Build.IsFull = false;

            for (int i = 0; i < node.Links.Length; i++)
            {
                Wire wire = node.Build.Wires[i];
                if (wire.A != node.Build) continue;   // both ends are made from A
                Node other = nodes[wire.B];
                Line line = new() { Wire = wire };
                Link there = new() { To = other, Line = line, Sign = 1f }, back = new() { To = node, Line = line, Sign = -1f };
                there.Back = back;
                back.Back = there;
                lines.Add(line);
                node.Links[i] = there;
                other.Links[wire.B.Wires.IndexOf(wire)] = back;
            }
        }

        sources = new[]
        {
            new Search { Goal = Goal.Generators, Ends = generators },
            new Search { Goal = Goal.Batteries, Ends = batteries }
        };
        test = new[] { new Search { Goal = Goal.Lasting, Ends = givers } };
        charging = new Search { Goal = Goal.Charging, Ends = batteries };
        SortUsers();
    }

    public void Tick(float deltaTime)
    {
        foreach (Node node in all)
        {
            node.Pass = node.Power.PassesOn * deltaTime;
            System.Array.Fill(node.Reach, float.MaxValue);
        }
        foreach (Node generator in generators)
        {
            generator.Own = float.MaxValue;
            generator.Lasting = generator.Build.PowerSteady * deltaTime;
        }
        foreach (Node battery in batteries)
        {
            battery.Own = battery.Power.Power * deltaTime;
            battery.Lasting = Mathf.Min(battery.Power.Power, battery.Build.Stored / RunTime) * deltaTime;
        }

        supply = made = lasting = charge = output = running = 0.0;
        foreach (Node giver in givers) supply += giver.Supply;
        foreach (Node generator in generators) made += generator.Lasting;
        foreach (Node battery in batteries)
        {
            lasting += battery.Lasting;
            charge += battery.Build.Stored / RunTime * deltaTime;
            output += battery.Own;
        }
        foreach (Node user in users)
        {
            user.Uses = user.Build.PowerState == PowerState.On && user.Build.WantsPower ? user.Power.Power * deltaTime : 0f;
            running += user.Uses;
        }

        foreach (Search search in sources) search.IsValid = false;
        test[0].IsValid = charging.IsValid = false;
        blockSearches = 0;

        foreach (Node user in users) Feed(user, deltaTime);

        Charge();
        foreach (Node battery in batteries)
        {
            battery.Build.PowerFlow = battery.Into / deltaTime;
            battery.Into = 0f;
        }

        foreach (Node node in all)
        {
            float passes = node.Power.PassesOn * deltaTime;
            node.Full = node.Pass <= passes * (1f - Enough) ? Mathf.Max(node.Full, FullTime) : node.Full - deltaTime;
            node.Build.IsFull = node.Full > 0f;
            node.Build.PowerPassed = Mathf.Max(0f, passes - node.Pass) / deltaTime;
        }
        foreach (Line line in lines)
        {
            line.Wire.Flow = line.Moved / deltaTime;
            line.Moved = 0f;
        }
    }

    private void Feed(Node user, float deltaTime)
    {
        Build build = user.Build;
        user.Wait -= deltaTime;
        running -= user.Uses;
        if (!build.WantsPower)
        {
            build.HasPower = build.PowerState != PowerState.Lost;
            build.BlockedBy = null;
            return;
        }

        float amount = user.Power.Power * deltaTime;
        build.HasPower = TryFeed(user, amount);
        if (build.HasPower)
        {
            build.PowerState = PowerState.On;
            supply -= amount;
            made -= amount;
            return;
        }
        if (build.PowerState == PowerState.On) build.PowerState = PowerState.Lost;
        build.PowerLeft = Mathf.Max(0f, (float)System.Math.Min(supply, made + lasting) / deltaTime);
    }

    private bool TryFeed(Node user, float amount)
    {
        Build build = user.Build;
        bool isLost = build.PowerState == PowerState.Lost;
        if (supply < amount * Enough || (isLost && !CanLast(amount * Surplus)))
        {
            build.BlockedBy = null;
            return false;
        }
        if (isLost && user.Wait > 0f) return false;

        if ((!isLost || CanReach(user, amount * Surplus)) && TryTake(user, sources, amount))
        {
            build.BlockedBy = null;
            user.Wait = 0f;
            return true;
        }

        // There is enough, so something in between is full
        user.Wait = RetryTime;
        return false;
    }

    // Is there enough to run for RunTime? If that takes a battery, the machines further away empty it as well.
    // Without that last part the closest machine would start, stop and start again every few steps.
    private bool CanLast(float amount) => made >= amount || (made + lasting >= amount &&
        charge >= System.Math.Min(output, amount + running - made));

    // Tries it with only what the sources can keep giving, and puts it all back
    private bool CanReach(Node user, float amount)
    {
        if (!TryTake(user, test, amount)) return false;
        Undo(test);
        return true;
    }

    // All or nothing: a machine that can't get everything it needs leaves it for the others
    private bool TryTake(Node user, Search[] from, float amount)
    {
        undo.Clear();
        foreach (Search search in from) search.IsPartial = false;

        Search last = from[from.Length - 1];
        int index = (int)last.Goal;
        float missing = amount;
        foreach (Search search in from)
            while (missing > amount * (1f - Enough) && user.Reach[index] >= amount * Enough)
            {
                float moved = Move(user, search, missing);
                if (moved <= 0f) break;
                missing -= moved;
            }
        if (missing <= amount * (1f - Enough)) return true;

        // Everybody it can still get to is behind the same full buildings and empty sources, so they can't get
        // more than this either. Without it a lot of machines behind one weak pole would all search for nothing.
        if (undo.Count > 0)
        {
            Mend(user, last, int.MaxValue);
            foreach (Node node in open) node.Reach[index] = Mathf.Min(node.Reach[index], amount - missing);
        }

        Node blocker = FindBlocker(user, last);
        user.Build.BlockedBy = blocker?.Build;
        if (blocker != null) blocker.Full = RetryTime + FullTime;   // until the machine tries again
        Undo(from);
        return false;
    }

    private void Undo(Search[] from)
    {
        foreach ((Node node, float passed, float given, Line line, float moved) in undo)
        {
            node.Pass += passed;
            Give(node, -given, from[0].Goal);
            line.Moved -= moved;
        }
        undo.Clear();
        foreach (Search search in from)
            if (search.IsPartial) search.IsValid = false;   // there is more again than what it saw
    }

    // Puts what the generators have left into batteries, starting with the closest
    private void Charge()
    {
        if (batteries.Count == 0) return;
        foreach (Node generator in generators)
            while (generator.Build.Stored > Tiny)
            {
                undo.Clear();
                float moved = Move(generator, charging, generator.Build.Stored);
                if (moved <= 0f) break;
                generator.Build.Stored -= moved;
            }
    }

    // Moves power between a building and the closest end it can reach. Returns how much, 0 if there is none.
    private float Move(Node start, Search search, float amount)
    {
        int index = (int)search.Goal;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!search.IsValid) Look(search);
            if (start.Seen[index] != search.Round) return 0f;

            float possible = amount;
            Node node = start;
            while (node.Way[index] != null)
            {
                node = node.Way[index].To;
                possible = Mathf.Min(possible, node.Way[index] == null ? search.GetAmount(node) : node.Pass);
            }
            if (possible > Tiny)
            {
                Apply(start, search, possible);
                return possible;
            }

            // With a part taken already, looking for everybody would be for nothing if that is undone
            int limit = undo.Count > 0 ? int.MaxValue : MendSize;
            if (Mend(start, search, limit)) continue;
            if (open.Count < limit) return 0f;   // it has seen everything there is
            search.IsValid = false;
        }
        return 0f;
    }

    // Something on the way was used up. There is often another end close by, and finding that is a lot less
    // work than finding the ways of everybody again. False if there isn't one near.
    private bool Mend(Node start, Search search, int limit)
    {
        const int Mending = (int)Goal.Mending;
        int index = (int)search.Goal, round = ++mendRound;
        open.Clear();
        open.Add(start);
        start.Seen[Mending] = round;
        start.Way[Mending] = null;

        for (int i = 0; i < open.Count && open.Count < limit; i++)
            foreach (Link link in open[i].Links)
            {
                Node next = link.To;
                if (next.Seen[Mending] == round) continue;
                next.Seen[Mending] = round;
                next.Way[Mending] = link.Back;
                if (search.GetAmount(next) > Tiny)
                {
                    next.Way[index] = null;
                    for (Node node = next; node != start;)
                    {
                        Link back = node.Way[Mending];
                        node = back.To;
                        node.Way[index] = back.Back;
                    }
                    return true;
                }
                if (next.Pass > Tiny) open.Add(next);
            }
        return false;
    }

    private void Apply(Node start, Search search, float amount)
    {
        int index = (int)search.Goal;
        bool isCharging = search.Goal == Goal.Charging;
        for (Node node = start; node.Way[index] != null;)
        {
            Link link = node.Way[index];
            node = link.To;

            // What a battery or generator gives or takes itself doesn't count as passing through
            bool isEnd = node.Way[index] == null;
            float passed = isEnd ? 0f : amount, given = isEnd ? amount : 0f;
            float moved = amount * (isCharging ? link.Sign : -link.Sign);
            node.Pass -= passed;
            Give(node, given, search.Goal);
            link.Line.Moved += moved;
            undo.Add((node, passed, given, link.Line, moved));
        }
    }

    // Out of a generator or battery, or into a battery when charging. A negative amount undoes it.
    private static void Give(Node node, float amount, Goal goal)
    {
        node.Lasting -= amount;
        if (goal == Goal.Lasting) return;   // only a test, see CanReach
        node.Own -= amount;
        float into = goal == Goal.Charging ? amount : -amount;
        node.Into += into;
        node.Build.Stored += into;
    }

    private void Look(Search search)
    {
        int index = (int)search.Goal, round = ++search.Round;
        search.IsValid = true;
        search.IsPartial = undo.Count > 0;
        open.Clear();
        foreach (Node end in search.Ends)
        {
            if (search.GetAmount(end) <= Tiny) continue;
            end.Seen[index] = round;
            end.Way[index] = null;
            open.Add(end);
        }

        for (int i = 0; i < open.Count; i++)
            foreach (Link link in open[i].Links)
            {
                Node next = link.To;
                if (next.Seen[index] == round) continue;
                next.Seen[index] = round;
                next.Way[index] = link.Back;
                if (next.Pass > Tiny) open.Add(next);
            }
    }

    // The full building that keeps power from getting to a machine, or null if it can't be told
    private Node FindBlocker(Node user, Search search)
    {
        if (blockSearches == 0) LookForBlockers(search);
        Node found = GetBlocker(user);
        if (found != null || blockSearches >= MaxBlockSearches) return found;
        LookForBlockers(search);   // the last bit of room may just have been used
        return GetBlocker(user);
    }

    private Node GetBlocker(Node user) => user.Seen[(int)Goal.Blockers] == blockRound ? user.Blocker : null;

    // Like Look, but it goes on through the full ones and remembers the last of them
    private void LookForBlockers(Search search)
    {
        const int Blockers = (int)Goal.Blockers;
        blockSearches++;
        int round = ++blockRound;
        open.Clear();
        foreach (Node giver in givers)
        {
            if ((search.Goal == Goal.Lasting ? giver.Lasting : giver.Supply) <= Tiny) continue;
            giver.Seen[Blockers] = round;
            giver.Blocker = null;
            open.Add(giver);
        }

        for (int i = 0; i < open.Count; i++)
        {
            Node node = open[i];
            Node blocker = node.Pass <= Tiny ? node : node.Blocker;
            foreach (Link link in node.Links)
            {
                if (link.To.Seen[Blockers] == round) continue;
                link.To.Seen[Blockers] = round;
                link.To.Blocker = blocker;
                open.Add(link.To);
            }
        }
    }

    // Closest to a generator or battery first, and the oldest first if that's the same
    private void SortUsers()
    {
        Queue<Node> waiting = new();
        foreach (Node giver in givers)
        {
            giver.Distance = 0f;
            waiting.Enqueue(giver);
        }

        while (waiting.Count > 0)
        {
            Node node = waiting.Dequeue();
            foreach (Link link in node.Links)
            {
                float distance = node.Distance + link.Line.Wire.Length;
                if (distance >= link.To.Distance) continue;
                link.To.Distance = distance;
                waiting.Enqueue(link.To);
            }
        }

        // To the centimetre, because the same distance can add up a little differently on another way
        users.Sort((a, b) =>
        {
            int order = Mathf.Round(a.Distance * 100f).CompareTo(Mathf.Round(b.Distance * 100f));
            return order != 0 ? order : a.Build.InstanceID.CompareTo(b.Build.InstanceID);
        });
    }
}
