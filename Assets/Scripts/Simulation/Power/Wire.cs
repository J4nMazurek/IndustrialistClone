using UnityEngine;

// One wire between two power nodes. Power only goes one way through it.
public class Wire
{
    public int InstanceID { get; }
    public WireEnd Start { get; private set; }   // power goes from here
    public WireEnd End { get; private set; }     // to here
    public Build From => Start.Build;
    public Build To => End.Build;
    public PowerNode FromNode { get; private set; }
    public PowerNode ToNode { get; private set; }
    public Voltage Voltage => Start.Voltage;     // the same at both ends
    public NodeColor Color => GetColor(FromNode, ToNode);

    public float Flow { get; set; }    // kW, set by Electricity every hop
    public float Length { get; }       // metres

    // Only for Electricity, for the hop that is going on
    public double Moved;    // kJ
    public double Share;    // of this round
    public bool IsOpen;

    public Wire(int instanceID, WireEnd start, WireEnd end)
    {
        InstanceID = instanceID;
        Hang(start, end);
        Length = GetDistance(start.Position, end.Position);
    }

    private void Hang(WireEnd start, WireEnd end)
    {
        Start = start;
        End = end;
        FromNode = start.Node;
        ToNode = end.Node;
        Line = WireLine.Between(start, end);
        XRayLine = WireLine.BetweenMarkers(start, end);
    }

    public WireLine Line { get; private set; }
    public WireLine XRayLine { get; private set; }

    public Build GetOther(Build build) => build == From ? To : From;
    public PowerNode GetOther(PowerNode node) => node == FromNode ? ToNode : FromNode;

    // Only for World, which has to tell the rest about it
    public void TurnAround()
    {
        Hang(End, Start);
        Flow = 0f;
    }

    // A wire has the color of the pole it hangs on, and none between two buildings with a single node
    public static NodeColor GetColor(PowerNode a, PowerNode b) => a.Color != NodeColor.None ? a.Color : b.Color;

    // Height doesn't count, so a pole reaches equally far in every direction
    public static float GetDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
