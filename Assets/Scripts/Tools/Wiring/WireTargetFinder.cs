using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Finds the building a wire would go to. You can aim at the building or just near its power node, because poles
// are thin. A node right under the cursor goes before the building behind it, and once a wire is started,
// one that it can go to goes before one that it can't. Part of WireTool.
[Serializable]
public class WireTargetFinder
{
    [Tooltip("How close to a power node the cursor has to be to pick it, in pixels on a 1080p screen.")]
    [SerializeField, Min(0f)] private float nodeDistance = 60f;
    [Tooltip("The same while the cursor is on a building that uses wires. Smaller, or its neighbours get picked instead.")]
    [SerializeField, Min(0f)] private float nodeDistanceOnBuilding = 18f;

    private const float ImpossiblePenalty = 10000f;   // pixels, more than any screen has

    private static readonly Voltage[] AllVoltages = { Voltage.Low, Voltage.Medium, Voltage.High };

    private readonly List<(Build build, Vector3 point)> nodes = new();   // of every building
    private int nodesRevision = -1;

    // unwired is a building under the cursor that doesn't use wires
    public Build Find(World world, ToolPointer pointer, Build start, out Build unwired)
    {
        unwired = null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null) return null;

        float reach = ToolPointer.ToPixels(nodeDistance);
        float bestScore = float.MaxValue;
        Build best = null;
        if (world.Builds.TryGetValue(pointer.GetPointedID(), out Build aimed))
        {
            if (aimed.Definition.Power.Points.Length == 0) unwired = aimed;
            else
            {
                reach = ToolPointer.ToPixels(nodeDistanceOnBuilding);
                best = aimed;
                bestScore = GetScore(start, aimed, reach);
            }
        }

        FindNodes(world);
        Vector2 cursor = Mouse.current.position.ReadValue();
        foreach ((Build build, Vector3 point) in nodes)
        {
            Vector3 onScreen = view.WorldToScreenPoint(point);
            float distance = Vector2.Distance(onScreen, cursor);
            if (onScreen.z <= 0f || distance >= reach) continue;
            float score = GetScore(start, build, distance);
            if (score >= bestScore) continue;
            bestScore = score;
            best = build;
        }
        return best;
    }

    private static float GetScore(Build start, Build build, float distance)
    {
        bool isPossible = start == null || build == start || WireRules.CanConnect(start, build);
        return isPossible ? distance : distance + ImpossiblePenalty;
    }

    private void FindNodes(World world)
    {
        if (nodesRevision == world.Revision) return;
        nodesRevision = world.Revision;
        nodes.Clear();
        foreach (Build build in world.Builds.Values)
            foreach (Voltage voltage in AllVoltages)
                if (build.Definition.Power.Has(voltage)) nodes.Add((build, build.GetWireCenter(voltage)));
    }

    public void Forget()
    {
        nodes.Clear();
        nodesRevision = -1;
    }
}
