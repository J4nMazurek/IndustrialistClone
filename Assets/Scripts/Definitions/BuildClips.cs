using System;
using UnityEngine;

// The animations of a building. Tools > Fill Build Menu finds them in its model by the last part of their name.
// Which ones it has decides how it moves, see BuildAnimator.
[Serializable]
public class BuildClips
{
    [Tooltip("One whole job. It takes as long as the recipe.")]
    public AnimationClip Cycle;
    [Tooltip("Getting up to speed.")]
    public AnimationClip Start;
    [Tooltip("Repeats for as long as it's on.")]
    public AnimationClip Run;
    [Tooltip("Slowing down again.")]
    public AnimationClip Stop;
    [Tooltip("From empty to full.")]
    public AnimationClip Level;
    [Tooltip("From sunrise to sunset.")]
    public AnimationClip Day;
    [Tooltip("Stands still, with everything that belongs to a breakdown hidden.")]
    public AnimationClip Idle;

    [Header("Sorter, one for every output in the order of its nodes")]
    public AnimationClip CycleEast;
    public AnimationClip CycleNorth;
    public AnimationClip CycleSouth;

    [Header("Warehouse")]
    public AnimationClip CycleStore;
    public AnimationClip CycleFetch;

    [Header("Siren")]
    public AnimationClip CycleAlarm;

    [Header("Depots")]
    [Tooltip("From an empty vehicle to a full one.")]
    public AnimationClip Fill;
    public AnimationClip Leave;
    public AnimationClip Return;

    public bool CanRun => Start != null && Run != null && Stop != null;

    // For buildings that send things several ways, see IHasWays
    public AnimationClip[] Ways => CycleStore != null
        ? new[] { CycleStore, CycleFetch }
        : new[] { CycleEast, CycleNorth, CycleSouth };
}
