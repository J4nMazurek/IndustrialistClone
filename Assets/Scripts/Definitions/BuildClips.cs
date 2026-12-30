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

    public bool CanRun => Start != null && Run != null && Stop != null;
}
