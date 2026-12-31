using System;
using UnityEngine;

// Moves the parts of a pipe fixture, without clips. It finds them by name, and a model only needs the ones that fit it:
// Handle (open and closed), Needle (how much goes through), Flap (opens while something goes through, or to the
// side), and Spinner (turns along with the flow). Every part turns around its own Y axis from where it stands.
public class FixtureAnimator : BuildAnimator
{
    private class Part
    {
        public Transform Transform;
        public Quaternion Start;
        public float Angle;
    }

    private readonly Part handle, needle, flap, spinner;

    public FixtureAnimator(Build build, GameObject model, AnimationSettings settings) : base(build, null, settings)
    {
        Transform[] parts = model.GetComponentsInChildren<Transform>();
        handle = Find(parts, "Handle");
        needle = Find(parts, "Needle");
        flap = Find(parts, "Flap");
        spinner = Find(parts, "Spinner");
        if (handle != null) Turn(handle, GetHandleTurn(build.Fixture));   // it may be placed shut
    }

    private static Part Find(Transform[] parts, string name)
    {
        Transform found = Array.Find(parts, part => part.name == name);
        return found == null ? null : new Part { Transform = found, Start = found.localRotation };
    }

    protected override void Move(float deltaTime, Weather weather)
    {
        Fixture fixture = build.Fixture;
        float reading = GetReading(fixture.Flow);
        bool isFlapOpen = build.Definition.Fixture.Kind is FixtureKind.Overflow or FixtureKind.HeatGate
            ? fixture.SideFlow > 0.01f
            : fixture.Flow > 0.01f;

        Follow(handle, GetHandleTurn(fixture), deltaTime);
        Follow(needle, reading * settings.NeedleTurn, deltaTime);
        Follow(flap, isFlapOpen ? settings.FlapTurn : 0f, deltaTime);
        if (spinner != null && reading > 0f)
            Turn(spinner, Mathf.Repeat(spinner.Angle + reading * settings.SpinnerSpeed * deltaTime, 360f));
    }

    // A handle with more than two positions turns the same bit further with every click
    private float GetHandleTurn(Fixture fixture) =>
        fixture.SettingCount > 1 ? settings.HandleTurn * fixture.Setting / (fixture.SettingCount - 1) : 0f;

    // 0 to 1. A tier 2 pipe can move thousands of times more than a hand pump, so small amounts count more.
    private float GetReading(float flow) =>
        Mathf.Clamp01(Mathf.Log(1f + flow) / Mathf.Log(1f + build.Definition.Fixture.Pipe.Speed));

    private void Follow(Part part, float angle, float deltaTime)
    {
        if (part == null || Mathf.Abs(part.Angle - angle) < 0.05f) return;
        Turn(part, Mathf.Lerp(part.Angle, angle, 1f - Mathf.Exp(-settings.FixtureSpeed * deltaTime)));
    }

    private static void Turn(Part part, float angle)
    {
        part.Angle = angle;
        part.Transform.localRotation = part.Start * Quaternion.Euler(0f, angle, 0f);
    }
}
