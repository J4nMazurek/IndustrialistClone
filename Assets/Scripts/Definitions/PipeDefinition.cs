using System;
using UnityEngine;

// One kind and tier of pipe, and the models it is made of
[CreateAssetMenu(fileName = "NewPipeDefinition", menuName = "Definitions/Pipe")]
public class PipeDefinition : ScriptableObject
{
    // The same shape with different ends: open metal joins another pipe, a port is the yellow plate
    [Serializable]
    public struct Shape
    {
        [Tooltip("All ends open.")] public GameObject Mid;
        [Tooltip("A port on the north side, the rest open.")] public GameObject PortMetal;
        [Tooltip("All ends are ports.")] public GameObject PortPort;
    }

    public string Key;
    public string DisplayName;
    public ResourceKind Kind;
    [Tooltip("Pipes can be upgraded to a higher tier of the same kind. Higher tiers are thinner.")]
    public int Tier = 1;
    [Tooltip("How much one cell can hold.")]
    [Min(1)] public int Capacity = 4;
    [Tooltip("How much can go through each port of a machine per second. The slowest pipe decides for everything it is joined to.")]
    [Min(0.1f)] public float Speed = 3f;

    [Tooltip("Dollars for one cell.")]
    [Min(0)] public int Price = 20;

    [Header("Models, by the sides that are open before turning")]
    [Tooltip("North and south")] public Shape Straight;
    [Tooltip("North and west")] public Shape Turn;
    [Tooltip("North, east and west")] public Shape Tee;
    [Tooltip("All four sides")] public Shape Junction;

    // connections: sides joined to another pipe. ports: sides with a machine's port in front of them.
    // thinner: joined sides where the other pipe is thinner. An open end would leave a hole there.
    public PipePiece GetPiece(PipeSides connections, PipeSides ports, PipeSides thinner)
    {
        PipeSides plates = CloseLooseEnds(connections, ports | thinner);
        PipeSides sides = connections | plates;
        Shape shape = GetShape(sides, out PipeSides shapeSides);

        PipePiece best = default;
        int bestCost = int.MaxValue;
        TryModel(shape.PortMetal, PipeSides.North);
        TryModel(shape.Mid, PipeSides.None);
        TryModel(shape.PortPort, shapeSides);
        return best;

        // Remembers the model if one of the ways to turn it fits better than what was found before
        void TryModel(GameObject model, PipeSides modelPlates)
        {
            for (int way = 0; way < 8; way++)
            {
                int rotation = way % 4;
                bool mirrored = way >= 4;
                if (TurnSides(shapeSides, rotation, mirrored) != sides) continue;

                int cost = GetCost(TurnSides(modelPlates, rotation, mirrored), plates, thinner);
                if (cost >= bestCost) continue;
                bestCost = cost;
                best = new PipePiece(model, rotation, mirrored);
            }
        }
    }

    // A pipe always has at least two ends. Loose ones get a port plate.
    private static PipeSides CloseLooseEnds(PipeSides connections, PipeSides plates)
    {
        PipeSides sides = connections | plates;
        if (sides == PipeSides.None) return PipeSides.East | PipeSides.West;
        return sides.Count() == 1 ? plates | sides.Opposite() : plates;
    }

    // The shape for this many ends, and which sides are open before it is turned
    private Shape GetShape(PipeSides sides, out PipeSides shapeSides)
    {
        switch (sides.Count())
        {
            case 2 when sides == sides.Opposite():
                shapeSides = PipeSides.North | PipeSides.South;
                return Straight;
            case 2:
                shapeSides = PipeSides.North | PipeSides.West;
                return Turn;
            case 3:
                shapeSides = PipeSides.North | PipeSides.East | PipeSides.West;
                return Tee;
            default:
                shapeSides = PipeSides.All;
                return Junction;
        }
    }

    // Not every mix of plates exists as a model. A plate against another pipe looks worse than an open end
    // against a machine, so it costs more. A hole is the worst.
    private static int GetCost(PipeSides modelPlates, PipeSides wantedPlates, PipeSides thinner)
    {
        int tooMany = (modelPlates & ~wantedPlates).Count();
        int missing = (wantedPlates & ~modelPlates).Count();
        int holes = (thinner & ~modelPlates).Count();
        return tooMany * 2 + missing + holes * 10;
    }

    private static PipeSides TurnSides(PipeSides sides, int rotation, bool mirrored) =>
        (mirrored ? sides.Mirror() : sides).Rotate(rotation);
}
