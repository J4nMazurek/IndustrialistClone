using System.Collections.Generic;

// Turning wires around. Power goes the way the player clicked, and only the player changes that.
public static class WireDirection
{
    // Not from a generator or to a machine, because there power can only go one way
    public static bool CanTurn(Wire wire) => WireRules.CanSend(wire.To, wire.From);

    // The wires that have to turn around, so the whole line goes the other way than this wire does now.
    // The ones that already do are left out, so it also repairs a line that points both ways.
    public static List<Wire> FindLine(Wire wire)
    {
        List<Wire> found = new();
        if (!CanTurn(wire)) return found;
        found.Add(wire);
        Follow(wire, wire.FromNode, true, found);
        Follow(wire, wire.ToNode, false, found);
        return found;
    }

    // Goes along a line without branches, where every node in between has exactly two wires, and adds the wires that
    // point the wrong way. leadsAway = they should point away from where it starts.
    private static void Follow(Wire start, PowerNode end, bool leadsAway, List<Wire> wrong)
    {
        Wire wire = start;
        while (end.Build.Definition.Power.CanPassOn && end.Wires.Count == 2)
        {
            wire = end.Wires[0] == wire ? end.Wires[1] : end.Wires[0];
            if (wire == start) return;   // all the way around a circle

            bool isRight = leadsAway ? wire.FromNode == end : wire.ToNode == end;
            if (!isRight && CanTurn(wire) && !wrong.Contains(wire)) wrong.Add(wire);
            end = wire.GetOther(end);
        }
    }
}
