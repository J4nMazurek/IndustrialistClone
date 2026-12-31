using System;
using System.Collections.Generic;

// What is on one screen of a machine: lines, bars and a graph, from top to bottom. A BuildTask makes it with
// ControlBoard.AddScreen, and BoardPage draws it. A machine that needs a drawing of its own gets a ScreenPage.
public class ControlScreen
{
    public class Line
    {
        public string Name;
        public Func<string> Text;
        public Func<bool> IsWrong;   // null = never
        public Func<float> Bar;      // 0 to 1, null = no bar
        public Func<float> Mark;     // where the bar should be, null = no mark
        public bool HasProblem => IsWrong != null && IsWrong();
    }

    public class Graph
    {
        public ValueGraph Values;
        public float Step;             // seconds between two values
        public float Lowest, Highest;
        public float Scale = 1f;       // from the value to what is written, like 100 for percent
        public float Limit = float.PositiveInfinity;   // a red line
    }

    public string Title { get; }
    public List<Line> Lines { get; } = new();
    public Graph Shown { get; private set; }   // or null

    public ControlScreen(string title) => Title = title;

    public ControlScreen AddLine(string name, Func<string> text, Func<bool> isWrong = null)
    {
        Lines.Add(new Line { Name = name, Text = text, IsWrong = isWrong });
        return this;
    }

    public ControlScreen AddBar(string name, Func<string> text, Func<float> value, Func<float> mark = null, Func<bool> isWrong = null)
    {
        Lines.Add(new Line { Name = name, Text = text, Bar = value, Mark = mark, IsWrong = isWrong });
        return this;
    }

    // Takes what is left below the lines
    public ControlScreen SetGraph(Graph graph)
    {
        Shown = graph;
        return this;
    }
}
