using UnityEngine;

// The screens on the control panels of the player. The numbers and texts are the same as those of the big displays, see
// GatePages. This is the plate with a text.
public class PanelLabelPage : ScreenPage
{
    private static readonly Color32 Plate = new(24, 26, 28, 255), Letters = new(236, 238, 236, 255);

    private const int MostSize = 30;

    private readonly string text;
    private bool isDrawn;

    public PanelLabelPage(string text) => this.text = text;

    public override float DotSize => 0.0016f;
    public override bool HasChanged => !isDrawn;
    public override float RefreshTime => 5f;   // it never changes, so others can go first

    protected override void Draw()
    {
        isDrawn = true;
        Canvas.Clear(Plate);
        int size = Mathf.Clamp(Mathf.Min((Canvas.Width - Margin) / Mathf.Max(1, Canvas.Measure(text)), (Canvas.Height - 4) / PixelFont.Height), 1, MostSize);
        Canvas.Text(Canvas.Width / 2, (Canvas.Height - PixelFont.Height * size) / 2, text, Letters, size, TextSide.Middle);
    }
}
