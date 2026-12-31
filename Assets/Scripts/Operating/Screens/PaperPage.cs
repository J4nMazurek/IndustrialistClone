using UnityEngine;

// The paper of the Power Meter. It comes from below the pen, so the newest is at the pen and the oldest at the bottom.
// 0 is on the left. The pen of the model (Move_Pen) starts on the right, so MeterTask turns it around.
public class PaperPage : ScreenPage
{
    // Where the pen of the model is, as a part of the width and the height
    private const float ZeroAt = 0.07f, FullAt = 0.93f, PenAt = 0.3f;
    private const int Columns = 10, TextY = 14;   // below the roll

    private readonly MeterTask meter;

    public override float DotSize => 0.0025f;

    public PaperPage(MeterTask meter) => this.meter = meter;

    protected override void Draw()
    {
        int pen = Mathf.RoundToInt(Canvas.Height * PenAt), bottom = Canvas.Height - 1;
        Canvas.Clear(Look.Paper);
        for (int i = 0; i <= Columns; i++) Canvas.Fill(GetX(i / (float)Columns), 0, i % 5 == 0 ? 2 : 1, Canvas.Height, Look.PaperLines);
        Canvas.Text(GetX(0f) + 5, TextY, "0", Look.PaperText);
        Canvas.Text(GetX(0.5f), TextY, HUDTexts.Power(meter.Range * 0.5f), Look.PaperText, 1, TextSide.Middle);
        Canvas.Text(GetX(1f) - 4, TextY, HUDTexts.Power(meter.Range), Look.PaperText, 1, TextSide.Right);

        ValueGraph values = meter.History;
        for (int i = 1; i < values.Count; i++)
        {
            int fromY = GetY(i - 1), toY = GetY(i), fromX = GetX(values.GetPast(i - 1) / meter.Range), toX = GetX(values.GetPast(i) / meter.Range);
            Canvas.Line(fromX, fromY, toX, toY, Look.Ink);
            Canvas.Line(fromX + 1, fromY, toX + 1, toY, Look.Ink);
        }

        int GetY(int age) => Mathf.RoundToInt(Mathf.Lerp(pen, bottom, age / (ValueGraph.Length - 1f)));
    }

    private int GetX(float part) => Mathf.RoundToInt(Mathf.Lerp(ZeroAt, FullAt, part) * Canvas.Width);
}
