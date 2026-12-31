using UnityEngine;

// Draws a screen that a machine describes on its ControlBoard, so a new machine doesn't need a page of its own
public class BoardPage : ScreenPage
{
    private readonly ControlScreen screen;

    public BoardPage(ControlScreen screen) => this.screen = screen;

    protected override void Draw()
    {
        int y = Header(screen.Title) + 1;
        int width = Canvas.Width - Margin * 2;
        foreach (ControlScreen.Line line in screen.Lines)
        {
            Color32 color = !line.HasProblem ? Look.Value : IsBlinkOn ? Look.Danger : Look.Warning;
            y = Row(Margin, y, width, line.Name, line.Text(), color);
            if (line.Bar == null) continue;
            Bar(Margin, y, width, 9, line.Bar(), color, line.Mark?.Invoke() ?? -1f);
            y += 15;
        }
        if (screen.Shown != null) DrawGraph(screen.Shown, 0, y + 3, Canvas.Width, Canvas.Height - y - 3);
    }
}
