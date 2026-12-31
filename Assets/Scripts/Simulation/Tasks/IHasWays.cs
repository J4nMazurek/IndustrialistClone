using System.Collections.Generic;

// A task that sends things several ways, each with a clip of its own. The WaysAnimator shows the busiest one.
public interface IHasWays
{
    // How much ever went each way, in the order of BuildClips.Ways
    IReadOnlyList<long> Passed { get; }
}
