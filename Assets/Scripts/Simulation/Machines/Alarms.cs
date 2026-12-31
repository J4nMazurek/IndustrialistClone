using System;
using System.Collections.Generic;

public enum AlertLevel { Note, Warning, Danger }

// One thing that can be wrong with a machine
public class Alarm
{
    [NotSaved] public string Number;             // A1, A2 and so on: the same on the tile, in the events and in the manual
    [NotSaved] public string Name;               // short, for the tile on the wall
    [NotSaved] public string Text;               // a whole sentence
    [NotSaved] public AlertLevel Level;
    public Func<bool> IsWrong;
    public Func<bool> MustStop;       // a higher limit at which the machine stops by itself, null = only a warning

    public bool IsOn { get; set; }
    public float SinceOn { get; set; } = float.PositiveInfinity;   // seconds since it was last on
    public float NewFor { get; set; }   // seconds it still blinks, unless somebody presses Silence
    public bool IsNew => NewFor > 0f;
}

// Everything that can be wrong with a machine. An alarm goes on and off by itself, and a new one blinks for a while.
// The task of the machine owns it (BuildTask.Alarms) and calls Tick, and its signals are on the board of the building.
public class Alarms
{
    private const float QuietTime = 30f;   // seconds. One that comes back sooner isn't news.

    private readonly float blinkTime;
    private readonly Action<Alarm> onNew;
    private readonly List<Alarm> all = new();

    public IReadOnlyList<Alarm> All => all;
    public bool IsLoud { get; private set; }   // there is a new one
    public bool HasAny => all.Exists(alarm => alarm.IsOn);

    // onNew hears about every new one, for a list of events
    public Alarms(float blinkTime, Action<Alarm> onNew)
    {
        this.blinkTime = blinkTime;
        this.onNew = onNew;
    }

    // The order gives them their numbers, so add new ones at the end or the manuals change
    public void Add(string name, string text, Func<bool> isWrong, Func<bool> mustStop = null, AlertLevel level = AlertLevel.Warning) =>
        all.Add(new Alarm { Number = $"A{all.Count + 1}", Name = name, Text = text, IsWrong = isWrong, MustStop = mustStop, Level = level });

    public void Tick(float deltaTime)
    {
        foreach (Alarm alarm in all)
        {
            bool isWrong = alarm.IsWrong();
            alarm.SinceOn += deltaTime;
            if (isWrong && !alarm.IsOn && alarm.SinceOn > QuietTime)
            {
                alarm.NewFor = blinkTime;
                IsLoud = true;
                onNew(alarm);
            }
            else alarm.NewFor = isWrong ? alarm.NewFor - deltaTime : 0f;
            if (isWrong) alarm.SinceOn = 0f;
            alarm.IsOn = isWrong;
        }
        if (IsLoud && !all.Exists(alarm => alarm.IsNew)) IsLoud = false;
    }

    // Why the machine has to stop, or null
    public string FindStopReason()
    {
        foreach (Alarm alarm in all)
            if (alarm.MustStop != null && alarm.MustStop()) return $"{alarm.Number} {alarm.Text}";
        return null;
    }

    public void Silence()
    {
        foreach (Alarm alarm in all) alarm.NewFor = 0f;
        IsLoud = false;
    }
}
