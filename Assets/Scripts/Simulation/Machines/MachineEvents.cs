using System.Collections.Generic;

// The list of what happened to a machine, newest first. A screen of its control room can show it.
public class MachineEvents
{
    private const int MostEvents = 40;

    public readonly struct Entry
    {
        public readonly float Time;   // seconds since the machine was built
        public readonly string Text;
        public readonly AlertLevel Level;

        public Entry(float time, string text, AlertLevel level)
        {
            Time = time;
            Text = text;
            Level = level;
        }
    }

    private readonly List<Entry> entries = new();

    public IReadOnlyList<Entry> Entries => entries;

    public void Add(float time, string text, AlertLevel level = AlertLevel.Note)
    {
        entries.Insert(0, new Entry(time, text, level));
        if (entries.Count > MostEvents) entries.RemoveAt(entries.Count - 1);
    }
}
