using UnityEngine;

// The screen above the window of a hot cell: what the camera on the wrist sees, in one colour like an old monitor. The
// radiation makes white dots and stripes in it, more of them when it holds something hot.
public class CellCameraPage : ScreenPage
{
    private static readonly Color32 dark = new(6, 10, 2, 255), light = new(214, 255, 120, 255), white = new(245, 250, 235, 255);

    private readonly HotCellTask task;
    private readonly System.Random random = new();

    public override float DotSize => 0.0036f;
    public override float RefreshTime => 0.1f;

    public CellCameraPage(HotCellTask task) => this.task = task;

    protected override void Draw()
    {
        HotCell cell = task.Cell;
        CellArm arm = cell.Arms[1].IsHeld || (!cell.Arms[0].IsHeld && cell.Arms[0].Piece == null) ? cell.Arms[1] : cell.Arms[0];
        float noise = arm.Piece != null ? 0.03f : 0.008f;
        Color32[] picture = WristCamera.Current != null ? WristCamera.Current.Look(task, Canvas.Width, Canvas.Height) : null;
        if (picture != null && picture.Length == Canvas.Dots.Length) DrawPicture(picture, noise);
        else Canvas.Clear(dark);

        int middleX = Canvas.Width / 2, middleY = Canvas.Height / 2;
        Canvas.Fill(middleX - 9, middleY, 6, 1, white);
        Canvas.Fill(middleX + 4, middleY, 6, 1, white);
        Canvas.Fill(middleX, middleY - 9, 1, 6, white);
        Canvas.Fill(middleX, middleY + 4, 1, 6, white);
        Canvas.Text(6, 5, arm.IsRight ? "ARM R" : "ARM L", white);
        Canvas.Text(Canvas.Width - 6, 5, $"{Number(cell.CellDose * (arm.Piece != null ? 1.7f : 1f))} Sv/h", white, 1, TextSide.Right);
        string holds = arm.Piece == null ? arm.IsGripping ? "GRIP SHUT" : "GRIP OPEN" : arm.Piece.Info.Slot switch { 0 => "FUEL PELLETS", 1 => "CLADDING", _ => "SPACERS" };
        Canvas.Text(6, Canvas.Height - 13, holds, white);
        if (IsBlinkOn) Canvas.Text(Canvas.Width - 6, Canvas.Height - 13, "LIVE", white, 1, TextSide.Right);
    }

    private void DrawPicture(Color32[] picture, float noise)
    {
        Color32[] dots = Canvas.Dots;
        int bar = random.Next(Canvas.Height * 6);   // now and then a stripe
        for (int y = 0; y < Canvas.Height; y++)
        {
            float line = y % 2 == 0 ? 1f : 0.86f;
            if (y >= bar && y < bar + 3) line *= 1.5f;
            for (int x = 0; x < Canvas.Width; x++)
            {
                int i = y * Canvas.Width + x;
                Color32 dot = picture[i];
                float brightness = (dot.r * 0.35f + dot.g * 0.5f + dot.b * 0.15f) / 255f * line;
                dots[i] = random.NextDouble() < noise ? white : Color32.Lerp(dark, light, brightness);
            }
        }
    }
}
