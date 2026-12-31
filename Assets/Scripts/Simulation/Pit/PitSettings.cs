using System;
using UnityEngine;

// All numbers of blasting in an open pit. They are on the Open Pit Mine asset in Definitions/Tasks.
[Serializable]
public class PitSettings
{
    [Tooltip("More ore from a blast that somebody fires by hand.")]
    [Range(0f, 1f)] public float Bonus = 0.25f;
    [Tooltip("Seconds after the first signal until everybody is out of the pit.")]
    [Min(0f)] public float ClearTime = 10f;
    [Tooltip("Seconds until the first hole goes off, counted from the start of a job. The clip has it too.")]
    [Min(0f)] public float FirstHole = 1f;
    [Tooltip("Seconds between the spark and the first hole.")]
    [Min(0f)] public float Fuse = 0.12f;
    [Tooltip("Seconds between the first hole and the last.")]
    [Min(0.1f)] public float BlastTime = 1.95f;
    [Tooltip("Thousandths of a second on the plan for one second you see.")]
    [Min(1f)] public float RealDelay = 190f;

    [Header("Circuit")]
    [Tooltip("Ohm that is good.")]
    public Vector2 GoodOhm = new(20f, 30f);
    [Tooltip("Ohm the needle shows when a wire is loose.")]
    [Min(1f)] public float OpenOhm = 50f;
    [Tooltip("Seconds the crew takes to find a loose wire.")]
    [Min(0f)] public float RepairTime = 10f;
    [Tooltip("Seconds after a blast that wasn't tested until the hole that stayed behind goes off.")]
    [Min(0f)] public float MisfireTime = 15f;

    [Header("Nobody there")]
    [Tooltip("Seconds it stays armed.")]
    [Min(1f)] public float ArmedTime = 60f;
    [Tooltip("How much faster the pit works while it clears for a blast by hand, and until it made up for the time it waited.")]
    [Min(1f)] public float CatchUp = 1.6f;
    [Tooltip("Seconds a new alarm blinks and sounds.")]
    [Min(0f)] public float AlarmTime = 6f;
    public HandControlSettings Hands = new() { WaitTime = 60f };
}
