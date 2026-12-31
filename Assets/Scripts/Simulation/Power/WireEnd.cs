using System;
using UnityEngine;

// The end of a wire: one wire point of a building
public readonly struct WireEnd : IEquatable<WireEnd>
{
    public readonly Build Build;
    public readonly int Point;   // index in the Points of its PowerDefinition

    public WireEnd(Build build, int point)
    {
        Build = build;
        Point = point;
    }

    private WirePoint Definition => Build.Definition.Power.Points[Point];
    public PowerNode Node => Build.PowerNodes[Definition.Node];
    public Voltage Voltage => Definition.Voltage;
    public Vector3 Position => Build.GetWirePoint(Point);
    public Vector3 Marker => Build.GetWireMarker(Point);   // where the x-ray view draws it

    public bool Equals(WireEnd other) => Build == other.Build && Point == other.Point;
    public override bool Equals(object other) => other is WireEnd end && Equals(end);
    public override int GetHashCode() => HashCode.Combine(Build, Point);
}

// What a wire is drawn from or to: one node of a building, or all of them at once
public readonly struct WirePick : IEquatable<WirePick>
{
    private const int All = -1;

    public readonly Build Build;   // null = nothing
    private readonly int point;

    private WirePick(Build build, int point)
    {
        Build = build;
        this.point = point;
    }

    public static WirePick AllOf(Build build) => new(build, All);

    // With a single node there is nothing to choose
    public static WirePick One(WireEnd end) =>
        end.Build.PowerNodes.Length == 1 ? AllOf(end.Build) : new WirePick(end.Build, end.Point);

    public bool IsNone => Build == null;
    public bool IsAll => point == All;
    // A single node of a building with a way in and ways out also gets a wire to every color of a pole
    public bool IsWhole => IsAll || Build.Definition.Power.HasWays;
    public PowerNode Node => IsNone || IsAll ? null : new WireEnd(Build, point).Node;
    public NodeColor Color => Node?.Color ?? NodeColor.None;
    public bool Includes(WireEnd end) => Build == end.Build && (IsAll || point == end.Point);

    public bool Equals(WirePick other) => Build == other.Build && point == other.point;
    public override bool Equals(object other) => other is WirePick pick && Equals(pick);
    public override int GetHashCode() => HashCode.Combine(Build, point);
    public static bool operator ==(WirePick a, WirePick b) => a.Equals(b);
    public static bool operator !=(WirePick a, WirePick b) => !a.Equals(b);
}
