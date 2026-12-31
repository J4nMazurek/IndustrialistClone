using UnityEngine;

// The pictures on the screens of the Launch Complex, made of lines and dots
public static class LaunchDrawings
{
    // The rocket on the pad with its tanks: the oxygen above the hydrogen in every stage. top is its nose.
    public static void Rocket(PixelCanvas canvas, int x, int top, int height, float filled, Color32 line, Color32 oxygen, Color32 hydrogen)
    {
        int half = height / 14, nose = height / 7, engine = height / 24;
        int bodyTop = top + nose, bottom = top + height - engine;
        const float split = 0.5f;   // where the first stage begins
        for (int i = 0; i < nose; i++)   // the nose
        {
            int width = Mathf.RoundToInt(half * Mathf.Sqrt((float)i / nose));
            canvas.Dot(x - width, top + i, line);
            canvas.Dot(x + width, top + i, line);
        }
        canvas.Box(x - half, bodyTop, half * 2 + 1, bottom - bodyTop, line);
        // Three stages, the first one is the longest
        float[] ends = { 0f, 0.22f, split, 1f };
        for (int i = 0; i < 3; i++)
        {
            int from = GetY(ends[i]), to = GetY(ends[i + 1]), middle = GetY(Mathf.Lerp(ends[i], ends[i + 1], 0.38f));
            canvas.Fill(x - half, to - 1, half * 2, 2, line);
            Tank(from + 4, middle, oxygen);
            Tank(middle + 3, to - 4, hydrogen);
        }

        // The boosters and the engines
        int booster = half / 2 + 1, boosterTop = GetY(split + 0.12f);
        foreach (int side in new[] { -1, 1 })
        {
            int center = x + side * (half + booster + 2);
            canvas.Box(center - booster, boosterTop, booster * 2, bottom - boosterTop, line);
            canvas.Line(center - booster, boosterTop, center, boosterTop - booster * 3, line);
            canvas.Line(center + booster - 1, boosterTop, center, boosterTop - booster * 3, line);
            canvas.Box(center - booster + 1, bottom, booster * 2 - 2, engine, line);
        }
        canvas.Box(x - half + 3, bottom, half - 4, engine, line);
        canvas.Box(x + 2, bottom, half - 4, engine, line);

        int GetY(float part) => Mathf.RoundToInt(Mathf.Lerp(bodyTop, bottom, part));

        void Tank(int from, int to, Color32 color)
        {
            int full = to - from, level = Mathf.RoundToInt(full * filled);
            canvas.Box(x - half + 3, from, half * 2 - 5, full, line);
            canvas.Fill(x - half + 5, to - level + 1, half * 2 - 9, level - 2, color);
        }
    }

