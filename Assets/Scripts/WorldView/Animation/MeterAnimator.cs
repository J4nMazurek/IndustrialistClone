using System.Collections.Generic;
using UnityEngine;

// For the Power Meter: the pointers have a Level clip, and the drums of the counter (Digit_01, Digit_02...) are turned
// here. It counts kWh, and the last drum is a tenth of one. A drum only starts to turn in the last bit of the one after it.
public class MeterAnimator : LevelAnimator
{
    private const double KilojoulesPerNumber = 360.0;   // a tenth of a kWh
    private const double TurnsOverIn = 0.1;             // part of a round of the drum after it

    private readonly MeterTask task;
    private readonly List<(Transform Drum, Quaternion Zero)> drums = new();   // the last one first

    public MeterAnimator(Build build, MeterTask task, GameObject model, ClipPlayer player, AnimationSettings settings)
        : base(build, player, settings)
    {
        this.task = task;
        foreach (Transform part in model.GetComponentsInChildren<Transform>())
            if (part.name.StartsWith("Digit_")) drums.Add((part, part.localRotation));
        drums.Sort((a, b) => string.CompareOrdinal(b.Drum.name, a.Drum.name));
    }

    protected override void Move(float deltaTime, Weather weather)
    {
        base.Move(deltaTime, weather);
        double number = task.Total / KilojoulesPerNumber;
        for (int i = 0; i < drums.Count; i++)
        {
            double whole = System.Math.Floor(number);
            double shown = i == 0 ? number : whole + System.Math.Max(0.0, number - whole - (1.0 - TurnsOverIn)) / TurnsOverIn;
            drums[i].Drum.localRotation = drums[i].Zero * Quaternion.Euler((float)(shown % 10.0) * -36f, 0f, 0f);
            number /= 10.0;
        }
    }
}
