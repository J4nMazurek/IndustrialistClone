using System.Collections.Generic;

// Which way power goes through a wire. From a generator and to a machine there is only one way. Between poles and
// batteries the player decides by the order of their clicks, and this helps where they can't have meant that.
public static class WireDirection
{
    // Whether power has to go from the last building to the first, when the player connects them in this order.
    // There can be poles in between.
    public static bool IsBackwards(Build first, Build last)
    {
        bool canGo = WireRules.CanSend(first, last), canReturn = WireRules.CanSend(last, first);
        if (canGo != canReturn) return canReturn;
        return LeavesMachinesDry(first, new()) && !LeavesMachinesDry(last, new());
    }

    // The same for a single wire that should go a certain way: it only does if it can
    public static bool IsBackwards(Build first, Build next, bool shouldBe) =>
        shouldBe ? WireRules.CanSend(next, first) : !WireRules.CanSend(first, next);

    public static bool CanTurn(Wire wire) => WireRules.CanSend(wire.To, wire.From);

    // A machine without a power source, or something that is wired to one, like the last pole of an unfinished line.
    // Doesn't look at or past the ones it has seen.
    private static bool LeavesMachinesDry(Build start, HashSet<Build> seen)
    {
        if (start.HasSource) return false;
        List<Build> joined = new() { start };
        seen.Add(start);
        for (int i = 0; i < joined.Count; i++)   // the list grows while it goes through
        {
            if (joined[i].NeedsPower) return true;
            foreach (Wire wire in joined[i].Wires)
            {
                Build other = wire.GetOther(joined[i]);
                if (!other.HasSource && seen.Add(other)) joined.Add(other);
            }
        }
        return false;
    }

    // The wires that have to turn around now that this new one is there. Only if it brings the first power to poles
    // that did nothing until now, and only the ones that keep it from getting to a machine.
    // Call it before the next step of the world, because HasSource has to be from before the wire.
    public static List<Wire> FindStuck(Wire added)
    {
        List<Wire> stuck = new();
        if (added.To.HasSource || !GetsPower(added.From)) return stuck;

        List<Build> reached = new() { added.To };
        HashSet<Build> seen = new() { added.From, added.To };
        int next = 0;
        while (true)
        {
            for (; next < reached.Count; next++)   // the list grows while it goes through
                foreach (Wire wire in reached[next].Wires)
                    if (wire.From == reached[next] && !wire.To.HasSource && seen.Add(wire.To)) reached.Add(wire.To);

            Wire wrong = FindWrongWay(reached, seen);
            if (wrong == null) return stuck;
            stuck.Add(wrong);
            seen.Add(wrong.From);
            reached.Add(wrong.From);
        }
    }

    // A wire to one of these buildings from one that has no power, while there is a machine behind it
    private static Wire FindWrongWay(List<Build> reached, HashSet<Build> seen)
    {
        foreach (Build build in reached)
            foreach (Wire wire in build.Wires)
            {
                bool isWrong = wire.To == build && !seen.Contains(wire.From) && CanTurn(wire);
                if (isWrong && LeavesMachinesDry(wire.From, new(seen))) return wire;
            }
        return null;
    }

    // HasSource doesn't know yet about other wires that were hung in this frame, like those of a row of poles
    private static bool GetsPower(Build build)
    {
        List<Build> before = new() { build };
        HashSet<Build> seen = new() { build };
        for (int i = 0; i < before.Count; i++)   // the list grows while it goes through
        {
            if (before[i].HasSource || before[i].Definition.Power.Role is PowerRole.Generator or PowerRole.Battery) return true;
            foreach (Wire wire in before[i].Wires)
                if (wire.To == before[i] && seen.Add(wire.From)) before.Add(wire.From);
        }
        return false;
    }

    // The wires that have to turn around, so the whole line goes the other way than this wire does now.
    // The ones that already do are left out, so it also repairs a line that points both ways.
    public static List<Wire> FindLine(Wire wire)
    {
        List<Wire> found = new();
        if (!CanTurn(wire)) return found;
        found.Add(wire);
        Follow(wire, wire.From, true, found);
        Follow(wire, wire.To, false, found);
        return found;
    }

    // Goes along a line without branches, where every pole or battery in between has exactly two wires, and adds the
    // wires that point the wrong way. leadsAway = they should point away from where it starts.
    private static void Follow(Wire start, Build end, bool leadsAway, List<Wire> wrong)
    {
        Wire wire = start;
        while (end.Definition.Power.CanPassOn && end.Wires.Count == 2)
        {
            wire = end.Wires[0] == wire ? end.Wires[1] : end.Wires[0];
            if (wire == start) return;   // all the way around a circle

            bool isRight = leadsAway ? wire.From == end : wire.To == end;
            if (!isRight && CanTurn(wire) && !wrong.Contains(wire)) wrong.Add(wire);
            end = wire.GetOther(end);
        }
    }
}