    public static void WindRose(PixelCanvas canvas, int x, int y, int radius, Color32 line, Color32 dim, Color32 arrow)
    {
        canvas.Circle(x, y, radius, dim);
        canvas.Circle(x, y, radius * 0.6f, dim);
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Vector2 way = new(Mathf.Cos(angle), Mathf.Sin(angle));
            canvas.Line(x + Mathf.RoundToInt(way.x * radius * 0.85f), y + Mathf.RoundToInt(way.y * radius * 0.85f),
                x + Mathf.RoundToInt(way.x * radius), y + Mathf.RoundToInt(way.y * radius), line);
        }
        Vector2 wind = GameRules.Weather.WindDirection.normalized * radius * 0.75f;   // north is up
        Arrow(canvas, x - wind.x, y + wind.y, x + wind.x, y - wind.y, arrow);
    }

    private static void Arrow(PixelCanvas canvas, float x, float y, float toX, float toY, Color32 color)
    {
        Vector2 way = new Vector2(toX - x, toY - y).normalized * 8f, side = new(-way.y * 0.5f, way.x * 0.5f);
        Line(x, y, toX, toY);
        Line(toX, toY, toX - way.x + side.x, toY - way.y + side.y);
        Line(toX, toY, toX - way.x - side.x, toY - way.y - side.y);

        void Line(float fromX, float fromY, float endX, float endY)
        {
            canvas.Line(Mathf.RoundToInt(fromX), Mathf.RoundToInt(fromY), Mathf.RoundToInt(endX), Mathf.RoundToInt(endY), color);
            canvas.Line(Mathf.RoundToInt(fromX) + 1, Mathf.RoundToInt(fromY), Mathf.RoundToInt(endX) + 1, Mathf.RoundToInt(endY), color);
        }
    }

    // The round Earth, the way up and around it, and how far the rocket is
    public static void Orbit(PixelCanvas canvas, int top, LaunchFlightSettings flight, float time, Color32 line, Color32 dim, Color32 rocket)
    {
        int width = canvas.Width, height = canvas.Height;
        float radius = width * 1.15f, centerX = width * 0.42f, centerY = height + radius - (height - top) * 0.3f;
        canvas.Circle(Mathf.RoundToInt(centerX), Mathf.RoundToInt(centerY), radius, dim);
        canvas.Circle(Mathf.RoundToInt(centerX), Mathf.RoundToInt(centerY), radius + 3f, dim);

        const int steps = 90;
        float highest = (height - top) * 0.55f;
        Vector2Int last = GetPoint(0f);
        for (int i = 1; i <= steps; i++)
        {
            float part = (float)i / steps;
            Vector2Int point = GetPoint(part);
            bool isFlown = part * flight.Orbit <= time;
            if (isFlown || i % 3 == 0) canvas.Line(last.x, last.y, point.x, point.y, isFlown ? line : dim);
            if (isFlown) canvas.Line(last.x, last.y + 1, point.x, point.y + 1, line);
            last = point;
        }
        Mark(0f, "LIFT-OFF", 14);
        Mark(flight.StageAway / flight.Orbit, "STAGE AWAY", 14);
        Mark(1f, "ORBIT", -18);
        Vector2Int now = GetPoint(Mathf.Clamp01(time / flight.Orbit));
        canvas.Fill(now.x - 3, now.y - 3, 7, 7, rocket);
        canvas.Circle(now.x, now.y, 8f, rocket);

        Vector2Int GetPoint(float part)
        {
            float angle = Mathf.Lerp(-0.3f, 0.36f, Mathf.Pow(part, 1.5f));
            float up = radius + highest * flight.GetHeight(part * flight.Orbit) / flight.Height;
            return new(Mathf.RoundToInt(centerX + Mathf.Sin(angle) * up), Mathf.RoundToInt(centerY - Mathf.Cos(angle) * up));
        }

        void Mark(float part, string name, int down)
        {
            Vector2Int point = GetPoint(part);
            bool isPast = part * flight.Orbit <= time;
            canvas.Fill(point.x - 2, point.y - 2, 5, 5, isPast ? line : dim);
            canvas.Text(Mathf.Min(point.x + 8, width - canvas.Measure(name, 2) - 6), point.y + down, name, isPast ? line : dim, 2);
        }
    }

    // Seen from inside the rocket: the line of the horizon that tilts, and goes up from behind the cross. fallen: 0 = straight up.
    public static void Horizon(PixelCanvas canvas, int x, int y, int radius, float roll, float fallen, Color32 line, Color32 sky, Color32 ground)
    {
        float slope = Mathf.Tan(roll * Mathf.Deg2Rad), middle = y + Mathf.Lerp(radius * 0.75f, 0f, fallen);
        for (int column = -radius; column <= radius; column++)
        {
            int half = Mathf.RoundToInt(Mathf.Sqrt(radius * radius - column * column));
            int horizon = Mathf.Clamp(Mathf.RoundToInt(middle + column * slope), y - half, y + half);
            canvas.Fill(x + column, horizon, 1, y + half - horizon, ground);
            canvas.Dot(x + column, horizon, sky);
        }
        canvas.Circle(x, y, radius, sky);
        canvas.Fill(x - radius / 2, y, radius / 3, 1, line);
        canvas.Fill(x + radius / 2 - radius / 3, y, radius / 3 + 1, 1, line);
        canvas.Fill(x, y - 3, 1, 7, line);
    }

    // The beam goes round, the corridor of the rocket goes to the east, and a ship leaves it. ship: 1 = just seen, 0 = none.
    public static void Radar(PixelCanvas canvas, int x, int y, int radius, float time, Color32 line, Color32 dim, Color32 grid, Color32 danger, float ship)
    {
        canvas.Circle(x, y, radius, dim);
        canvas.Circle(x, y, radius * 0.66f, grid);
        canvas.Circle(x, y, radius * 0.33f, grid);
        canvas.Line(x, y, x + Mathf.RoundToInt(radius * 0.93f), y - radius / 3, dim);
        canvas.Line(x, y, x + Mathf.RoundToInt(radius * 0.93f), y + radius / 3, dim);
        float beam = time * 1.6f;
        for (int i = 0; i < 6; i++) Ray(beam - i * 0.05f, i == 0 ? line : i < 3 ? dim : grid);
        Dot(2.4f, 0.7f, dim);   // these are far enough away
        Dot(4.1f, 0.5f, dim);
        if (ship > 0f) Dot(Mathf.Lerp(0.75f, 0.1f, ship), 0.6f, danger);

        void Ray(float angle, Color32 color) =>
            canvas.Line(x, y, x + Mathf.RoundToInt(Mathf.Cos(angle) * radius), y + Mathf.RoundToInt(Mathf.Sin(angle) * radius), color);

        void Dot(float angle, float distance, Color32 color) =>
            canvas.Fill(x + Mathf.RoundToInt(Mathf.Cos(angle) * distance * radius) - 1, y + Mathf.RoundToInt(Mathf.Sin(angle) * distance * radius) - 1, 3, 3, color);
    }

    // The tower on the left with its arms, and the rocket beside it. away: 0 = the arms are at the rocket.
    public static void Tower(PixelCanvas canvas, int x, int top, int height, int arms, float away, bool hasRocket, Color32 line, Color32 dim)
    {
        const int width = 14, gap = 24, body = 14;
        canvas.Box(x, top, width, height, dim);
        for (int y = top; y + width < top + height; y += width)
        {
            canvas.Line(x, y, x + width - 1, y + width, dim);
            canvas.Line(x + width - 1, y, x, y + width, dim);
        }
        if (hasRocket)
        {
            canvas.Box(x + width + gap, top + 10, body, height - 10, line);
            canvas.Line(x + width + gap, top + 10, x + width + gap + body / 2, top, line);
            canvas.Line(x + width + gap + body - 1, top + 10, x + width + gap + body / 2, top, line);
        }
        for (int i = 0; i < arms; i++)
        {
            int y = top + 8 + i * height / arms, length = Mathf.RoundToInt(Mathf.Lerp(gap, 5f, away));
            canvas.Fill(x + width, y, length, 3, line);
        }
    }
}
