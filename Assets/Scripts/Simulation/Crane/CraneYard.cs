using System;
using UnityEngine;

// What stands in the yard of a crane, where it can stand, and the order for the driver: which part has to go where
public class CraneYard
{
    public class Load
    {
        public CraneSettings.Part Info;
        public Vector2 Place;    // of its middle
        public float Foot;       // height of its lower side
        public bool IsHeld;
        public float Top => Foot + Info.Height;
    }

    private readonly CraneSettings settings;
    private const float Overlap = 0.75f;      // loads are rounder than their boxes
    private const float SettleSpeed = 1.2f;   // metres per second

    private readonly System.Random random;
    private Load settling;                    // slides into the middle of the place it was put on
    private Vector2 settlesAt;
    private int target;                       // which of the spots

    public Load[] Loads { get; }
    public Load Wanted { get; private set; }                // the part of the order
    public CraneSettings.Spot Target => settings.Spots[target];   // and where it goes
    public int Placed { get; private set; }

    public CraneYard(CraneSettings settings, int seed)
    {
        this.settings = settings;
        random = new System.Random(seed);
        Loads = Array.ConvertAll(settings.Parts, part => new Load { Info = part, Place = part.Place });
        PickOrder();
    }

    // The highest thing below something of this size
    public float GetGround(Vector2 place, Vector2 reach, Load except = null)
    {
        float highest = IsOver(place, reach, settings.Wagon, settings.WagonReach) ? settings.WagonHeight : 0f;
        foreach (Load load in Loads)
            if (load != except && !load.IsHeld && IsOver(place, reach * Overlap, load.Place, load.Info.Reach * Overlap)) highest = Mathf.Max(highest, load.Top);
        return highest;
    }

    private static bool IsOver(Vector2 a, Vector2 reachA, Vector2 b, Vector2 reachB) =>
        Mathf.Abs(a.x - b.x) < reachA.x + reachB.x - 0.02f && Mathf.Abs(a.y - b.y) < reachA.y + reachB.y - 0.02f;

    // What the magnet touches there
    public Load Find(Vector2 place, float height)
    {
        foreach (Load load in Loads)
            if (Mathf.Abs(load.Place.x - place.x) < load.Info.Reach.x && Mathf.Abs(load.Place.y - place.y) < load.Info.Reach.y
                && Mathf.Abs(load.Top - height) < settings.GripDistance) return load;
        return null;
    }

    public bool IsAbove(Vector2 place) => Vector2.Distance(place, Target.Place) < settings.Precision;

    // True if that was the order
    public bool PutDown(Load load)
    {
        load.IsHeld = false;
        if (load != Wanted || !IsAbove(load.Place) || Mathf.Abs(load.Foot - Target.Height) > 0.1f) return false;
        Placed++;
        (settling, settlesAt) = (load, Target.Place);
        PickOrder();
        return true;
    }

    public void Tick(float deltaTime)
    {
        if (settling == null) return;
        if (!settling.IsHeld) settling.Place = Vector2.MoveTowards(settling.Place, settlesAt, SettleSpeed * deltaTime);
        if (settling.IsHeld || settling.Place == settlesAt) settling = null;
    }

    // For the automatic: the closest free place for what hangs on the hook
    public Vector2 FindFreePlace(Load load, Func<Vector2, bool> canReach)
    {
        Vector2 best = load.Place;
        float least = float.PositiveInfinity;
        foreach (CraneSettings.Spot spot in settings.Spots)
        {
            float distance = Vector2.Distance(spot.Place, load.Place);
            if (distance >= least || !canReach(spot.Place) || !IsFree(spot, load)) continue;
            least = distance;
            best = spot.Place;
        }
        return best;
    }

    private bool IsFree(CraneSettings.Spot spot, Load load) =>
        (!spot.IsWagon || load.Info.FitsWagon) && GetGround(spot.Place, load.Info.Reach, load) <= spot.Height + 0.01f;

    // First the wagon is loaded, then unloaded again
    private void PickOrder()
    {
        Load last = Wanted;
        bool hasRoom = Array.Exists(settings.Spots, spot => spot.IsWagon && Array.Exists(Loads, load => !IsOnWagon(load) && IsFree(spot, load)));
        for (int i = 0; i < 200; i++)
        {
            Load load = Loads[random.Next(Loads.Length)];
            int place = random.Next(settings.Spots.Length);
            CraneSettings.Spot spot = settings.Spots[place];
            bool isEasy = i > 100;   // anything that fits, so there is always an order
            if (load == last || !IsFree(spot, load) || Vector2.Distance(spot.Place, load.Place) < 1f) continue;
            if (!isEasy && (hasRoom ? !spot.IsWagon || IsOnWagon(load) : !IsOnWagon(load) || spot.IsWagon)) continue;
            (Wanted, target) = (load, place);
            return;
        }
        (Wanted, target) = (Loads[0], 2);
    }

    private static bool IsOnWagon(Load load) => load.Foot > 0.3f;
}
