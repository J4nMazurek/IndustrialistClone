using System;
using System.Collections.Generic;
using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end
public enum Voltage { Normal = 0, High = 2 }   // 1 used to be medium voltage
public enum PowerRole { None, Consumer, Generator, Battery, Pole }
public enum PowerSource { Recipe, Sun, Wind, Hand, Nothing }   // what a generator needs to run

// A color only fits the same color. None fits all of them: that is what buildings with a single node have.
public enum NodeColor { None, Red, Blue, White }

// Which way power goes through a wire point. In and Out are for a building that shares power out inside, like the
// Power Control. The numbers are saved in the definitions.
public enum WireWay { Both, In, Out }

// Where a wire can be attached
[Serializable]
public struct WirePoint
{
    [Tooltip("Metres from the middle of the unturned building. Tools > Fill Build Menu sets it.")]
    public Vector3 Position;
    public Voltage Voltage;
    [Tooltip("The power node it belongs to, from 0. Node 0 is red and node 1 is blue. " +
        "Points with the same number are joined inside the building, like in the Substation. The old Triple Pole also has a white one.")]
    [Min(0)] public int Node;
    [Tooltip("Both for almost everything. A building with a way in and ways out has no colors, and its task brings power from " +
        "one node to the others.")]
    public WireWay Way;
}

// What a building does with power
[Serializable]
public class PowerDefinition
{
    private const int ColorCount = 3;

    [Tooltip("A pole only passes power on, and so does the Substation.")]
    public PowerRole Role;
    [Tooltip("kW. What it uses or makes. For a battery the most it takes or gives, for a pole the most that every node carries.")]
    public float Kilowatts;
    public PowerSource Source;
    [Tooltip("kJ, only for batteries. 1000 kJ runs a 100 kW machine for 10 seconds.")]
    public float Stores;
    [Tooltip("How far a wire can go in metres. 0 = the Default Reach in the game rules.")]
    public float OwnReach;
    [Tooltip("Tools > Fill Build Menu finds them in the prefab. Their voltage and node are set by hand.")]
    public WirePoint[] Points = Array.Empty<WirePoint>();

    // Metres a wire from here can go
    public float Reach => OwnReach > 0f ? OwnReach : GameRules.Power.DefaultReach;

    // Generators only give power and machines only take it. Poles and batteries do both.
    public bool CanGive => Role is PowerRole.Generator or PowerRole.Battery or PowerRole.Pole;
    public bool CanTake => Role is PowerRole.Consumer or PowerRole.Battery or PowerRole.Pole;
    public bool CanPassOn => CanGive && CanTake;

    // Everything that does something with power has at least one
    public int NodeCount
    {
        get
        {
            int count = Role == PowerRole.None ? 0 : 1;
            foreach (WirePoint point in Points) count = Mathf.Max(count, point.Node + 1);
            return count;
        }
    }

    public NodeColor GetColor(int node) =>
        NodeCount == 1 || HasWays ? NodeColor.None : (NodeColor)(1 + node % ColorCount);

    public bool HasWays => Array.Exists(Points, point => point.Way != WireWay.Both);

    public WireWay GetWay(int node)
    {
        foreach (WirePoint point in Points)
            if (point.Node == node) return point.Way;
        return WireWay.Both;
    }

    public bool HasHigh => Has(Voltage.High);
    public bool HasNormal => Has(Voltage.Normal);

    public bool Has(Voltage voltage)
    {
        foreach (WirePoint point in Points)
            if (point.Voltage == voltage) return true;
        return false;
    }

    // Where the x-ray view draws the points: in a row that leaves room to point at each of them, because seen from
    // above they can be close together or over each other. In the order of Points, and like them from the middle.
    public Vector3[] GetMarkers()
    {
        Vector3[] markers = Array.ConvertAll(Points, point => point.Position);
        SpreadOut(Voltage.Normal, markers);
        SpreadOut(Voltage.High, markers);
        return markers;
    }

    private void SpreadOut(Voltage voltage, Vector3[] markers)
    {
        List<int> row = new();
        Vector3 middle = Vector3.zero;
        for (int i = 0; i < Points.Length; i++)
        {
            if (Points[i].Voltage != voltage) continue;
            // A node can have more points to hang a wire on, but it is one node, so it gets one mark
            if (Array.FindIndex(Points, point => point.Voltage == voltage && point.Node == Points[i].Node) != i) continue;
            row.Add(i);
            middle += Points[i].Position;
        }
        if (row.Count < 2 || NodeCount == 1 || HasWays) return;

        middle /= row.Count;
        row.Sort((a, b) => Points[a].Position.x.CompareTo(Points[b].Position.x));
        float width = Points[row[row.Count - 1]].Position.x - Points[row[0]].Position.x;
        float spacing = Mathf.Max(width / (row.Count - 1), GameRules.Power.NodeSpacing);
        for (int i = 0; i < row.Count; i++)
            markers[row[i]] = middle + Vector3.right * (spacing * (i - (row.Count - 1) * 0.5f));
        for (int i = 0; i < Points.Length; i++)
            if (Points[i].Voltage == voltage) markers[i] = markers[row.Find(first => Points[first].Node == Points[i].Node)];
    }
}
