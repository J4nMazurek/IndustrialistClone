using UnityEngine;

// The graph on a control panel. It is as big as the player made it: a small one is only the line, a big one has numbers
// along its side, the time below it, and big letters.
public class PanelGraphPage : ScreenPage
{
    private const int UsualWidth = 173, UsualHeight = 110, MostSize = 6;      // dots, and how big the letters get
    private const int LeastWidth = 110, LeastHeight = 62;                     // for numbers beside it

    private static readonly int[] Splits = { 1, 2, 4, 5, 10 };

    private readonly PanelTask task;
    private readonly int part;
    private readonly string title;

    public PanelGraphPage(PanelTask task, int part, string title) => (this.task, this.part, this.title) = (task, part, title);

    public override float DotSize => 0.0016f;

    protected override void Draw()
    {
        ControlScreen.Graph graph = task.GetGraph(part);
        int size = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(Canvas.Width / (float)UsualWidth, Canvas.Height / (float)UsualHeight) * 0.8f), 1, MostSize);
        bool hasNumbers = Canvas.Width >= LeastWidth && Canvas.Height >= LeastHeight;
        string now = graph.Values.Count > 0 ? PanelTypes.WriteShort(graph.Values.GetPast(0)) : "";

        int top = Margin, line = PixelFont.Height * size;
        if (hasNumbers || title.Length > 0 && Canvas.Height >= LeastHeight)
        {
            top = Header(title, size: size);
            Canvas.Text(Canvas.Width - Margin, 2, now, Look.HeaderText, size, TextSide.Right);
        }
        int left = Margin, right = Canvas.Width - Margin, bottom = Canvas.Height - Margin;
        if (hasNumbers)
        {
            bottom -= line + 3 * size;
            int rows = Split(bottom - top, 2 * line + 4 * size);
            int widest = 0;
            for (int i = 0; i <= rows; i++) widest = Mathf.Max(widest, Canvas.Measure(GetNumber(graph, i, rows), size));
            left += widest + 4 * size;
            top += line / 2;
            for (int i = 0; i <= rows; i++)
            {
                int y = Mathf.RoundToInt(Mathf.Lerp(bottom, top, (float)i / rows));
                Canvas.Fill(left, y, right - left + 1, 1, Look.Lines);
                Canvas.Text(left - 3 * size, y - line / 2, GetNumber(graph, i, rows), Look.Text, size, TextSide.Right);
            }
            DrawTimes(graph, left, top, right, bottom, size);
        }
        else Canvas.Box(left, top, right - left + 1, bottom - top + 1, Look.Lines);
        DrawLine(graph, left, top, right, bottom, size);
    }

    private void DrawTimes(ControlScreen.Graph graph, int left, int top, int right, int bottom, int size)
    {
        float minutes = graph.Step * ValueGraph.Length / 60f;
        string first = $"-{Number(minutes, "0.#")} min";
        int columns = Split(right - left, Canvas.Measure("-00.00", size) + 8 * size);
        for (int i = 0; i <= columns; i++)
        {
            int x = Mathf.RoundToInt(Mathf.Lerp(left, right, (float)i / columns)), y = bottom + 3 * size;
            Canvas.Fill(x, top, 1, bottom - top + 1, Look.Lines);
            if (i == 0) Canvas.Text(x, y, first, Look.Text, size);
            else if (i == columns) Canvas.Text(x, y, "now", Look.Text, size, TextSide.Right);
            else if (i > 1 || (right - left) / columns > Canvas.Measure(first, size) + Canvas.Measure("-00.0", size) / 2)
                Canvas.Text(x, y, Number(-minutes * (columns - i) / columns, "0.##"), Look.Text, size, TextSide.Middle);
        }
    }

    private void DrawLine(ControlScreen.Graph graph, int left, int top, int right, int bottom, int size)
    {
        int lastX = 0, lastY = 0;
        for (int i = 0; i < graph.Values.Count; i++)
        {
            int x = Mathf.RoundToInt(Mathf.Lerp(right, left, i / (ValueGraph.Length - 1f)));
            int y = Mathf.RoundToInt(Mathf.Lerp(bottom, top, Mathf.InverseLerp(graph.Lowest, graph.Highest, graph.Values.GetPast(i))));
            for (int thick = 0; i > 0 && thick <= size; thick++) Canvas.Line(lastX, lastY - thick, x, y - thick, Look.Value);
            (lastX, lastY) = (x, y);
        }
    }

    // Into as many as have room, but only where the numbers stay round
    public static int Split(float room, float least)
    {
        int best = 1;
        foreach (int split in Splits)
            if (room / split >= least) best = split;
        return best;
    }

    private static string GetNumber(ControlScreen.Graph graph, int row, int rows) => PanelTypes.WriteShort(Mathf.Lerp(graph.Lowest, graph.Highest, (float)row / rows));
}
