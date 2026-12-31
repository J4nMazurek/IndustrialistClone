using System;
using UnityEngine;

[Serializable]
public class HandControlSettings
{
    [Tooltip("Seconds without a hand on the controls after which the automatic takes them back.")]
    [Min(1f)] public float WaitTime = 45f;
}

// Who works the controls of a machine: somebody in the control room, or its automatic. The automatic is a class of its
// own that moves the same controls as the player. It lets go as soon as somebody touches one, and carries on from
// wherever they are when nobody did for a while.
public class HandControl
{
    private readonly HandControlSettings settings;
    private float untouched;   // seconds

    public bool IsByHand { get; private set; }

    // Off = nobody takes over, for when logic wants to do it
    public bool HasAutomatic { get; set; } = true;
    public bool IsAutomatic => HasAutomatic && !IsByHand;

    public HandControl(HandControlSettings settings) => this.settings = settings;

    public void Touch()
    {
        IsByHand = true;
        untouched = 0f;
    }

    public void Release() => IsByHand = false;

    // A player who left keeps the controls as long as it goes at least as well as on automatic
    public void Tick(float deltaTime, bool isGoingWell)
    {
        if (!IsByHand) return;
        untouched += deltaTime;
        if (untouched > settings.WaitTime && !isGoingWell) Release();
    }

    public string Text => IsByHand ? "by hand" : HasAutomatic ? "automatic" : "automatic is off";
}
