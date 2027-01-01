using System.Collections.Generic;
using static HUDTexts;

// The sentences about pipe fixtures: what the sign of one says, and the hint while placing it.
// What one does is the Description on its definition.
public static class FixtureTexts
{
    private const float LeastFlow = 0.01f;   // per second. Less counts as nothing.

    public static string GetHint(BuildDefinition fixture, bool isBlocked, bool slowsDown)
    {
        PipeDefinition pipe = fixture.Fixture.Pipe;
        string line = (pipe.Kind == ResourceKind.Item ? "item" : "fluid") + " pipe, tier " + pipe.Tier;
        if (isBlocked) return $"It doesn't fit here. It goes on free ground or on top of a pipe, for now {GetArticle(line)}";
        if (slowsDown) return "Click to place, but it slows down this line. Better use a higher tier";
        return HasDirection(fixture)
            ? $"For {GetArticle(line)}. Blue is the way in, orange the way out. R to turn it"
            : $"For {GetArticle(line)}. Click to place, also on top of a pipe. R to turn it";
    }

    private static string GetArticle(string line) => (line[0] == 'i' ? "an " : "a ") + line;

    private static bool HasDirection(BuildDefinition fixture)
    {
        foreach (NodeDefinition node in fixture.Nodes)
            if (node.Direction == NodeDirection.Through) return false;
        return true;
    }

    public static bool HasProblem(Build build) => build.Fixture.IsClosed || IsMissingChoice(build) || InspectTexts.IsDirty(build);

    private static bool IsMissingChoice(Build build) => build.Definition.HasChoice && build.Choice == null;

    public static string GetState(Build build, string interactKey)
    {
        string click = CameraController.IsTopDown ? "Click" : $"Press {interactKey}";
        string who = InspectTexts.GetWho(build, BuildSignals.Open);
        return build.Fixture switch
        {
            Valve valve => valve.IsClosed ? $"Closed{who}. {click} to open it" : $"Open{who}. {click} to close it",
            Drain { IsClosed: true } => $"Closed{who}. {click} to open it",
            Drain => $"{(InspectTexts.IsDirty(build) ? "This poisons the ground and the air" : "Empties the pipe")}. {click} to close it",
            Filter when IsMissingChoice(build) => "Lets nothing through until you choose something",
            Filter => $"Only lets {build.Choice.DisplayName} through",
            HeatGate gate => $"Straight on from {Degrees(gate.Limit)}. {click} to change that",
            _ => build.Fixture.Flow < LeastFlow ? "Nothing goes through" : "Working"
        };
    }

    // What the interact key does with it, null = nothing
    public static string GetInteractText(Fixture fixture)
    {
        if (!fixture.CanSwitch) return null;
        if (fixture is HeatGate) return "Change the temperature";
        return fixture.IsClosed ? "Open it" : "Close it";
    }

    // How much goes where. The middle of a valve is a normal pipe, so nobody counts there.
    public static IEnumerable<string> GetFlows(Build build)
    {
        Fixture fixture = build.Fixture;
        FixtureKind kind = build.Definition.Fixture.Kind;
        if (kind == FixtureKind.Valve) yield break;
        if (kind is not (FixtureKind.Overflow or FixtureKind.HeatGate))
        {
            yield return $"{Rate(fixture.Flow)} {(kind == FixtureKind.Drain ? "goes away" : "goes through")}";
            yield break;
        }
        yield return $"{Rate(fixture.StraightFlow)} straight on";
        yield return $"{Rate(fixture.SideFlow)} to the sides";
    }
}
