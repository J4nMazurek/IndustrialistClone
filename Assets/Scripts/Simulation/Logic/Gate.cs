using System;
using System.Collections.Generic;
using UnityEngine;

// One gate with what is on its pins. Every signal is a number: off is 0, on is 1, a bus of 8 bits is 0 to 255, and
// something that is measured is just that. Where a gate only cares about on and off, everything above 0.5 is on.
public class Gate
{
    public const int BusBits = 8;
    private const int MostBits = 24;   // that many still fit in a float without rounding
    private const int MostWaiting = 64;
    public const int LongestText = 400;

    public GateType Type { get; }
    public readonly float[] Settings;
    public readonly float[] In, Out;
    public readonly bool[] IsUsed;     // whether something is connected to an input
    public readonly float[] Memory;
    public readonly List<float> Waiting = new();   // for a delay: seconds left and the value, one after the other

    public string Text { get; set; } = "";   // see GateType.TextName
    public bool IsHeld { get; set; }           // the player is pressing it, for a button

    public Gate(GateType type, float[] settings = null)
    {
        Type = type;
        Settings = type.GetUsualSettings();
        for (int i = 0; settings != null && i < Mathf.Min(settings.Length, Settings.Length); i++)
            Settings[i] = type.Settings[i].Fit(settings[i]);
        In = new float[type.GetInputCount(Settings)];
        IsUsed = new bool[In.Length];
        Out = new float[type.Outputs.Length];
        Memory = new float[type.Memory];
    }

    public void Step(float deltaTime) => Type.Work(this, deltaTime);

    // The player presses the button or turns the switch
    public void Press()
    {
        if (GateTypes.IsButton(Type)) Memory[0] = Settings[0];
        else if (GateTypes.IsSwitch(Type)) Memory[0] = ToNumber(!IsOn(Memory[0]));
    }

    // ---- For the types ----

    public static bool IsOn(float value) => value > 0.5f;
    public static float ToNumber(bool isOn) => isOn ? 1f : 0f;
    public static int ToBits(float value) => (int)Mathf.Clamp(Mathf.Round(value), 0f, (1 << MostBits) - 1);

    public bool IsInOn(int pin) => IsOn(In[pin]);

    // An input that nothing is connected to can count as something else than off
    public bool IsInOn(int pin, bool whenUnused) => IsUsed[pin] ? IsOn(In[pin]) : whenUnused;
    public float GetIn(int pin, float whenUnused) => IsUsed[pin] ? In[pin] : whenUnused;

    // Only in the step in which it goes on. place is where it remembers what the input was.
    public bool HasGoneOn(int pin, int place)
    {
        bool isOn = IsInOn(pin), wasOn = Memory[place] > 0.5f;
        Memory[place] = ToNumber(isOn);
        return isOn && !wasOn;
    }

    // What comes out now of a value that went in some time ago
    public float Delay(float value, float seconds, float deltaTime, float now)
    {
        float last = Waiting.Count > 0 ? Waiting[^1] : now;
        for (int i = 0; i < Waiting.Count; i += 2) Waiting[i] -= deltaTime;
        if (value != last)
        {
            if (Waiting.Count >= MostWaiting * 2) Waiting.RemoveRange(0, 2);
            Waiting.Add(seconds);
            Waiting.Add(value);
        }
        while (Waiting.Count > 0 && Waiting[0] <= deltaTime * 0.5f)
        {
            now = Waiting[1];
            Waiting.RemoveRange(0, 2);
        }
        return now;
    }
}
