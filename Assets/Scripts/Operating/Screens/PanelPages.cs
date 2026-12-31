using UnityEngine;

// The screens on the control panels of the player. The numbers and texts are the same as those of the big displays, see
// GatePages. This is the plate with a text.
public class PanelLabelPage : ScreenPage
{
    private static readonly Color32 Plate = new(24, 26, 28, 255), Letters = new(236, 238, 236, 255);

    private readonly string text;
    private bool isDrawn;

    public PanelLabelPage(string text) => this.text = text;

    public override float DotSize => 0.0016f;
    public override bool HasChanged => !isDrawn;

    protected override void Draw()
    {
        isDrawn = true;
        Canvas.Clear(Plate);
        int size = Mathf.Clamp(Mathf.Min((Canvas.Width - Margin) / Mathf.Max(1, Canvas.Measure(text)), (Canvas.Height - 4) / PixelFont.Height), 1, 4);
        Canvas.Text(Canvas.Width / 2, (Canvas.Height - PixelFont.Height * size) / 2, text, Letters, size, TextSide.Middle);
    }
}

public class PanelGraphPage : ScreenPage
{
    private readonly PanelTask task;
    private readonly int part;
    private readonly string title;

    public PanelGraphPage(PanelTask task, int part, string title) => (this.task, this.part, this.title) = (task, part, title);

    public override float DotSize => 0.0016f;

    protected override void Draw()
    {
        int y = title.Length > 0 ? Header(title) : Margin;
        DrawGraph(task.GetGraph(part), 0, y, Canvas.Width, Canvas.Height - y);
    }
}
