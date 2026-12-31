using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Finds what a wire would go to. On a node of a pole that is only that node, and next to it or on the pole itself it
// is all of them. You don't have to aim at the building, near its nodes is enough, because poles are thin.
// Once a wire is started, something that it can go to goes before something that it can't. Part of WireTool.
[Serializable]
public class WireTargetFinder
{
    [Tooltip("How close to a power node the cursor has to be to pick its building, in pixels on a 1080p screen.")]
    [SerializeField, Min(0f)] private float nodeDistance = 60f;
    [Tooltip("The same while the cursor is on a building that uses wires. Smaller, or its neighbours get picked instead.")]
    [SerializeField, Min(0f)] private float nodeDistanceOnBuilding = 18f;
    [Tooltip("How close to a node of a pole the cursor has to be to pick only that one, in metres. " +
        "Half of the Node Spacing in the game rules at most, or they overlap.")]
    [SerializeField, Min(0f)] private float nodeRadius = 0.5f;

    private const float ImpossiblePenalty = 10000f;   // pixels, more than any screen has
    private const float OnNodeBonus = 1000f;          // a node right under the cursor goes before everything near it

    private readonly List<WireEnd> ends = new();   // of every building
    private int endsRevision = -1;

    // unwired is a building under the cursor that doesn't use wires
    public WirePick Find(World world, ToolPointer pointer, WirePick start, out Build unwired)
    {
        unwired = null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null) return default;

        float reach = ToolPointer.ToPixels(nodeDistance);
        float bestScore = float.MaxValue;
        WirePick best = default;
        if (world.Builds.TryGetValue(pointer.GetPointedID(), out Build aimed))
        {
            if (aimed.Definition.Power.Points.Length == 0) unwired = aimed;
            else
            {
                reach = ToolPointer.ToPixels(nodeDistanceOnBuilding);
                Consider(WirePick.AllOf(aimed), reach);
            }
        }

        FindEnds(world);
        Vector2 cursor = Mouse.current.position.ReadValue();
        foreach (WireEnd end in ends)
        {
            Vector3 marker = end.Marker;
            Vector3 onScreen = view.WorldToScreenPoint(marker);
            if (onScreen.z <= 0f) continue;
            float distance = Vector2.Distance(onScreen, cursor);
            if (distance < reach) Consider(WirePick.AllOf(end.Build), distance);

            Vector3 edge = view.WorldToScreenPoint(marker + view.transform.right * nodeRadius);
            if (distance < Vector2.Distance(onScreen, edge)) Consider(WirePick.One(end), distance - OnNodeBonus);
        }
        return best;

        void Consider(WirePick pick, float score)
        {
            if (score >= bestScore) return;
            if (!IsPossible(start, pick)) score += ImpossiblePenalty;
            if (score >= bestScore) return;
            bestScore = score;
            best = pick;
        }
    }

    private static bool IsPossible(WirePick start, WirePick pick) => start.IsNone || start.Build == pick.Build ||
        WireRules.Check(start, pick) is WireProblem.None or WireProblem.AlreadyConnected;

    private void FindEnds(World world)
    {
        if (endsRevision == world.Revision) return;
        endsRevision = world.Revision;
        ends.Clear();
        foreach (Build build in world.Builds.Values)
            for (int point = 0; point < build.Definition.Power.Points.Length; point++)
                ends.Add(new WireEnd(build, point));
    }

    public void Forget()
    {
        ends.Clear();
        endsRevision = -1;
    }
}
