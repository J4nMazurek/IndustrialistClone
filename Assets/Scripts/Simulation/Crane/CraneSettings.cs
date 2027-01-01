using System;
using UnityEngine;

// The numbers of a crane somebody can ride in. Metres and seconds. Every place is measured from the yard floor below the
// hook of the parked crane: Ahead is the way you look in the cabin, Side is to your right.
[Serializable]
public class CraneSettings
{
    [Serializable]
    public class Part
    {
        public string Name;               // on the model
        public Vector2 Place;             // x = side, y = ahead
        [Min(0f)] public float Height = 1f;
        [Tooltip("Half its width and half its length.")]
        public Vector2 Reach = Vector2.one * 0.8f;
        [Min(0f)] public float Tonnes = 20f;
        [Tooltip("Short enough for the wagon.")]
        public bool FitsWagon = true;
    }

    [Serializable]
    public class Spot
    {
        public Vector2 Place;
        [Min(0f)] public float Height;
        public bool IsWagon;
    }

    [Header("How far and how fast")]
    [Tooltip("The bridge starts at 0, where it's parked.")]
    [Min(0f)] public float BridgeEnd = 16.7f;
    [Min(0f)] public float TrolleyEnd = 1.25f;
    [Tooltip("The lower side of the magnet: at the top and where it's parked.")]
    public float HookTop = 5.3f;
    public float HookParked = 4.255f;
    [Tooltip("Where the rope starts. A longer rope swings slower.")]
    public float RopeTop = 7.73f;
    [Min(0.1f)] public float BridgeSpeed = 4f;
    [Min(0.1f)] public float TrolleySpeed = 1.6f;
    [Min(0.1f)] public float HoistSpeed = 1.7f;
    [Tooltip("m/s²")]
    [Min(0.1f)] public float DriveAcceleration = 1.7f;
    [Min(0.1f)] public float HoistAcceleration = 2.5f;
    [Min(0.1f)] public float EmergencyBrake = 11f;

    [Header("Swing")]
    [Tooltip("How fast a swing dies out by itself.")]
    [Min(0f)] public float Damping = 0.9f;
    [Tooltip("Degrees that the rope leans at most. Close to it the swing is braked, so it never stops with a jerk.")]
    [Range(1f, 45f)] public float MostLean = 20f;
    [Tooltip("Alarm A4.")]
    [Min(0f)] public float SwingLimit = 0.5f;
    [Tooltip("From the parked hook back to the glass of the cabin, which rides along. Nothing swings into it.")]
    [Min(0f)] public float CabinGap = 2.05f;
    [Tooltip("Above this height there is the cabin and not the space below it.")]
    public float CabinFloor = 3.9f;
    [Tooltip("The posts that carry the track, and half how thick they are.")]
    public Vector2[] Posts = { new(-1.975f, 8.1f), new(1.975f, 8.1f) };
    [Min(0f)] public float PostReach = 0.2f;

    [Header("Load")]
    [Tooltip("Tonnes. Above it the hoist only goes down, alarm A1.")]
    [Min(0f)] public float SafeLoad = 50f;
    [Tooltip("How much more a load weighs when it's pulled up quickly.")]
    [Min(0f)] public float Jerk = 0.7f;
    [Tooltip("How close the magnet has to be.")]
    [Min(0f)] public float GripDistance = 0.08f;

    [Header("Working by hand")]
    [Tooltip("How close to the middle of its place a part has to stand.")]
    [Min(0f)] public float Precision = 0.35f;
    [Tooltip("Seconds of the job of the hall that one part saves.")]
    [Min(0f)] public float Saves = 10f;
    [Tooltip("How fast the hall works while it makes up those seconds.")]
    [Min(1.1f)] public float RushSpeed = 2f;
    [Min(0f)] public float StopTime = 3f;
    [Tooltip("Seconds after which the crane drives itself home when nobody sits in it.")]
    [Min(0f)] public float WaitTime = 8f;

    [Header("In the yard")]
    public Part[] Parts =
    {
        new() { Name = "Loose1", Place = new Vector2(0f, 2.5f), Height = 0.43f, Reach = new Vector2(0.63f, 0.9f), Tonnes = 22f, FitsWagon = false },
        new() { Name = "Loose2", Place = new Vector2(0f, 5.2f), Height = 0.39f, Reach = new Vector2(0.8f, 0.8f), Tonnes = 14f },
        new() { Name = "Loose3", Place = new Vector2(0f, 10.3f), Height = 1.16f, Reach = new Vector2(0.55f, 0.8f), Tonnes = 44f },
        new() { Name = "Loose4", Place = new Vector2(0f, 12.5f), Height = 0.7f, Reach = new Vector2(0.8f, 0.8f), Tonnes = 9f },
        new() { Name = "Loose5", Place = new Vector2(-0.1f, 0.35f), Height = 0.8f, Reach = new Vector2(0.6f, 1.2f), Tonnes = 31f, FitsWagon = false }
    };
    public Spot[] Spots =
    {
        new() { Place = new Vector2(0f, 16.5f), Height = 0.69f, IsWagon = true }, new() { Place = new Vector2(0f, 14.9f), Height = 0.69f, IsWagon = true },
        new() { Place = new Vector2(0f, 7.7f) }, new() { Place = new Vector2(0f, 2.5f) }, new() { Place = new Vector2(0f, 5.2f) },
        new() { Place = new Vector2(0f, 10.3f) }, new() { Place = new Vector2(0f, 12.5f) }, new() { Place = new Vector2(-0.1f, 0.35f) }
    };
    [Tooltip("The middle of the wagon, and half its width and length.")]
    public Vector2 Wagon = new(0f, 15.7f);
    public Vector2 WagonReach = new(0.95f, 1.7f);
    public float WagonHeight = 0.69f;
}
