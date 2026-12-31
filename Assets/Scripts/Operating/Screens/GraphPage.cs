// The last few minutes of something, over the whole screen
public class GraphPage : ScreenPage
{
    private readonly string title;
    private readonly ControlScreen.Graph graph;

    public override float DotSize => 0.008f;

    public GraphPage(string title, ControlScreen.Graph graph)
    {
        this.title = title;
        this.graph = graph;
    }

    protected override void Draw()
    {
        int top = Header(title);
        if (graph.Values.Count > 0)
            Canvas.Text(Canvas.Width - Margin, 2, GetGraphText(graph, graph.Values.GetPast(0)), Look.Bright, 1, TextSide.Right);
        DrawGraph(graph, 0, top, Canvas.Width, Canvas.Height - top);
    }
}
