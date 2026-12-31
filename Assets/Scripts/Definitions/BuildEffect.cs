using System;
using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end
public enum EffectKind { Smoke, Steam, Dust, Sparks, Embers, Light, Floodlight, Blast }

// Something that comes out of a building while it works, at one of the FX_ points in its model.
// The model also has FX_ points for breakdowns. Those aren't in the list.
[Serializable]
public class BuildEffect
{
    public EffectKind Kind;
    [Tooltip("The name of the point in the model, like FX_Smoke_01.")]
    public string Point;
    [Tooltip("How wide it is where it comes out, in metres. For a light, how far it reaches.")]
    [Min(0.05f)] public float Size = 0.5f;
    public Color Color = Color.white;
    [Tooltip("Metres per second in which smoke is blown away at most, as the building stands when it isn't turned. For a Blast.")]
    public Vector3 Push;
    [Tooltip("The part of a job in which it comes out, from 0 to 1. Only for machines with a Cycle. " +
        "A depot is at 1 while its vehicle drives, and at 0 otherwise.")]
    [Range(0f, 1f)] public float From = 0f;
    [Range(0f, 1f)] public float To = 1f;
    [Tooltip("A reading of its ControlBoard that says how much comes out, whether the machine works or not. " +
        "1 = the normal amount. Empty = always the normal amount while it works.")]
    public string Reading = "";
}
