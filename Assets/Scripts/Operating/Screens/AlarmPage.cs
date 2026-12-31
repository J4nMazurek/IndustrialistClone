using UnityEngine;

// A row of tiles that light up when something is wrong, for every machine with Alarms
public class AlarmPage : ScreenPage
{
    private readonly Alarms alarms;

    public override float DotSize => 0.008f;

    public AlarmPage(Alarms alarms) => this.alarms = alarms;

    protected override void Draw()
    {
        const int rows = 2;
        int columns = (alarms.All.Count + rows - 1) / rows;
        float width = (float)Canvas.Width / columns;
        int height = Canvas.Height / rows;
        for (int i = 0; i < alarms.All.Count; i++)
        {
            Alarm tile = alarms.All[i];
            int x = Mathf.RoundToInt(i % columns * width), y = i / columns * height;
            int right = Mathf.RoundToInt((i % columns + 1) * width);
            bool isLit = tile.IsOn && (!tile.IsNew || IsBlinkOn);
            Color32 color = tile.Level == AlertLevel.Danger ? Look.Danger : Look.Warning;
            if (isLit) Canvas.Fill(x + 1, y + 1, right - x - 2, height - 2, color);
            else Canvas.Box(x + 1, y + 1, right - x - 2, height - 2, Look.Lines);

            // Its number is the one in the manual. Two words stand under each other if they don't fit side by side.
            Color32 textColor = isLit ? Look.Background : Look.Dim;
            Canvas.Text(x + 4, y + height / 2 - 3, tile.Number, isLit ? Look.Background : Look.Text);
            int left = x + 4 + Canvas.Measure("A00") + 2, middle = (left + right) / 2;
            string[] words = tile.Name.Split(' ');
            if (Canvas.Measure(tile.Name) < right - left - 6) Canvas.Text(middle, y + height / 2 - 3, tile.Name, textColor, 1, TextSide.Middle);
            else
            {
                Canvas.Text(middle, y + height / 2 - 8, words[0], textColor, 1, TextSide.Middle);
                Canvas.Text(middle, y + height / 2 + 1, words[^1], textColor, 1, TextSide.Middle);
            }
        }
    }
}
