using System.Collections.Generic;
using UnityEngine;

// Where a wire hangs on a building while its voltage isn't decided yet: the first one the building has.
// Only for buildings that have wire points.
public static class WirePoints
{
    public static IReadOnlyList<Vector3> GetAny(Build build) => build.GetWirePoints(GetAnyVoltage(build));
    public static Vector3 GetAnyCenter(Build build) => build.GetWireCenter(GetAnyVoltage(build));
    public static Voltage GetHighest(Voltage a, Voltage b) => (Voltage)Mathf.Max((int)a, (int)b);

    private static Voltage GetAnyVoltage(Build build) => build.Definition.Power.Points[0].Voltage;
}
