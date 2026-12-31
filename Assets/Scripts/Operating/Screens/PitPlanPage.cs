using UnityEngine;

// The blast plan on the tube in the cabin: the holes from above with their delays, and how far the preparations are
public class PitPlanPage : ScreenPage
{
    private const int Side = 9, Left = 4, Top = 30, StepX = 21, StepY = 34, Radius = 4;
    private static readonly Color32 dark = new(14, 8, 2, 255), amber = new(255, 168, 40, 255), dim = new(120, 74, 16, 255), flash = new(255, 246, 214, 255);

    public override float DotSize => 0.0026f;

    private readonly PitBlast blast;
    private int lastNumber;
    private float firedAt = float.NegativeInfinity;

    public PitPlanPage(PitBlast blast)
    {
        this.blast = blast;
        lastNumber = blast.Number;
    }

    protected override void Draw()
    {
        if (lastNumber != blast.Number) firedAt = Time.time;
        lastNumber = blast.Number;

        Canvas.Clear(dark);
        float since = Time.time - firedAt;
        bool isBlasting = since < blast.Settings.BlastTime + 4f;
        BlastPattern pattern = isBlasting ? blast.FiredPattern : blast.Pattern;
        Canvas.Text(Side, 5, "BLAST PLAN", amber);
        Canvas.Text(Canvas.Width - Side, 5, $"No {blast.Number:000}", dim, 1, TextSide.Right);
        Canvas.Fill(0, 15, Canvas.Width, 1, dim);

        DrawHoles(BlastPatterns.GetDelays(pattern), isBlasting ? since : -1f);
        DrawEdge();
        DrawState(pattern);
        for (int y = 0; y < Canvas.Height; y += 3) DimLine(y);
    }

    private void DrawHoles(float[] delays, float since)
    {
        for (int hole = 0; hole < BlastPatterns.Holes; hole++)
        {
            int x = Left + hole % BlastPatterns.Columns * StepX + StepX / 2;
            int y = Top + hole / BlastPatterns.Columns * StepY;
            float time = delays[hole] * blast.Settings.BlastTime;
            bool isGone = since > time && hole != blast.Misfired;
            if (isGone && since < time + 0.35f) Canvas.Fill(x - Radius - 1, y - Radius - 1, Radius * 2 + 3, Radius * 2 + 3, flash);
            else if (isGone)
            {
                Canvas.Line(x - 3, y - 3, x + 3, y + 3, dim);
                Canvas.Line(x - 3, y + 3, x + 3, y - 3, dim);
            }
            else
            {
                Canvas.Circle(x, y, Radius, amber);
                if (blast.IsArmed || since >= 0f) Canvas.Fill(x - 2, y - 2, 5, 5, amber);
                else Canvas.Dot(x, y, amber);
            }
            Canvas.Text(x, y + 8, Number(time * blast.Settings.RealDelay), dim, 1, TextSide.Middle);
        }
    }

    // Where the bench ends, with the way the rock goes
    private void DrawEdge()
    {
        int y = Top + StepY + 20;
        for (int x = 6; x < Canvas.Width - 8; x += 8) Canvas.Line(x, y + (x / 8 % 2) * 2, x + 8, y + (x / 8 + 1) % 2 * 2, amber);
        for (int x = 24; x < Canvas.Width; x += 42)
        {
            Canvas.Line(x, y + 4, x, y + 9, dim);
            Canvas.Line(x - 2, y + 7, x, y + 9, dim);
            Canvas.Line(x + 2, y + 7, x, y + 9, dim);
        }
    }

    private void DrawState(BlastPattern pattern)
    {
        int y = Canvas.Height - 38;
        float between = blast.Settings.BlastTime * blast.Settings.RealDelay / (BlastPatterns.Holes - 1);
        Canvas.Text(Side, y, $"PATTERN {BlastPatterns.GetName(pattern).ToUpperInvariant()}", amber);
        Canvas.Text(Canvas.Width - Side, y, $"DELAY {Number(between)} MS", amber, 1, TextSide.Right);
        string circuit = blast.IsOpen ? "OPEN" : blast.Needle > 0f ? $"{Number(blast.Needle)} OHM" : blast.IsTested ? "GOOD" : "NOT TESTED";
        Canvas.Text(Side, y + 11, $"CIRCUIT {circuit}", amber);

        string state = blast.HasFired ? "FIRED" : blast.IsArmed ? "ARMED" : blast.IsClear ? "PIT CLEAR"
            : blast.ClearIn > 0f && blast.IsClaimed ? $"CLEARING {Number(blast.ClearIn)}" : blast.IsClaimed ? "SHOVEL MOVES OUT" : "NOT ARMED";
        bool isLoud = blast.IsArmed && IsBlinkOn;
        if (isLoud) Canvas.Fill(0, y + 21, Canvas.Width, 13, amber);
        Canvas.Text(Canvas.Width / 2, y + 24, state, isLoud ? dark : amber, 1, TextSide.Middle);
    }

    private void DimLine(int y)
    {
        Color32[] dots = Canvas.Dots;
        for (int i = y * Canvas.Width; i < (y + 1) * Canvas.Width; i++) dots[i] = Color32.Lerp(dots[i], dark, 0.3f);
    }
}
