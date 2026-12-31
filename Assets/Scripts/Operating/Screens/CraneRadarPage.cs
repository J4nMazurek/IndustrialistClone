using UnityEngine;

// The round screen in the cabin of the crane: the yard from above, with the way you look up. The yellow block has to go to
// the dashed white one.
public class CraneRadarPage : ScreenPage
{
    private const float DotsPerMetre = 5.4f, Wide = 1.9f;   // the yard is narrow, so it's drawn wider than it is
    private const float RoundTime = 3f;                     // of the beam, in seconds
    private static readonly Color32 dark = new(2, 9, 5, 255), rings = new(10, 58, 30, 255), lines = new(34, 150, 74, 255),
        bright = new(120, 255, 160, 255), yellow = new(255, 214, 40, 255), white = new(235, 245, 238, 255), black = new(0, 0, 0, 255);

    private readonly CraneTask task;
    private readonly Crane crane;

    public override float DotSize => 0.0025f;

    public CraneRadarPage(CraneTask task)
    {
        this.task = task;
        crane = task.Crane;
    }

    protected override void Draw()
    {
        Canvas.Clear(dark);
        int middle = Canvas.Width / 2;
        for (int i = 1; i <= 3; i++) Canvas.Circle(middle, middle, middle * i / 3f - 1, rings);
        DrawBeam(middle);

        float end = task.Settings.BridgeEnd, side = task.Settings.TrolleyEnd + 0.7f;
        DrawBlock(new Vector2(0f, end * 0.5f), new Vector2(side, end * 0.5f + 0.8f), rings, false);
        CraneYard yard = crane.Yard;
        foreach (CraneYard.Load load in yard.Loads)
            if (load != yard.Wanted) DrawBlock(load.Place, load.Info.Reach * 0.9f, lines, false);
        DrawBlock(yard.Target.Place, yard.Wanted.Info.Reach, white, true);
        DrawBlock(yard.Wanted.Place, yard.Wanted.Info.Reach * 0.9f, yellow, false);
        if (IsBlinkOn || crane.Load != yard.Wanted) DrawBlock(yard.Wanted.Place, yard.Wanted.Info.Reach * 0.55f, yellow, false);

        Vector2Int left = ToScreen(new Vector2(-side, crane.Now.Trolley.y)), right = ToScreen(new Vector2(side, crane.Now.Trolley.y));
        Canvas.Line(left.x, left.y, right.x, right.y, lines);
        Vector2Int hook = ToScreen(crane.Now.HookPlace);
        Canvas.Line(hook.x - 4, hook.y, hook.x + 4, hook.y, bright);
        Canvas.Line(hook.x, hook.y - 4, hook.x, hook.y + 4, bright);

        Vector2 goal = crane.Load == yard.Wanted ? yard.Target.Place : yard.Wanted.Place;
        Vector2 way = goal - crane.Now.HookPlace;
        Canvas.Text(middle + 22, middle - 14, Number(way.magnitude, "0.0"), white);
        Canvas.Text(middle + 22, middle - 4, "M", lines);
        Canvas.Text(middle + 22, middle + 10, $"{Number(crane.Tonnes)} T", crane.IsOverloaded ? yellow : bright);
        Canvas.Text(middle - 22, middle - 4, $"No {yard.Placed + 1}", lines, 1, TextSide.Right);
        CutRound(middle);
    }

    private void DrawBeam(int middle)
    {
        float angle = Time.time / RoundTime * 2f * Mathf.PI;
        for (int i = 0; i < 14; i++)
        {
            float at = angle - i * 0.045f;
            Canvas.Line(middle, middle, middle + Mathf.RoundToInt(Mathf.Sin(at) * middle), middle - Mathf.RoundToInt(Mathf.Cos(at) * middle),
                Color32.Lerp(new Color32(24, 120, 58, 255), dark, i / 14f));
        }
    }

    private Vector2Int ToScreen(Vector2 place) => new(
        Canvas.Width / 2 + Mathf.RoundToInt(place.x * DotsPerMetre * Wide),
        Canvas.Height / 2 - Mathf.RoundToInt((place.y - task.Settings.BridgeEnd * 0.5f) * DotsPerMetre));

    private void DrawBlock(Vector2 place, Vector2 reach, Color32 color, bool isDashed)
    {
        Vector2Int from = ToScreen(place + new Vector2(-reach.x, reach.y)), to = ToScreen(place + new Vector2(reach.x, -reach.y));
        for (int x = from.x; x <= to.x; x++)
            if (!isDashed || (x - from.x) / 3 % 2 == 0)
            {
                Canvas.Dot(x, from.y, color);
                Canvas.Dot(x, to.y, color);
            }
        for (int y = from.y; y <= to.y; y++)
            if (!isDashed || (y - from.y) / 3 % 2 == 0)
            {
                Canvas.Dot(from.x, y, color);
                Canvas.Dot(to.x, y, color);
            }
    }

    private void CutRound(int middle)
    {
        for (int y = 0; y < Canvas.Height; y++)
            for (int x = 0; x < Canvas.Width; x++)
                if ((x - middle) * (x - middle) + (y - middle) * (y - middle) > middle * middle) Canvas.Dots[y * Canvas.Width + x] = black;
    }
}
