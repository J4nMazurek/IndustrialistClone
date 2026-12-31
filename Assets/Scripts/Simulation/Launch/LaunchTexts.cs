using UnityEngine;

// The words of a launch, for the signs and the screens
public static class LaunchTexts
{
    // T-05:00 or T+00:12
    public static string GetClock(float clock)
    {
        int seconds = clock > 0f ? Mathf.CeilToInt(clock - 0.01f) : Mathf.FloorToInt(-clock);
        return $"T{(clock > 0f ? "-" : "+")}{seconds / 60:00}:{seconds % 60:00}";
    }

    public static string GetStep(LaunchCount count)
    {
        LaunchCountSettings times = count.Settings.Count;
        if (count.IsGoingBack) return "Count aborted";
        if (count.IsHeld && count.CanHold) return "Hold";
        if (count.Clock <= 0f) return "Lift-off";
        if (count.Clock <= times.Engines) return "Engines start";
        if (count.Clock <= times.Arms) return "Service arms away";
        if (count.Clock <= times.Water) return "Water on the pad";
        if (count.IsCommitted) return "Launch";
        if (!count.Hands.IsByHand) return "Automatic count";
        if (!count.IsAllGo) return "Waits for six times GO";
        return count.HasKey ? "Waits for the button" : "Waits for the key";
    }

    public static string GetAnswer(LaunchDesk desk) => desk.Answer switch
    {
        DeskAnswer.Thinks => "...",
        DeskAnswer.Go => "GO",
        DeskAnswer.NoGo => "NO GO",
        _ => "-"
    };
}
