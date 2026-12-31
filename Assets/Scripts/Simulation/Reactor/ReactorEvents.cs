using System.Collections.Generic;

public enum ReactorAlertLevel { Note, Warning, Danger }

// The list of what happened, newest first. The control room shows it.
public class ReactorEvents
{
    private const int MostEvents = 40;

    public readonly struct Entry
    {
        public readonly float Time;   // seconds since the reactor was built
        public readonly string Text;
        public readonly ReactorAlertLevel Level;

        public Entry(float time, string text, ReactorAlertLevel level)
        {
            Time = time;
            Text = text;
            Level = level;
        }
    }

    private readonly List<Entry> entries = new();

    public IReadOnlyList<Entry> Entries => entries;

    public void Add(float time, string text, ReactorAlertLevel level = ReactorAlertLevel.Note)
    {
        entries.Insert(0, new Entry(time, text, level));
        if (entries.Count > MostEvents) entries.RemoveAt(entries.Count - 1);
    }
}
